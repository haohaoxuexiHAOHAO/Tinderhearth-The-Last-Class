namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>一份 TileSet 里，检查器填的那个源是什么样。</summary>
public enum SheetSourceState
{
    /// <summary>TileSet 里没有这个 ID 的源。</summary>
    Missing,

    /// <summary>有这个 ID，但不是图集源。</summary>
    NotAtlas,

    /// <summary>是图集源，但没有图。</summary>
    NoTexture,

    /// <summary>是图集源，有图。</summary>
    Ready,
}

/// <summary>一份 TileSet 里图块表那个源，由引擎层读出来。</summary>
/// <param name="TileSet">哪一份 TileSet。几层共用一份时，这个值一样。</param>
/// <param name="State">那个源是什么样。</param>
/// <param name="Tiles">那个源里建了瓦片的格；不是 <see cref="SheetSourceState.Ready"/> 时是空的。</param>
public sealed record WiredSheet(ulong TileSet, SheetSourceState State, IReadOnlySet<SheetCell> Tiles);

/// <summary>检查器里接上的一层显示层，由引擎层读出来。</summary>
/// <param name="Name">节点名，报错时给作者认。</param>
/// <param name="Node">哪一个节点。同一个节点接在两格里，这个值一样。</param>
/// <param name="Sheet">它的 TileSet 里图块表那个源；这一层没有 TileSet 是 <c>null</c>。</param>
public sealed record WiredLayer(string Name, ulong Node, WiredSheet? Sheet);

/// <summary>检查器里接上的数据层，由引擎层读出来。</summary>
/// <param name="Name">节点名。</param>
/// <param name="Node">哪一个节点：显示层那几格接成它时报错。</param>
/// <param name="TerrainSets">它的 TileSet 里每个地形集各有哪几种地形，下标是编号、值是名字；没有 TileSet 是 <c>null</c>。</param>
/// <param name="TileWidth">TileSet 的格宽，以像素计。</param>
/// <param name="TileHeight">TileSet 的格高，以像素计。</param>
public sealed record WiredDataLayer(
    string Name, ulong Node, IReadOnlyList<IReadOnlyList<string>>? TerrainSets, int TileWidth, int TileHeight);

/// <summary>一种地形在检查器里的那两格。</summary>
/// <param name="Terrain">哪一种。</param>
/// <param name="LayerField">接层的那一格叫什么，报错时照它说。</param>
/// <param name="Layer">那一格接上的层；没接是 <c>null</c>。</param>
/// <param name="TerrainField">填地形编号的那一格叫什么。</param>
/// <param name="DataTerrain">那一格填的数：这种地形是数据层地形集里的第几种；没填是 -1。</param>
public sealed record TerrainSlots(
    OutdoorTerrain Terrain, string LayerField, WiredLayer? Layer, string TerrainField, int DataTerrain);

/// <summary>画显示层的那个节点在检查器里接的全部，由引擎层读出来。</summary>
/// <param name="DataField">接数据层的那一格叫什么。</param>
/// <param name="Data">数据层；没接是 <c>null</c>。</param>
/// <param name="TerrainSetField">填地形集编号的那一格叫什么。</param>
/// <param name="TerrainSet">那一格填的数；没填是 -1。</param>
/// <param name="SheetField">填图块表那个源的 ID 的那一格叫什么。</param>
/// <param name="SheetSource">那一格填的数；没填是 -1。</param>
/// <param name="Terrains">四种地形各自那两格，照叠放顺序。</param>
public sealed record OutdoorWiring(
    string DataField, WiredDataLayer? Data,
    string TerrainSetField, int TerrainSet,
    string SheetField, int SheetSource,
    IReadOnlyList<TerrainSlots> Terrains);

