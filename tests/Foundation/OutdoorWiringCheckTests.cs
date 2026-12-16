using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>画显示层的那个节点的接线：配齐了不报，配错的几处一次全报，一处一行。</summary>
/// <remarks>
/// 数据层照基地那一份配：一个地形集，四种地形依次叫 grass、baresoil、shallowwater、deepwater。
/// 检查器里每一格叫什么，用例里照引擎层导出属性的名字写。图块表的大小从排法算，不抄像素数。
/// </remarks>
public class OutdoorWiringCheckTests
{
    private const int Unit = UIMetrics.BaseUnit;

    private static readonly IReadOnlyList<string> Names = ["grass", "baresoil", "shallowwater", "deepwater"];

    private static readonly int SheetWidth = OutdoorSheetLayout.WidthCells * Unit;

    /// <summary>每种地形在数据层地形集里的编号，照基地那一份。</summary>
    private static int DataTerrainOf(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Dirt => 1,
        OutdoorTerrain.Grass => 0,
        OutdoorTerrain.Shallow => 2,
        _ => 3,
    };

    private static OutdoorWiring Good() => new(
        DataField: "DataLayer",
        Data: new WiredDataLayer("TerrainData", TerrainSets: [Names], TileWidth: Unit, TileHeight: Unit),
        TerrainSetField: "DataTerrainSet", TerrainSet: 0,
        Terrains: [.. Enum.GetValues<OutdoorTerrain>().Select(t => new TerrainSlot(t, $"{t}Terrain", DataTerrainOf(t)))],
        GroundField: "GroundSheet", Ground: new WiredSheet(SheetWidth, OutdoorSheetLayout.GroundRows * Unit),
        ShoreField: "ShoreSheet", Shore: new WiredSheet(SheetWidth, (OutdoorSheetLayout.ShoreRows + 9) * Unit));

    /// <summary>只换掉一种地形那一格，别的照旧。</summary>
    private static OutdoorWiring With(OutdoorWiring wiring, OutdoorTerrain terrain, int dataTerrain) =>
        wiring with
        {
            Terrains = [.. wiring.Terrains.Select(slot => slot.Terrain == terrain ? slot with { DataTerrain = dataTerrain } : slot)],
        };

    /// <summary>岸边那张比排法高几行：往下加行留着地方，不报。</summary>
    [Fact]
    public void 配齐了不报()
    {
        Assert.Empty(OutdoorWiringCheck.Problems(Good()));
    }

    [Fact]
    public void 数据层没接上报那一格()
    {
        var problems = OutdoorWiringCheck.Problems(Good() with { Data = null });

        Assert.Contains("DataLayer 没接上", Assert.Single(problems));
    }

    [Fact]
    public void 数据层没有TileSet()
    {
        var good = Good();
        var problems = OutdoorWiringCheck.Problems(good with { Data = good.Data! with { TerrainSets = null } });

        Assert.Contains("没有 TileSet", Assert.Single(problems));
    }

    /// <summary>数据层的格要与图块表一格一样大：显示层的图块按图块表一格建，大小不一样就对不上数据层的格。</summary>
    [Fact]
    public void 数据层的格与图块表一格不一样大()
    {
        var good = Good();
        var problems = OutdoorWiringCheck.Problems(good with { Data = good.Data! with { TileWidth = Unit * 2 } });

        Assert.Contains($"{Unit * 2}×{Unit}", Assert.Single(problems));
    }

    [Theory]
    [InlineData(-1, "DataTerrainSet 没填")]
    [InlineData(1, "只有 1 个地形集")]
    public void 地形集没填或超出(int terrainSet, string expected)
    {
        var problems = OutdoorWiringCheck.Problems(Good() with { TerrainSet = terrainSet });

        Assert.Contains(expected, Assert.Single(problems));
    }

    [Theory]
    [InlineData(-1, "GrassTerrain 没填")]
    [InlineData(4, "GrassTerrain 填的是 4")]
    public void 一种地形的编号没填或超出(int dataTerrain, string expected)
    {
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Grass, dataTerrain));

        Assert.Contains(expected, Assert.Single(problems));
    }

    /// <summary>草与裸土都填了 1：报一行，两格都点到；没指给的那一种（grass）不另报，它就是填错的那一格要填的。</summary>
    [Fact]
    public void 同一种指了两次报一行_不另报没指给的()
    {
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Grass, 1));

        var line = Assert.Single(problems);
        Assert.Contains("DirtTerrain、GrassTerrain 都填了 1（「baresoil」）", line);
    }

    [Fact]
    public void 地形集里有一种没指给四格里的任何一格()
    {
        var good = Good();
        var problems = OutdoorWiringCheck.Problems(good with { Data = good.Data! with { TerrainSets = [[.. Names, "lava"]] } });

        Assert.Contains("「lava」（编号 4）", Assert.Single(problems));
    }

    [Fact]
    public void 图块表没放()
    {
        var problems = OutdoorWiringCheck.Problems(Good() with { Ground = null, Shore = null });

        Assert.Equal(2, problems.Count);
        Assert.Contains("GroundSheet 没放图", problems[0]);
        Assert.Contains("ShoreSheet 没放图", problems[1]);
    }

    [Theory]
    [InlineData(1, 0, "宽")]
    [InlineData(0, -1, "高")]
    [InlineData(0, 3, "整格")]
    public void 地面那张大小不对(int widthOff, int heightOff, string expected)
    {
        var height = (OutdoorSheetLayout.GroundRows * Unit) + (heightOff < 0 ? -Unit : heightOff);
        var problems = OutdoorWiringCheck.Problems(Good() with { Ground = new WiredSheet(SheetWidth + widthOff, height) });

        Assert.Contains(expected, Assert.Single(problems));
    }

    [Fact]
    public void 几处不对一次全报()
    {
        var problems = OutdoorWiringCheck.Problems(
            With(Good() with { Data = null, Shore = null }, OutdoorTerrain.Deep, -1));

        Assert.Equal(3, problems.Count);
    }
}
