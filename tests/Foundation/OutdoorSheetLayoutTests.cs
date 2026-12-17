using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>室外两张图块表的排法自己说得通：四角编码表、地面那张的四种地形、岸边那张的每一种块，不重叠、都在图内。</summary>
/// <remarks>
/// 判的是这几张表之间推得出来的关系，不抄哪一块在第几列：作者往下加块、挪了某一块，只要排法还说得通，这几条照旧过。
/// 图块表画得对不对由交图检查判（代码仓 tools/ 下），那一边读的也是这一份排法。
/// </remarks>
public class OutdoorSheetLayoutTests
{
    private const int Side = OutdoorSheetLayout.SetSide;

    /// <summary>地面那张每一块占的格：一套是 4×4，整块照写的宽高。</summary>
    private static IEnumerable<(string Name, SheetRect Rect)> GroundRects()
    {
        foreach (var terrain in OutdoorSheetLayout.Terrains)
        {
            if (terrain.Set is { } set)
            {
                yield return ($"{terrain.Terrain} 那一套", new SheetRect(set.Column, set.Row, Side, Side));
            }

            yield return ($"{terrain.Terrain} 的整块", terrain.Block);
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

    /// <summary>草叠在裸土上、深水叠在浅水上，所以只有这两种画了那一套；底下那两种只有整块。</summary>
    [Fact]
    public void 四种地形各一项_只有草与深水有那一套()
    {
        var terrains = OutdoorSheetLayout.Terrains;

        Assert.Equal(Enum.GetValues<OutdoorTerrain>().Order(), terrains.Select(t => t.Terrain).Order());
        Assert.Equal(
            [OutdoorTerrain.Grass, OutdoorTerrain.Deep],
            terrains.Where(t => t.Set is not null).Select(t => t.Terrain).Order());
    }

    [Fact]
    public void 地面那张各块不重叠_都在图内_要建图块的就是这几块()
    {
        var rects = GroundRects().ToList();
        string[] overlaps =
        [
            .. rects.SelectMany(r => r.Rect.Cells.Select(cell => (cell, r.Name)))
                .GroupBy(pair => pair.cell)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}：{string.Join("、", g.Select(pair => pair.Name))}"),
        ];

        Assert.Empty(overlaps);
        Assert.All(rects, r => Assert.True(
            r.Rect is { Column: >= 0, Row: >= 0, Width: >= 1, Height: >= 1 } && r.Rect.Right <= OutdoorSheetLayout.WidthCells,
            $"{r.Name} {r.Rect} 不在图块表里"));
        Assert.Equal(rects.Max(r => r.Rect.Bottom), OutdoorSheetLayout.GroundRows);
        Assert.Equal(rects.SelectMany(r => r.Rect.Cells).ToHashSet(), OutdoorSheetLayout.GroundCells.ToHashSet());
    }

    /// <summary>
    /// 有陆地也有水的十四种四角，除了斜对角那两种，每一种至少画了一格；一格只算一种，都在图内；表高到最下面那一块为止。
    /// </summary>
    [Fact]
    public void 岸边那张除斜对角外每一种四角都排了_一格只排一种_都在图内()
    {
        var pieces = OutdoorSheetLayout.ShorePieces;
        int[] mixed = [.. Enumerable.Range(1, 14).Where(corners => corners is not 0b0110 and not 0b1001)];

        Assert.Equal(mixed, pieces.Select(p => p.Corners).Distinct().Order());
        Assert.All(mixed, corners => Assert.NotEmpty(OutdoorSheetLayout.ShoreCellsOf(corners)));
        Assert.Empty(OutdoorSheetLayout.ShoreCellsOf(0b0110));
        Assert.Equal(pieces.Count, pieces.Select(p => p.Cell).Distinct().Count());
        Assert.All(pieces, p => Assert.True(
            p.Cell is { Column: >= 0, Row: >= 0 } && p.Cell.Column < OutdoorSheetLayout.WidthCells, $"{p.Corners} {p.Cell} 不在图块表里"));
        Assert.Equal(pieces.Max(p => p.Cell.Row) + 1, OutdoorSheetLayout.ShoreRows);
    }
}