/// <summary>显示层一种地形一层的接线对不对：载入时核一次，几处不对一次全报，一处一行。</summary>
/// <remarks>
/// 这里核的都会让地面悄悄画错或画不出来而不报错：少接一层，那种地形就没了；同一层接两格、同一种地形指两次，
/// 后画的冲掉先画的；数据层里有一种地形没指给任何一层，用它刷的格子是空的；TileSet 里少建一格，那一格画上去是空的。
/// 叠放的先后在场景面板里，看得见，这里不核。
/// </remarks>
public static class OutdoorWiringCheck
{
    /// <summary>核检查器里接的全部。全对返回空表。</summary>
    public static IReadOnlyList<string> Problems(OutdoorWiring wiring)
    {
        ArgumentNullException.ThrowIfNull(wiring);

        var problems = new List<string>();
        var names = DataProblems(wiring, problems);
        if (wiring.SheetSource < 0)
        {
            problems.Add($"{wiring.SheetField} 没填：填显示层那份 TileSet 里图块表那个源的 ID，从 0 数起");
        }

        LayerProblems(wiring, problems);
        TerrainProblems(wiring, names, problems);
        if (wiring.SheetSource >= 0)
        {
            SheetProblems(wiring, problems);
        }

        return problems;
    }

    /// <summary>数据层与地形集。返回所填那个地形集里每种地形的名字；读不出来是 <c>null</c>。</summary>
    private static IReadOnlyList<string>? DataProblems(OutdoorWiring wiring, List<string> problems)
    {
        WiredDataLayer? data = wiring.Data;
        if (data is null)
        {
            problems.Add($"{wiring.DataField} 没接上：要接的是你刷地形的那一层");
        }
        else if (data.TerrainSets is null)
        {
            problems.Add($"数据层（{data.Name}）没有 TileSet");
        }
        else if (data.TileWidth % 2 != 0 || data.TileHeight % 2 != 0)
        {
            problems.Add($"数据层（{data.Name}）的格大小是 {data.TileWidth}×{data.TileHeight}，有奇数边："
                + "显示层要错开半格，奇数会错开半个像素");
        }

        if (wiring.TerrainSet < 0)
        {
            problems.Add($"{wiring.TerrainSetField} 没填：填数据层那份 TileSet 里地形集的编号，从 0 数起");
            return null;
        }

        if (data?.TerrainSets is not { } sets)
        {
            return null;
        }

        if (wiring.TerrainSet >= sets.Count)
        {
            var count = sets.Count == 0 ? "一个地形集都没有" : $"只有 {sets.Count} 个地形集，编号从 0 到 {sets.Count - 1}";
            problems.Add($"{wiring.TerrainSetField} 填的是 {wiring.TerrainSet}，数据层（{data.Name}）的 TileSet 里{count}");
            return null;
        }

        return sets[wiring.TerrainSet];
    }

    /// <summary>四格接的层：没接、接成数据层、同一层接了几格、那一层没有 TileSet。</summary>
    private static void LayerProblems(OutdoorWiring wiring, List<string> problems)
    {
        foreach (var slot in wiring.Terrains)
        {
            if (slot.Layer is null)
            {
                problems.Add($"{slot.LayerField} 没接上：要接的是画{Label(slot.Terrain)}的那一层");
            }
            else if (wiring.Data is { } data && slot.Layer.Node == data.Node)
            {
                problems.Add($"{slot.LayerField} 接的是数据层（{data.Name}）：画{Label(slot.Terrain)}的那一层要另建");
            }
        }

        foreach (var shared in DisplayLayers(wiring).GroupBy(slot => slot.Layer!.Node))
        {
            var layer = shared.First().Layer!;
            if (shared.Count() > 1)
            {
                problems.Add($"{string.Join("、", shared.Select(slot => slot.LayerField))} 接的是同一层（{layer.Name}）：一种地形一层");
            }

            if (layer.Sheet is null)
            {
                problems.Add($"{layer.Name} 那一层没有 TileSet");
            }
        }
    }

