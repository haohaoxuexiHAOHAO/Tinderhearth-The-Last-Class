using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>室外图块表的排法自己说得通：四角编码表、四种地形与崖那一片，不重叠、都在图内、每一格有种类。</summary>
/// <remarks>
/// 判的是这几张表之间推得出来的关系，不抄哪一块在第几列：作者往下加块、挪了某一块，只要排法还说得通，这几条照旧过。
/// 图块表画得对不对由交图检查判（代码仓 tools/ 下），那一边读的也是这一份排法。
/// </remarks>
public class OutdoorSheetLayoutTests
{
    private const int Side = OutdoorSheetLayout.SetSide;

    /// <summary>每一块占的格：一套是 4×4，整块与崖那一片照写的宽高。</summary>
    private static IEnumerable<(string Name, SheetRect Rect)> AllRects()
    {
        foreach (var terrain in OutdoorSheetLayout.Terrains)
        {
            if (terrain.Set is { } set)
            {
                yield return ($"{terrain.Terrain} 那一套", new SheetRect(set.Column, set.Row, Side, Side));
            }

            yield return ($"{terrain.Terrain} 的整块", terrain.Block);
        }

        foreach (var piece in OutdoorSheetLayout.CliffRims.Concat(OutdoorSheetLayout.CliffBases))
        {
            yield return ($"崖 {piece.Part}", piece.Area);
        }
    }

    [Fact]
    public void 四角编码表一种组合一格_都在一套里()
    {
        var cells = OutdoorSheetLayout.CodeToSetCell;

        Assert.Equal(Side * Side, cells.Count);
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.All(cells, cell => Assert.True(
            cell is { Column: >= 0 and < Side, Row: >= 0 and < Side }, $"{cell} 不在一套 {Side}×{Side} 里"));
    }

    /// <summary>相邻两格共用的格角在编码里是同一个值，一套 4×4 才能当一整张画。</summary>
    [Fact]
    public void 相邻两格共用的格角对得上()
    {
        var corners = new int?[Side + 1, Side + 1];
        var conflicts = new List<string>();
        for (var code = 0; code < OutdoorSheetLayout.CodeToSetCell.Count; code++)
        {
            var (x, y) = (OutdoorSheetLayout.CodeToSetCell[code].Column, OutdoorSheetLayout.CodeToSetCell[code].Row);
            (int Column, int Row, int Bit)[] four =
            [
                (x, y, (code >> 3) & 1), (x + 1, y, (code >> 2) & 1), (x, y + 1, (code >> 1) & 1), (x + 1, y + 1, code & 1),
            ];
            foreach (var (column, row, bit) in four)
            {
                if (corners[column, row] is { } seen && seen != bit)
                {
                    conflicts.Add($"编码 {code} 那一格 ({x}, {y}) 的格角 ({column}, {row})");
                }

                corners[column, row] = bit;
            }
        }

        Assert.Empty(conflicts);
    }

    [Fact]
    public void 四种地形照叠放顺序各一项_只有最下面那一种没有那一套()
    {
        var terrains = OutdoorSheetLayout.Terrains;

        Assert.Equal(Enum.GetValues<OutdoorTerrain>(), terrains.Select(t => t.Terrain));
        Assert.Null(terrains[0].Set);
        Assert.All(terrains.Skip(1), t => Assert.NotNull(t.Set));
    }

    [Fact]
    public void 各块不重叠()
    {
        var owners = new Dictionary<SheetCell, List<string>>();
        foreach (var (name, rect) in AllRects())
        {
            foreach (var cell in rect.Cells)
            {
                if (!owners.TryGetValue(cell, out var list))
                {
                    owners[cell] = list = [];
                }

                list.Add(name);
            }
        }

        string[] overlaps = [.. owners.Where(o => o.Value.Count > 1).Select(o => $"{o.Key}：{string.Join("、", o.Value)}")];
        Assert.Empty(overlaps);
    }

