using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>显示层每一层画哪几格：数据层读法、岸边块挑哪一种四角、哪几处拼不出来。</summary>
/// <remarks>
/// 地图用字符画：G 草、D 裸土、s 浅水、W 深水、? 刷了没标地形、. 没刷。每一套、每一块在图块表哪里读排法，
/// 用例只判取法。岸边块拿作者拼的四张样板核（工作区根 island-template1.png 到 island-template4.png，下面 <see cref="Templates"/>）。
/// </remarks>
public class OutdoorLayersTests
{
    /// <summary>
    /// 作者拼的四张样板：数据层，与他在每一格用的那一块。样板上的格照它自己的 16 格网格切，
    /// 数据格的中心落在那张网格的格角上，所以样板第 (i, j) 格就是显示格 (i+1, j+1)。
    /// </summary>
    /// <remarks>
    /// 每一格写 W（只有水）、G（陆地整块）或岸边那张上的「列,行」。作者在窄处把几个角块往外挪了 1 像素、
    /// 有几格改了一两个像素，那几格写的是他挪之前那一块：这里核的是挑哪一种四角，不核像素。
    /// </remarks>
    private static readonly Dictionary<string, (string[] Map, string[] Grid)> Templates = new()
    {
        ["island-template1"] = (
            [
                "sssssssssssssss", "sGGGGGGGGGsGGGs", "sGGGGGGGGGsGGGs", "sGGGGssssGGGGGs", "sGGGGssssGGGsss", "ssssGssssGGGGGs",
                "ssGGGssssGGGGGs", "ssGGGGGGGGsGGGs", "ssGGGGGGGGsGGGs", "sssssssssssssss", "sssssssssssssss",
            ],
            [
                "12,0 16,2 18,2 14,2 16,2 18,2 14,2 16,2 18,2 14,0 12,0 16,2 18,2 14,0",
                "2,2 G G G G G G G G 8,2 4,2 G G 8,2",
                "4,2 G G G 6,0 16,0 18,0 0,2 4,0 10,0 8,0 G G 10,2",
                "6,2 G G G 8,2 W W W 2,2 G G 6,0 18,0 2,0",
                "0,0 16,0 18,0 4,0 10,2 W W W 4,2 G G 10,0 18,2 14,0",
                "W 12,0 16,2 8,0 12,2 W W W 6,2 G G G G 8,2",
                "W 4,2 G G 10,0 16,2 18,2 14,2 8,0 6,0 4,0 G G 10,2",
                "W 6,2 G G G G G G G 10,2 6,2 G G 12,2",
                "W 0,0 16,0 18,0 0,2 16,0 18,0 0,2 0,2 2,0 0,0 18,0 0,2 2,0",
                "W W W W W W W W W W W W W W",
            ]),
        ["island-template2"] = (
            [
                "sssssssssssssss", "sssssssssssssss", "sssssssGsssssss", "ssGssssssssssss", "ssGssssssssssss", "ssGGGGGsssssGss",
                "ssGsssssssssGss", "ssGsssssssssGss", "ssGsssssssGGGss", "sssssssssssssss", "sssssssssssssss",
            ],
            [
                "W W W W W W W W W W W W W W",
                "W W W W W W 12,0 14,0 W W W W W W",
                "W 12,0 14,0 W W W 0,0 2,0 W W W W W W",
                "W 2,2 8,2 W W W W W W W W W W W",
                "W 4,2 10,0 16,2 18,2 14,2 14,0 W W W W 12,0 14,0 W",
                "W 6,2 6,0 16,0 18,0 0,2 2,0 W W W W 4,2 8,2 W",
                "W 2,2 10,2 W W W W W W W W 6,2 10,2 W",
                "W 4,2 12,2 W W W W W W 12,0 16,2 8,0 12,2 W",
                "W 0,0 2,0 W W W W W W 0,0 16,0 18,0 2,0 W",
                "W W W W W W W W W W W W W W",
            ]),
        ["island-template3"] = (
            [
                "sssssssssssssss", "sssssssssssssss", "ssssssGGGGsssss", "sssssGGGGGGssss", "sssGGGGGGGGGGss", "sssGGGGGGGGGGss",
                "sssssGGGGGGssss", "sssssssssssssss", "sssssssssssssss", "sssssssssssssss", "sssssssssssssss",
            ],
            [
                "W W W W W W W W W W W W W W",
                "W W W W W 12,0 16,2 18,2 18,2 14,0 W W W W",
                "W W W W 12,0 8,0 G G G 10,0 14,0 W W W",
                "W W 12,0 14,2 8,0 G G G G G 10,0 14,2 14,0 W",
                "W W 2,2 G G G G G G G G G 8,2 W",
                "W W 0,0 16,0 4,0 G G G G G 6,0 16,0 2,0 W",
                "W W W W 0,0 18,0 18,0 0,2 18,0 0,2 2,0 W W W",
                "W W W W W W W W W W W W W W",
                "W W W W W W W W W W W W W W",
                "W W W W W W W W W W W W W W",
            ]),
        ["island-template4"] = (
            [
                "sssssssssssssss", "sssssssssssssss", "ssssGGsssssGsss", "ssssGGsssssssGs", "sssssssssssssss", "sssssssGGssssss",
                "sssssssGGssssss", "sssssssssssssss", "sssssssssssssss", "sssssssssssssss", "sssssssssssssss",
            ],
            [
                "W W W W W W W W W W W W W W",
                "W W W 12,0 18,2 14,0 W W W W 12,0 14,0 W W",
                "W W W 4,2 G 8,2 W W W W 0,0 2,0 12,0 14,0",
                "W W W 0,0 16,0 2,0 W W W W W W 0,0 2,0",
                "W W W W W W 12,0 18,2 14,0 W W W W W",
                "W W W W W W 4,2 G 8,2 W W W W W",
                "W W W W W W 0,0 16,0 2,0 W W W W W",
                "W W W W W W W W W W W W W W",
                "W W W W W W W W W W W W W W",
                "W W W W W W W W W W W W W W",
            ]),
    };

