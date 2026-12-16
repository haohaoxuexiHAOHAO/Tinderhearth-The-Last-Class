using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>显示层每一层画哪几格：数据层读法、岸边块放在哪、哪几处拼不出来。</summary>
/// <remarks>
/// 地图用字符画：G 草、D 裸土、s 浅水、W 深水、? 刷了没标地形、. 没刷。每一套、每一块在图块表哪里读排法，
/// 用例只判取法。岸边块的放法拿作者在岸边那张图上拼的示例小岛核（下面 <see cref="Island"/>）。
/// </remarks>
public class OutdoorLayersTests
{
    /// <summary>作者在岸边那张图下半截拼的左边那座小岛：北边两行整宽，东南角往下一行缩进一格，缩了两次。</summary>
    private static readonly string[] Island =
    [
        "sssssssssss",
        "sGGGGGGGGGs",
        "sGGGGGGGGGs",
        "sGGGGGGGGss",
        "sGGGGGGGsss",
        "sssssssssss",
        "sssssssssss",
    ];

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

    private static Dictionary<(int X, int Y), ShorePart> PartsOf(OutdoorPlan plan) =>
        plan.TilesOf(OutdoorLayer.Shore).ToDictionary(t => (t.X, t.Y), t => t.Part!.Value);

    private static HashSet<(int X, int Y)> CellsOf(OutdoorPlan plan, OutdoorLayer layer) =>
        [.. plan.TilesOf(layer).Select(t => (t.X, t.Y))];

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

    /// <summary>作者拼的那座小岛，每一格放的岸边块与他拼的一样。</summary>
    [Fact]
    public void 示例小岛每一格的岸边块与作者拼的一样()
    {
        var plan = OutdoorLayers.Plan(Paint(Island));
        var expected = new Dictionary<(int X, int Y), ShorePart>
        {
            [(1, 1)] = ShorePart.NorthWest, [(9, 1)] = ShorePart.NorthEast,
            [(1, 2)] = ShorePart.West, [(9, 2)] = ShorePart.East,
            [(1, 3)] = ShorePart.West, [(8, 3)] = ShorePart.LandStepFaceEast, [(9, 3)] = ShorePart.StepFaceLandWest,
            [(1, 4)] = ShorePart.West, [(7, 4)] = ShorePart.LandStepFaceEast, [(8, 4)] = ShorePart.StepFaceLandWest,
            [(1, 5)] = ShorePart.FaceLeft, [(7, 5)] = ShorePart.FaceRight,
        };
        foreach (var x in Enumerable.Range(2, 7))
        {
            expected[(x, 1)] = ShorePart.North;
        }

        foreach (var x in Enumerable.Range(2, 5))
        {
            expected[(x, 5)] = ShorePart.Face;
        }

        Assert.Empty(plan.Problems);
        Assert.Equal(expected.OrderBy(p => p.Key), PartsOf(plan).OrderBy(p => p.Key));
    }

    /// <summary>台阶处的那一块西边是陆地：拿小岛左右翻过来那一座核，换成东边接陆地的那几块。</summary>
    [Fact]
    public void 左右翻过来的小岛换成另一侧的台阶块()
    {
        var plan = OutdoorLayers.Plan(Paint([.. Island.Select(row => new string([.. row.Reverse()]))]));
        var parts = PartsOf(plan);

        Assert.Empty(plan.Problems);
        Assert.Equal(ShorePart.NorthWest, parts[(1, 1)]);
        Assert.Equal(ShorePart.LandStepFaceWest, parts[(2, 3)]);
        Assert.Equal(ShorePart.StepFaceLandEast, parts[(1, 3)]);
        Assert.Equal(ShorePart.FaceLeft, parts[(3, 5)]);
        Assert.Equal(ShorePart.FaceRight, parts[(9, 5)]);
    }

