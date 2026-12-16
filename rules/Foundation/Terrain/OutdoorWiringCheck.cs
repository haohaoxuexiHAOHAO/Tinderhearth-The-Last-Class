using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>检查器里接上的数据层，由引擎层读出来。</summary>
/// <param name="Name">节点名，报错时给作者认。</param>
/// <param name="TerrainSets">它的 TileSet 里每个地形集各有哪几种地形，下标是编号、值是名字；没有 TileSet 是 <c>null</c>。</param>
/// <param name="TileWidth">TileSet 的格宽，以像素计。</param>
/// <param name="TileHeight">TileSet 的格高，以像素计。</param>
public sealed record WiredDataLayer(string Name, IReadOnlyList<IReadOnlyList<string>>? TerrainSets, int TileWidth, int TileHeight);

/// <summary>一种地形在检查器里填编号的那一格。</summary>
/// <param name="Terrain">哪一种。</param>
/// <param name="Field">那一格叫什么，报错时照它说。</param>
/// <param name="DataTerrain">那一格填的数：这种地形是数据层地形集里的第几种；没填是 -1。</param>
public sealed record TerrainSlot(OutdoorTerrain Terrain, string Field, int DataTerrain);

/// <summary>检查器里拖进去的一张图块表：多大，以像素计。</summary>
/// <param name="Width">几像素宽。</param>
/// <param name="Height">几像素高。</param>
public sealed record WiredSheet(int Width, int Height);

/// <summary>画显示层的那个节点在检查器里接的数据层、地形编号与两张图块表，由引擎层读出来。材质另核，见 <see cref="OutdoorLookCheck"/>。</summary>
/// <param name="DataField">接数据层的那一格叫什么。</param>
/// <param name="Data">数据层；没接是 <c>null</c>。</param>
/// <param name="TerrainSetField">填地形集编号的那一格叫什么。</param>
/// <param name="TerrainSet">那一格填的数；没填是 -1。</param>
/// <param name="Terrains">四种地形各自填编号的那一格。</param>
/// <param name="GroundField">放地面那张图块表的那一格叫什么。</param>
/// <param name="Ground">地面那张图块表；没放是 <c>null</c>。</param>
/// <param name="ShoreField">放岸边那张图块表的那一格叫什么。</param>
/// <param name="Shore">岸边那张图块表；没放是 <c>null</c>。</param>
public sealed record OutdoorWiring(
    string DataField, WiredDataLayer? Data,
    string TerrainSetField, int TerrainSet,
    IReadOnlyList<TerrainSlot> Terrains,
    string GroundField, WiredSheet? Ground,
    string ShoreField, WiredSheet? Shore);

/// <summary>画显示层的那个节点接得对不对：载入时核一次，几处不对一次全报，一处一行。</summary>
/// <remarks>
/// 这里核的都会让地面悄悄画错或画不出来而不报错：数据层里有一种地形没指给四种里的任何一种，用它刷的格子是空的；
/// 同一种指了两次，有一种就画成了另一种；图块表不是排法那么大，取格子时取到图外面去，那几格是空的。
/// </remarks>
public static class OutdoorWiringCheck
{
    /// <summary>核检查器里接的全部。全对返回空表。</summary>
    public static IReadOnlyList<string> Problems(OutdoorWiring wiring)
    {
        ArgumentNullException.ThrowIfNull(wiring);

        var problems = new List<string>();
        var names = DataProblems(wiring, problems);
        TerrainProblems(wiring, names, problems);
        SheetProblems(wiring.GroundField, wiring.Ground, "地面", OutdoorSheetLayout.GroundRows, problems);
        SheetProblems(wiring.ShoreField, wiring.Shore, "岸边", OutdoorSheetLayout.ShoreRows, problems);
        return problems;
    }

    /// <summary>数据层与地形集。返回所填那个地形集里每种地形的名字；读不出来是 <c>null</c>。</summary>
    private static IReadOnlyList<string>? DataProblems(OutdoorWiring wiring, List<string> problems)
    {
        WiredDataLayer? data = wiring.Data;
        var unit = UIMetrics.BaseUnit;
        if (data is null)
        {
            problems.Add($"{wiring.DataField} 没接上：要接的是你刷地形的那一层");
        }
        else if (data.TerrainSets is null)
        {
            problems.Add($"数据层（{data.Name}）没有 TileSet");
        }
        else if (data.TileWidth != unit || data.TileHeight != unit)
        {
            problems.Add($"数据层（{data.Name}）的格大小是 {data.TileWidth}×{data.TileHeight}：图块表一格是 {unit}×{unit}，两边要一样");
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

    /// <summary>四格填的地形编号：没填、超出地形集、同一种指了两次；都对时再看地形集里有没有哪一种没指给四种里的任何一种。</summary>
    private static void TerrainProblems(OutdoorWiring wiring, IReadOnlyList<string>? names, List<string> problems)
    {
        var settled = true;
        foreach (var slot in wiring.Terrains)
        {
            if (slot.DataTerrain < 0)
            {
                problems.Add($"{slot.Field} 没填：填{Label(slot.Terrain)}在数据层地形集里的编号");
                settled = false;
            }
            else if (names is not null && slot.DataTerrain >= names.Count)
            {
                var count = names.Count == 0 ? "一种地形都没有" : $"只有 {names.Count} 种地形，编号从 0 到 {names.Count - 1}";
                problems.Add($"{slot.Field} 填的是 {slot.DataTerrain}，数据层的地形集 {wiring.TerrainSet} 里{count}");
                settled = false;
            }
        }

        foreach (var same in wiring.Terrains.Where(slot => slot.DataTerrain >= 0).GroupBy(slot => slot.DataTerrain))
        {
            if (same.Count() > 1)
            {
                var name = names is not null && same.Key < names.Count ? $"（「{names[same.Key]}」）" : "";
                var fields = string.Join("、", same.Select(slot => slot.Field));
                problems.Add($"{fields} 都填了 {same.Key}{name}：一种地形只填一格");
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
                problems.Add($"数据层的地形集 {wiring.TerrainSet} 里，「{names[terrain]}」（编号 {terrain}）没填进四格里的任何一格："
                    + "用它刷的格子在显示层上是空的");
            }
        }
    }

    /// <summary>一张图块表：放了没有，宽是不是排法那么宽，高够不够、是不是整格。</summary>
    private static void SheetProblems(string field, WiredSheet? sheet, string which, int rows, List<string> problems)
    {
        var unit = UIMetrics.BaseUnit;
        if (sheet is null)
        {
            problems.Add($"{field} 没放图：要放{which}那张图块表");
            return;
        }

        var width = OutdoorSheetLayout.WidthCells * unit;
        if (sheet.Width != width)
        {
            problems.Add($"{field} 那张图宽 {sheet.Width} 像素：{which}那张图块表是 {OutdoorSheetLayout.WidthCells} 格、{width} 像素宽");
        }

        if (sheet.Height < rows * unit || sheet.Height % unit != 0)
        {
            problems.Add($"{field} 那张图高 {sheet.Height} 像素：{which}那张图块表用到第 {rows} 行，"
                + $"至少 {rows * unit} 像素，而且是整格（一格 {unit} 像素）");
        }
    }

    private static string Label(OutdoorTerrain terrain) => terrain switch
    {
        OutdoorTerrain.Dirt => "裸土",
        OutdoorTerrain.Grass => "草",
        OutdoorTerrain.Shallow => "浅水",
        OutdoorTerrain.Deep => "深水",
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "不是四种地形里的一种"),
    };
}