    /// <summary>四格填的地形编号：没填、超出地形集、同一种指了两次；都对时再看地形集里有没有哪一种没指给任何一层。</summary>
    private static void TerrainProblems(OutdoorWiring wiring, IReadOnlyList<string>? names, List<string> problems)
    {
        var settled = true;
        foreach (var slot in wiring.Terrains)
        {
            if (slot.DataTerrain < 0)
            {
                problems.Add($"{slot.TerrainField} 没填：填{Label(slot.Terrain)}在数据层地形集里的编号");
                settled = false;
            }
            else if (names is not null && slot.DataTerrain >= names.Count)
            {
                var count = names.Count == 0 ? "一种地形都没有" : $"只有 {names.Count} 种地形，编号从 0 到 {names.Count - 1}";
                problems.Add($"{slot.TerrainField} 填的是 {slot.DataTerrain}，数据层的地形集 {wiring.TerrainSet} 里{count}");
                settled = false;
            }
        }

        foreach (var same in wiring.Terrains.Where(slot => slot.DataTerrain >= 0).GroupBy(slot => slot.DataTerrain))
        {
            if (same.Count() > 1)
            {
                var name = names is not null && same.Key < names.Count ? $"（「{names[same.Key]}」）" : "";
                var fields = string.Join("、", same.Select(slot => slot.TerrainField));
                problems.Add($"{fields} 都填了 {same.Key}{name}：一种地形只指给一层");
                settled = false;
            }
        }

        // 前面几样有不对的，没指给的那一种多半就是填错的那一格要填的，再报一遍只是重复。
        if (!settled || names is null)
        {
            return;
        }

        var used = wiring.Terrains.Select(slot => slot.DataTerrain).ToHashSet();
        for (var terrain = 0; terrain < names.Count; terrain++)
        {
            if (!used.Contains(terrain))
            {
                problems.Add($"数据层的地形集 {wiring.TerrainSet} 里，「{names[terrain]}」（编号 {terrain}）没指给任何一层："
                    + "用它刷的格子在显示层上是空的");
            }
        }
    }

    /// <summary>显示层那份 TileSet 里的图块表那个源：几层共用一份的只报一次；源对了再逐层核少建了哪几格。</summary>
    private static void SheetProblems(OutdoorWiring wiring, List<string> problems)
    {
        var id = wiring.SheetSource;
        var withTileSet = DisplayLayers(wiring).Where(slot => slot.Layer!.Sheet is not null);
        foreach (var shared in withTileSet.GroupBy(slot => slot.Layer!.Sheet!.TileSet))
        {
            var sheet = shared.First().Layer!.Sheet!;
            string[] layers = [.. shared.Select(slot => slot.Layer!.Name).Distinct()];
            var who = layers.Length == 1 ? $"{layers[0]} 那一层" : $"{string.Join("、", layers)} 那几层";
            var state = sheet.State switch
            {
                SheetSourceState.Missing => $"{who}的 TileSet 里没有源 {id}：{wiring.SheetField} 要填图块表那个源的 ID",
                SheetSourceState.NotAtlas => $"{who}的 TileSet 里，源 {id} 不是图集",
                SheetSourceState.NoTexture => $"{who}的 TileSet 里，源 {id} 没有图",
                _ => null,
            };
            if (state is not null)
            {
                problems.Add(state);
                continue;
            }

            foreach (var slot in shared)
            {
                var needed = OutdoorLayers.CellsUsedBy(slot.Terrain);
                SheetCell[] missing = [.. needed.Where(cell => !sheet.Tiles.Contains(cell))];
                if (missing.Length == 0)
                {
                    continue;
                }

                problems.Add(missing.Length == needed.Count
                    ? $"{slot.Layer!.Name} 那一层画{Label(slot.Terrain)}，要用的 {needed.Count} 格在 TileSet 的源 {id} 里一格都没有："
                        + "源的 ID 是不是填错了，或者加图集时没让它自动建图块"
                    : $"{slot.Layer!.Name} 那一层画{Label(slot.Terrain)}，TileSet 的源 {id} 里少了这几格："
                        + string.Join("、", missing.Select(cell => $"({cell.Column}, {cell.Row})")));
            }
        }
    }

    /// <summary>接上了、又不是数据层的那几格。</summary>
    private static IEnumerable<TerrainSlots> DisplayLayers(OutdoorWiring wiring) =>
        wiring.Terrains.Where(slot => slot.Layer is not null && slot.Layer.Node != wiring.Data?.Node);

    private static string Label(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Dirt => "裸土",
        OutdoorTerrain.Grass => "草",
        OutdoorTerrain.Shallow => "浅水",
        OutdoorTerrain.Deep => "深水",
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "不是四种地形里的一种"),
    };
}