    /// <summary>一长段崖面中间：每五格里第 1、2 两格换成一对拱形，两格都得是崖面中间。</summary>
    [Fact]
    public void 崖面中间每五格挑一对换成拱形_成对出现()
    {
        var plan = OutdoorLayers.Plan(Paint("ssssssssssss", "sGGGGGGGGGGs", "sGGGGGGGGGGs", "ssssssssssss"));
        var parts = PartsOf(plan);

        Assert.Equal(ShorePart.FaceLeft, parts[(1, 3)]);
        Assert.Equal((ShorePart.ArchLeft, ShorePart.ArchRight), (parts[(6, 3)], parts[(7, 3)]));
        Assert.Equal(ShorePart.Face, parts[(2, 3)]);
        Assert.Equal(ShorePart.FaceRight, parts[(10, 3)]);
    }

    /// <summary>同一种块画了几格的按位置轮着取：(x × 7 + y × 3) 对格数取模，负坐标往下取模。</summary>
    [Fact]
    public void 同一种块的几种起伏按位置轮着取()
    {
        var plan = OutdoorLayers.Plan(Paint(Island));
        var north = OutdoorSheetLayout.CellsOf(ShorePart.North);

        Assert.All(plan.TilesOf(OutdoorLayer.Shore).Where(t => t.Part == ShorePart.North),
            t => Assert.Equal(north[((t.X * 7) + (t.Y * 3)) % north.Count], t.Cell));
    }

    /// <summary>浅水铺在刷过的每一格下面（含外面那一圈）；陆地整块只铺在不挨着水的陆地上，岸边那几格不铺。</summary>
    [Fact]
    public void 浅水铺满_陆地整块只在里头()
    {
        var paint = Paint(Island);
        var plan = OutdoorLayers.Plan(paint);
        var shore = PartsOf(plan).Keys.ToHashSet();
        var land = CellsOf(plan, OutdoorLayer.Land);

        Assert.Equal(paint.DataCells.ToHashSet(), CellsOf(plan, OutdoorLayer.Shallow));
        Assert.Empty(land.Intersect(shore));
        Assert.Contains((5, 2), land);
        Assert.Equal(
            Enumerable.Range(2, 7).Select(x => (x, 2)).Concat(Enumerable.Range(2, 6).Select(x => (x, 3)))
                .Concat(Enumerable.Range(2, 5).Select(x => (x, 4))).ToHashSet(),
            land);
    }

    [Fact]
    public void 没刷的格哪一层都不画()
    {
        var plan = OutdoorLayers.Plan(Paint("GGGG", "G.GG", "GGGG", "ssss"));

        Assert.All(Enum.GetValues<OutdoorLayer>().Where(layer => !OutdoorLayers.OnDisplayGrid(layer)),
            layer => Assert.DoesNotContain((1, 1), CellsOf(plan, layer)));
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
        Assert.Equal(new SheetCell(set.Column + offset.Column, set.Row + offset.Row), grass[(3, 2)]);
    }

    [Theory]
    [InlineData("sssss|sGsss|sGsss|sssss", 1, 1, "一格宽")]
    [InlineData("sssss|sGGGs|sGDGs|sssss", 2, 2, "裸土")]
    [InlineData("ssssss|ssGGGs|sGGGGs|sGGGGs|ssssss", 2, 2, "内拐角")]
    [InlineData("ssssss|sGGGGs|sGGGGs|sGsssss|sssssss", 2, 3, "西边是陆地、东边是崖面")]
    [InlineData("sssss|sGGGs|sGsGs|sGsGs|sssss", 2, 2, "西边是陆地、东边是陆地")]
    public void 拼不出来的形状报在那一格上(string map, int x, int y, string reason)
    {
        var plan = OutdoorLayers.Plan(Paint(map.Split('|')));

        Assert.Contains(plan.Problems, p => p.X == x && p.Y == y && p.Reason.Contains(reason, StringComparison.Ordinal));
        Assert.DoesNotContain((x, y), CellsOf(plan, OutdoorLayer.Shore).Concat(CellsOf(plan, OutdoorLayer.Land)));
    }

    /// <summary>地图边上那一格拼不出来时只报一次：外面那一圈是照它延伸出去的，作者改不了，不报。</summary>
    [Fact]
    public void 外面那一圈不报()
    {
        var plan = OutdoorLayers.Plan(Paint("sGs", "sGs"));

        Assert.All(plan.Problems, p => Assert.True(p.X == 1 && p.Y is 0 or 1, $"报在了 ({p.X}, {p.Y})"));
        Assert.Equal(2, plan.Problems.Count);
    }
}
