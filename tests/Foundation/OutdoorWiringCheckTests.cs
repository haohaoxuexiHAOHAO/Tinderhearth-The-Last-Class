using Tinderhearth.Rules.Foundation.Terrain;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>显示层一种地形一层的接线：配齐了不报，配错的几处一次全报，一处一行。</summary>
/// <remarks>
/// 数据层照基地那一份配：一个地形集，四种地形依次叫 grass、baresoil、shallowwater、deepwater。
/// 四层共用一份 TileSet，里面只建了几层要用的格。检查器里每一格叫什么，用例里照引擎层导出属性的名字写。
/// </remarks>
public class OutdoorWiringCheckTests
{
    private const ulong DataNode = 1;
    private const ulong SharedTileSet = 100;
    private const ulong OtherTileSet = 200;

    private static readonly IReadOnlyList<string> Names = ["grass", "baresoil", "shallowwater", "deepwater"];

    private static readonly OutdoorTerrain[] Order =
        [OutdoorTerrain.Dirt, OutdoorTerrain.Grass, OutdoorTerrain.Shallow, OutdoorTerrain.Deep];

    /// <summary>每种地形在数据层地形集里的编号，照基地那一份。</summary>
    private static int DataTerrainOf(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Dirt => 1,
        OutdoorTerrain.Grass => 0,
        OutdoorTerrain.Shallow => 2,
        _ => 3,
    };

    private static WiredSheet Sheet(SheetSourceState state, IEnumerable<SheetCell> tiles, ulong tileSet = SharedTileSet) =>
        new(tileSet, state, tiles.ToHashSet());

    private static OutdoorWiring Good()
    {
        var sheet = Sheet(SheetSourceState.Ready, Order.SelectMany(OutdoorLayers.CellsUsedBy));
        return new OutdoorWiring(
            DataField: "DataLayer",
            Data: new WiredDataLayer("TerrainData", DataNode, TerrainSets: [Names], TileWidth: 16, TileHeight: 16),
            TerrainSetField: "DataTerrainSet", TerrainSet: 0,
            SheetField: "SheetSourceId", SheetSource: 0,
            Terrains:
            [
                .. Order.Select(terrain => new TerrainSlots(
                    terrain,
                    LayerField: $"{terrain}Layer",
                    Layer: new WiredLayer($"{terrain}", Node: 10 + (ulong)terrain, sheet),
                    TerrainField: $"{terrain}Terrain",
                    DataTerrain: DataTerrainOf(terrain))),
            ]);
    }

    /// <summary>只换掉一种地形那两格，别的照旧。</summary>
    private static OutdoorWiring With(OutdoorWiring wiring, OutdoorTerrain terrain, Func<TerrainSlots, TerrainSlots> change) =>
        wiring with { Terrains = [.. wiring.Terrains.Select(slot => slot.Terrain == terrain ? change(slot) : slot)] };

    /// <summary>四层都换成同一份 TileSet。</summary>
    private static OutdoorWiring AllOn(OutdoorWiring wiring, WiredSheet sheet) =>
        wiring with { Terrains = [.. wiring.Terrains.Select(slot => slot with { Layer = slot.Layer! with { Sheet = sheet } })] };

    /// <summary>TileSet 里只建了要用的格：那一套两头那两格与崖那一片都没建，用不着，不报。</summary>
    [Fact]
    public void 配齐了不报()
    {
        Assert.Empty(OutdoorWiringCheck.Problems(Good()));
    }