    private static TerrainPaint Paint(params string[] rows)
    {
        var cells = new Dictionary<(int X, int Y), OutdoorTerrain?>();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] != '.')
                {
                    cells[(x, y)] = rows[y][x] switch
                    {
                        'G' => OutdoorTerrain.Grass,
                        'D' => OutdoorTerrain.Dirt,
                        's' => OutdoorTerrain.Shallow,
                        'W' => OutdoorTerrain.Deep,
                        _ => null,
                    };
                }
            }
        }

        return new TerrainPaint(0, 0, rows.Max(r => r.Length), rows.Length, cells);
    }

    private static Dictionary<(int X, int Y), PlacedTile> TilesAt(OutdoorPlan plan, OutdoorLayer layer) =>
        plan.TilesOf(layer).ToDictionary(t => (t.X, t.Y));

    private static HashSet<(int X, int Y)> CellsOf(OutdoorPlan plan, OutdoorLayer layer) =>
        [.. plan.TilesOf(layer).Select(t => (t.X, t.Y))];

    private static int FloorMod(int value, int modulus) => ((value % modulus) + modulus) % modulus;

    [Fact]
    public void 范围外按最近的边缘格算_没刷与没标地形的格不算任何一种()
    {
        var paint = Paint("D?G.", "sWGG");

        Assert.Equal(OutdoorTerrain.Dirt, paint.At(-5, -1));
        Assert.Equal(OutdoorTerrain.Grass, paint.At(9, 8));
        Assert.Null(paint.At(1, 0));
        Assert.Null(paint.At(3, 0));
        Assert.Equal(new DisplayCorners(TopLeft: OutdoorTerrain.Dirt, TopRight: null,
            BottomLeft: OutdoorTerrain.Shallow, BottomRight: OutdoorTerrain.Deep), paint.CornersOf(1, 1));
    }

    [Fact]
    public void 数据格画到范围外一圈_显示格再多一行一列只多在右下()
    {
        var paint = new TerrainPaint(2, -3, 4, 2, new Dictionary<(int X, int Y), OutdoorTerrain?>());
        var data = paint.DataCells.ToList();
        var display = paint.DisplayCells.ToList();

        Assert.Equal(6 * 4, data.Count);
        Assert.Equal(((1, -4), (6, -1)), ((data.Min(c => c.X), data.Min(c => c.Y)), (data.Max(c => c.X), data.Max(c => c.Y))));
        Assert.Equal(7 * 5, display.Count);
        Assert.Equal(((1, -4), (7, 0)), ((display.Min(c => c.X), display.Min(c => c.Y)), (display.Max(c => c.X), display.Max(c => c.Y))));
    }

    /// <summary>照作者拼的样板刷数据层，每一格挑的岸边块跟他用的是同一种四角，整块与只有水的格也对得上。</summary>
    [Theory]
    [InlineData("island-template1")]
    [InlineData("island-template2")]
    [InlineData("island-template3")]
    [InlineData("island-template4")]
    public void 样板每一格挑的块跟作者拼的是同一种四角(string name)
    {
        var (map, grid) = Templates[name];
        var plan = OutdoorLayers.Plan(Paint(map));
        var shore = TilesAt(plan, OutdoorLayer.Shore);
        var land = CellsOf(plan, OutdoorLayer.Land);
        var wrong = new List<string>();
        for (var j = 0; j < grid.Length; j++)
        {
            var row = grid[j].Split(' ');
            for (var i = 0; i < row.Length; i++)
            {
                var at = (i + 1, j + 1);
                var placed = shore.TryGetValue(at, out var tile) ? $"岸边 ({tile.Cell.Column},{tile.Cell.Row})" : land.Contains(at) ? "G" : "W";
                if (row[i] is "W" or "G")
                {
                    if (placed != row[i])
                    {
                        wrong.Add($"第 ({i},{j}) 格作者是 {row[i]}，这里是 {placed}");
                    }

                    continue;
                }

                var parts = row[i].Split(',');
                var cell = new SheetCell(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                    int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                var corners = OutdoorSheetLayout.ShorePieces.Single(p => p.Cell == cell).Corners;
                if (tile.Corners != corners || !OutdoorSheetLayout.ShoreCellsOf(corners).Contains(tile.Cell))
                {
                    wrong.Add($"第 ({i},{j}) 格作者用 {row[i]}（四角 {Convert.ToString(corners, 2).PadLeft(4, '0')}），这里是 {placed}");
                }
            }
        }

        Assert.Empty(plan.Problems);
        Assert.True(wrong.Count == 0, $"{name}：\n" + string.Join("\n", wrong));
    }

    /// <summary>同一种四角画了几格的按位置轮着取：(x × 7 + y × 5) 对格数取模，北、西、东岸与崖面一路都换着用。</summary>
    [Fact]
    public void 同一种四角的几种起伏按位置轮着取()
    {
        var plan = OutdoorLayers.Plan(Paint(Templates["island-template1"].Map));
        var used = plan.TilesOf(OutdoorLayer.Shore).Where(t => OutdoorSheetLayout.ShoreCellsOf(t.Corners!.Value).Count > 1).ToList();

        Assert.NotEmpty(used);
        Assert.All(used, t =>
        {
            var cells = OutdoorSheetLayout.ShoreCellsOf(t.Corners!.Value);
            Assert.Equal(cells[FloorMod((t.X * 7) + (t.Y * 5), cells.Count)], t.Cell);
        });
        Assert.All(new[] { 0b0011, 0b0101, 0b1010, 0b1100 }, corners => Assert.True(
            used.Where(t => t.Corners == corners).Select(t => t.Cell).Distinct().Count() > 1, $"四角 {corners} 一路只用了一种"));
    }

    /// <summary>浅水铺在刷过的每一格下面（含外面那一圈）；陆地整块只铺在四个角都是陆地的显示格上，有水的那一圈画岸边块。</summary>
    [Fact]
    public void 浅水铺满_陆地整块只在四个角都是陆地的显示格上()
    {
        var paint = Paint("ssss", "sGGs", "sGGs", "ssss");
        var plan = OutdoorLayers.Plan(paint);
        HashSet<(int, int)> ring = [(1, 1), (2, 1), (3, 1), (1, 2), (3, 2), (1, 3), (2, 3), (3, 3)];

        Assert.Equal(paint.DataCells.ToHashSet(), CellsOf(plan, OutdoorLayer.Shallow));
        Assert.Equal([(2, 2)], CellsOf(plan, OutdoorLayer.Land));
        Assert.Equal(ring, CellsOf(plan, OutdoorLayer.Shore));
        Assert.Empty(plan.Problems);
    }

    /// <summary>没刷的格底下不铺浅水，挨着它的显示格不铺陆地整块，四周的草照样画岸边块：那里留一个空洞。</summary>
    [Fact]
    public void 没刷的格留一个空洞()
    {
        var plan = OutdoorLayers.Plan(Paint("GGGG", "G.GG", "GGGG", "ssss"));
        HashSet<(int, int)> around = [(1, 1), (2, 1), (1, 2), (2, 2)];

        Assert.DoesNotContain((1, 1), CellsOf(plan, OutdoorLayer.Shallow));
        Assert.Empty(CellsOf(plan, OutdoorLayer.Land).Intersect(around));
        Assert.Subset(CellsOf(plan, OutdoorLayer.Shore), around);
        Assert.Empty(plan.Problems);
    }

    /// <summary>深水照四角画：四个角都是深水取整块，几个角是深水取那一套里的一格，一个都不是就不画。</summary>
    [Fact]
    public void 深水照四角画在显示格上()
    {
        var plan = OutdoorLayers.Plan(Paint("ssss", "ssWW", "ssWW"));
        var deep = plan.TilesOf(OutdoorLayer.Deep).ToDictionary(t => (t.X, t.Y), t => t.Cell);
        var terrain = OutdoorSheetLayout.TerrainOf(OutdoorTerrain.Deep);
        var offset = OutdoorSheetLayout.CodeToSetCell[0b0011];

        Assert.Equal(new SheetCell(terrain.Block.Column + 3, terrain.Block.Row + 2), deep[(3, 2)]);
        Assert.Equal(new SheetCell(terrain.Set!.Value.Column + offset.Column, terrain.Set.Value.Row + offset.Row), deep[(3, 1)]);
        Assert.False(deep.ContainsKey((1, 1)));
    }

    /// <summary>草与土交界只画在四个角都是陆地、草与裸土都有的显示格上：先垫一块裸土，草那一套叠在上面。</summary>
    [Fact]
    public void 草与土交界只在四角都是陆地又草土都有的显示格上()
    {
        var plan = OutdoorLayers.Plan(Paint("GGGGG", "GGDGG", "GGGGG", "GGGGG"));
        var grass = plan.TilesOf(OutdoorLayer.Grass).ToDictionary(t => (t.X, t.Y), t => t.Cell);
        var set = OutdoorSheetLayout.TerrainOf(OutdoorTerrain.Grass).Set!.Value;
        var offset = OutdoorSheetLayout.CodeToSetCell[0b0111];

        HashSet<(int, int)> around = [(2, 1), (3, 1), (2, 2), (3, 2)];
        Assert.Equal(around, CellsOf(plan, OutdoorLayer.DirtUnder));
        Assert.Equal(around, grass.Keys.ToHashSet());
        Assert.Empty(CellsOf(plan, OutdoorLayer.Land).Intersect(around));
        Assert.Equal(new SheetCell(set.Column + offset.Column, set.Row + offset.Row), grass[(3, 2)]);
    }

    /// <summary>两格陆地只在斜角上挨着：那一处的显示格空着，两格陆地各报一次。</summary>
    [Fact]
    public void 斜角上挨着的两格陆地报出来_那一格空着()
    {
        var plan = OutdoorLayers.Plan(Paint("ssss", "sGss", "ssGs", "ssss"));

        Assert.Equal([(1, 1), (2, 2)], plan.Problems.Select(p => (p.X, p.Y)));
        Assert.All(plan.Problems, p => Assert.Contains("斜角", p.Reason, StringComparison.Ordinal));
        Assert.DoesNotContain((2, 2), CellsOf(plan, OutdoorLayer.Shore).Concat(CellsOf(plan, OutdoorLayer.Land)));
    }

    /// <summary>两格水只在斜角上挨着是同一种四角：报在那一处的两格陆地上。</summary>
    [Fact]
    public void 斜角上挨着的两格水也报()
    {
        var plan = OutdoorLayers.Plan(Paint("GGGG", "GsGG", "GGsG", "GGGG"));

        Assert.Equal([(2, 1), (1, 2)], plan.Problems.Select(p => (p.X, p.Y)));
        Assert.DoesNotContain((2, 2), CellsOf(plan, OutdoorLayer.Shore).Concat(CellsOf(plan, OutdoorLayer.Land)));
    }

    [Theory]
    [InlineData("ssss|sGDs|sGGs|ssss", 2, 1)]
    [InlineData("ssssss|sGGGGs|sGDGGs|sGGsGs|sGGGGs|ssssss", 2, 2)]
    [InlineData("GGGG|GGD.|GGGG", 2, 1)]
    public void 裸土挨着水或没刷的格报出来_斜角上挨着也算(string map, int x, int y)
    {
        var plan = OutdoorLayers.Plan(Paint(map.Split('|')));

        Assert.Equal([(x, y)], plan.Problems.Select(p => (p.X, p.Y)));
        Assert.Contains("裸土", plan.Problems[0].Reason, StringComparison.Ordinal);
    }

    /// <summary>一格宽、一格见方的陆地也拼得出来：四周每一格都有块。</summary>
    [Theory]
    [InlineData("sssss|sGsss|sGsss|sGsss|sssss")]
    [InlineData("sssss|sGGGs|sssss")]
    [InlineData("sss|sGs|sss")]
    public void 一格宽的陆地也拼得出来(string map)
    {
        var plan = OutdoorLayers.Plan(Paint(map.Split('|')));

        Assert.Empty(plan.Problems);
        Assert.Empty(plan.TilesOf(OutdoorLayer.Land));
        Assert.NotEmpty(plan.TilesOf(OutdoorLayer.Shore));
    }

    /// <summary>地图边上那一格拼不出来时只报一次：外面那一圈是照它延伸出去的，作者改不了，不报。</summary>
    [Fact]
    public void 外面那一圈不报()
    {
        var plan = OutdoorLayers.Plan(Paint("sDs"));

        Assert.Equal([(1, 0)], plan.Problems.Select(p => (p.X, p.Y)));
    }
}