    [Fact]
    public void 都在图内_最右一列就是图块表的右边()
    {
        var rects = AllRects().ToList();

        Assert.All(rects, r => Assert.True(
            r.Rect is { Column: >= 0, Row: >= 0, Width: >= 1, Height: >= 1 } && r.Rect.Right <= OutdoorSheetLayout.WidthCells,
            $"{r.Name} {r.Rect} 不在图块表里"));
        Assert.Equal(OutdoorSheetLayout.WidthCells, rects.Max(r => r.Rect.Right));
    }

    /// <summary>
    /// 土顶那一块高处每一格都有种类、只有一种：北边一行、西边东边各一列是崖边，南边那一行两个角以外与里面是底下那一层。
    /// 南边不收崖边，崖面朝南露出来。
    /// </summary>
    [Fact]
    public void 土顶那一块拼满_崖边只在北边西边东边一圈()
    {
        CliffPart[] grassOnly = [CliffPart.GrassNorthWestRim, CliffPart.GrassNorthRim, CliffPart.GrassNorthEastRim, CliffPart.GrassFaceCap];
        var rims = OutdoorSheetLayout.CliffRims.Where(p => !grassOnly.Contains(p.Part)).SelectMany(p => p.Area.Cells).ToList();
        var bases = OutdoorSheetLayout.CliffBases.Where(p => !grassOnly.Contains(p.Part)).SelectMany(p => p.Area.Cells).ToList();
        var all = rims.Concat(bases).ToList();
        var (left, top) = (all.Min(c => c.Column), all.Min(c => c.Row));
        var (right, bottom) = (all.Max(c => c.Column), all.Max(c => c.Row));
        var rimSet = rims.ToHashSet();
        var baseSet = bases.ToHashSet();

        var wrong = new List<string>();
        for (var row = top; row <= bottom; row++)
        {
            for (var column = left; column <= right; column++)
            {
                var cell = new SheetCell(column, row);
                var ring = row == top || column == left || column == right;
                if (rimSet.Contains(cell) == baseSet.Contains(cell))
                {
                    wrong.Add($"{cell} {(rimSet.Contains(cell) ? "两层都有" : "两层都没有")}");
                }
                else if (rimSet.Contains(cell) != ring)
                {
                    wrong.Add($"{cell} {(ring ? "在最外一圈却不是崖边" : "在里面却是崖边")}");
                }
            }
        }

        Assert.Empty(wrong);
    }

    /// <summary>草顶另画的那几格：北沿在一行里，两头各一个北角；草顶的崖顶在北沿正下面，跟北沿一样宽。</summary>
    [Fact]
    public void 草顶另画的北沿两头是北角_崖顶在北沿正下面()
    {
        SheetRect Of(CliffPart part) => Assert.Single(
            OutdoorSheetLayout.CliffRims.Concat(OutdoorSheetLayout.CliffBases), p => p.Part == part).Area;
        var (west, north, east, cap) = (Of(CliffPart.GrassNorthWestRim), Of(CliffPart.GrassNorthRim),
            Of(CliffPart.GrassNorthEastRim), Of(CliffPart.GrassFaceCap));

        SheetRect[] row = [west, north, east, cap];
        Assert.All(row, r => Assert.Equal(1, r.Height));
        Assert.Equal((north.Row, north.Row), (west.Row, east.Row));
        Assert.Equal((north.Column, north.Right), (west.Right, east.Column));
        Assert.Equal((north.Row + 1, north.Column, north.Width), (cap.Row, cap.Column, cap.Width));
    }

    /// <summary>一种块只在一层里：崖边那一层与底下那一层各刷各的，同一种块出现在两层就分不清它该不该挡人。</summary>
    [Fact]
    public void 每一种块都排了_只在一层里()
    {
        var rims = OutdoorSheetLayout.CliffRims.Select(p => p.Part).ToHashSet();
        var bases = OutdoorSheetLayout.CliffBases.Select(p => p.Part).ToHashSet();

        Assert.Empty(rims.Intersect(bases));
        Assert.Empty(Enum.GetValues<CliffPart>().Except(rims).Except(bases));
    }
}