    [Fact]
    public void 少接一层报那一格()
    {
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Grass, slot => slot with { Layer = null }));

        Assert.Contains("GrassLayer 没接上", Assert.Single(problems));
    }

    /// <summary>浅水那一格接的是草那一层的节点：只报一次，两格都点到。</summary>
    [Fact]
    public void 同一层接了两格只报一次()
    {
        var good = Good();
        var grass = good.Terrains.Single(slot => slot.Terrain == OutdoorTerrain.Grass).Layer;
        var problems = OutdoorWiringCheck.Problems(With(good, OutdoorTerrain.Shallow, slot => slot with { Layer = grass }));

        Assert.Contains("GrassLayer、ShallowLayer 接的是同一层（Grass）", Assert.Single(problems));
    }

    /// <summary>深水那一格接成了数据层：报那一格；数据层自己那份 TileSet 不当显示层的核。</summary>
    [Fact]
    public void 接成数据层报那一格()
    {
        var data = new WiredLayer("TerrainData", DataNode, Sheet(SheetSourceState.Missing, [], OtherTileSet));
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Deep, slot => slot with { Layer = data }));

        Assert.Contains("DeepLayer 接的是数据层（TerrainData）", Assert.Single(problems));
    }

    [Fact]
    public void 那一层没有TileSet()
    {
        var problems = OutdoorWiringCheck.Problems(
            With(Good(), OutdoorTerrain.Grass, slot => slot with { Layer = slot.Layer! with { Sheet = null } }));

        Assert.Contains("Grass 那一层没有 TileSet", Assert.Single(problems));
    }

    /// <summary>浅水那一格也填了草的编号：报这一处重复，空出来的 shallowwater 不另报。</summary>
    [Fact]
    public void 同一种地形指了两次只报重复()
    {
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Shallow, slot => slot with { DataTerrain = 0 }));

        Assert.Contains("GrassTerrain、ShallowTerrain 都填了 0（「grass」）", Assert.Single(problems));
    }

    [Fact]
    public void 地形集里有一种没指给任何一层()
    {
        var good = Good();
        var problems = OutdoorWiringCheck.Problems(good with { Data = good.Data! with { TerrainSets = [[.. Names, "sand"]] } });

        Assert.Contains($"「sand」（编号 {Names.Count}）没指给任何一层", Assert.Single(problems));
    }

    [Fact]
    public void 地形编号超出地形集()
    {
        var problems = OutdoorWiringCheck.Problems(With(Good(), OutdoorTerrain.Deep, slot => slot with { DataTerrain = Names.Count }));

        Assert.Contains($"DeepTerrain 填的是 {Names.Count}", Assert.Single(problems));
    }

    [Fact]
    public void 地形集编号超出数据层的TileSet()
    {
        var problems = OutdoorWiringCheck.Problems(Good() with { TerrainSet = 1 });

        Assert.Contains("DataTerrainSet 填的是 1", Assert.Single(problems));
    }

    [Fact]
    public void 没填的几格各报一次()
    {
        var wiring = With(Good() with { TerrainSet = -1, SheetSource = -1 }, OutdoorTerrain.Dirt, slot => slot with { DataTerrain = -1 });
        var problems = OutdoorWiringCheck.Problems(wiring);

        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, problem => problem.StartsWith("DataTerrainSet 没填"));
        Assert.Contains(problems, problem => problem.StartsWith("SheetSourceId 没填"));
        Assert.Contains(problems, problem => problem.StartsWith("DirtTerrain 没填"));
    }

    [Fact]
    public void 数据层没接只报那一格()
    {
        Assert.Contains("DataLayer 没接上", Assert.Single(OutdoorWiringCheck.Problems(Good() with { Data = null })));
    }

    [Fact]
    public void 格大小有奇数边()
    {
        var good = Good();
        var problems = OutdoorWiringCheck.Problems(good with { Data = good.Data! with { TileWidth = 15 } });

        Assert.Contains("15×16", Assert.Single(problems));
    }

    /// <summary>四层共用的那份 TileSet 少建了草那一层要用的头一格与最后一格。</summary>
    [Fact]
    public void 少建的格逐格列出()
    {
        var good = Good();
        var grass = OutdoorLayers.CellsUsedBy(OutdoorTerrain.Grass);
        SheetCell[] lost = [grass[0], grass[^1]];
        var tiles = good.Terrains[0].Layer!.Sheet!.Tiles.Except(lost);

        var problem = Assert.Single(OutdoorWiringCheck.Problems(AllOn(good, Sheet(SheetSourceState.Ready, tiles))));
        Assert.Contains($"Grass 那一层画草，TileSet 的源 0 里少了这几格：({lost[0].Column}, {lost[0].Row})、({lost[1].Column}, {lost[1].Row})", problem);
    }

    /// <summary>深水那一层另用一份空的 TileSet：说一格都没有，不逐格列。</summary>
    [Fact]
    public void 要用的格一格都没有时不逐格列()
    {
        var empty = Sheet(SheetSourceState.Ready, [], OtherTileSet);
        var problems = OutdoorWiringCheck.Problems(
            With(Good(), OutdoorTerrain.Deep, slot => slot with { Layer = slot.Layer! with { Sheet = empty } }));

        var problem = Assert.Single(problems);
        Assert.Contains("一格都没有", problem);
        Assert.DoesNotContain("少了这几格", problem);
    }

    [Fact]
    public void 共用的TileSet里没有那个源只报一次()
    {
        var problems = OutdoorWiringCheck.Problems(AllOn(Good(), Sheet(SheetSourceState.Missing, [])));

        Assert.Contains("Dirt、Grass、Shallow、Deep 那几层的 TileSet 里没有源 0", Assert.Single(problems));
    }

    /// <summary>源的 ID 没填、草那一层没接、深水与浅水填了同一个编号：三处一起报。</summary>
    [Fact]
    public void 几处不对一次全报()
    {
        var wiring = With(Good() with { SheetSource = -1 }, OutdoorTerrain.Grass, slot => slot with { Layer = null });
        wiring = With(wiring, OutdoorTerrain.Deep, slot => slot with { DataTerrain = DataTerrainOf(OutdoorTerrain.Shallow) });

        Assert.Equal(3, OutdoorWiringCheck.Problems(wiring).Count);
    }
}
