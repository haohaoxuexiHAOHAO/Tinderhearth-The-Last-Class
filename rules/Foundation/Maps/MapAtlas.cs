using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>全部能走动的图，读进来时已经互相核过：每条出口通向的图与出口都在册，基地正好一张。</summary>
/// <remarks>
/// 启动时那一次核对与换图读的是同一处（<see cref="Load"/>）。对不上的一次全报，一行一处：出口指的图或出口不在册、
/// 一张图上两条出口同名、出口通向它自己那张图、两张图用同一个场景、基地不是正好一张。
/// 场景里摆的出口与这张表对不对得上，要等那张图的场景读进来才判得了，在 <see cref="MapSceneCheck"/>。
/// </remarks>
public sealed class MapAtlas
{
    private MapAtlas(IReadOnlyDictionary<string, MapDefinition> maps, MapDefinition home)
    {
        Maps = maps;
        Home = home;
    }

    /// <summary>全部的图，按标识取。</summary>
    public IReadOnlyDictionary<string, MapDefinition> Maps { get; }

    /// <summary>基地那一张。</summary>
    public MapDefinition Home { get; }

    /// <summary>一共几条出口，每张图各算各的。</summary>
    public int ExitCount => Maps.Values.Sum(m => m.Exits.Count);

    /// <summary>图的名字要在文本表里有的那几条。</summary>
    public IReadOnlyList<string> TextKeys => [.. Maps.Values.OrderBy(m => m.Id, StringComparer.Ordinal).Select(m => m.NameKey)];

    /// <summary>按标识取一张图；不在册当场抛，并写出在册的有哪几张。</summary>
    public MapDefinition MapOf(string id) =>
        Maps.TryGetValue(id, out var map)
            ? map
            : throw new KeyNotFoundException($"图「{id}」不在册（在册的有：{string.Join("、", Maps.Keys.Order(StringComparer.Ordinal))}）");

    /// <summary>从内容目录里读全部的图，再互相核一遍。</summary>
    public static MapAtlas Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Build(catalog.ResolveById(MapDefinition.ContentDirectory, e => MapDefinition.Parse(e.Text, e.RelativePath), m => m.Id));
    }

    /// <summary>从已经各自读出来的图建一份，对不上的一次全报。</summary>
    /// <remarks>测试从这里进，不经内容目录；内容都从 <see cref="Load"/> 走，最后也落到这里。</remarks>
    public static MapAtlas Build(IReadOnlyDictionary<string, MapDefinition> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);

        var problems = new List<string>();
        var ordered = maps.Values.OrderBy(m => m.Id, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0)
        {
            problems.Add($"内容目录 {MapDefinition.ContentDirectory}/ 下一张图都没有");
        }

        var homes = ordered.Where(m => m.Home).ToList();
        if (ordered.Count > 0 && homes.Count != 1)
        {
            problems.Add(homes.Count == 0
                ? "没有一张图的 home 是 true —— 基地那一张要写成 true，离开它时整张摘下留着"
                : $"home 是 true 的图有 {homes.Count} 张（{string.Join("、", homes.Select(m => m.Id))}）—— 只有基地那一张是");
        }

        foreach (var scene in ordered.GroupBy(m => m.Scene, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"图「{string.Join("」「", scene.Select(m => m.Id))}」用的是同一个场景 {scene.Key} —— 一个场景只能是一张图");
        }

        foreach (var map in ordered)
        {
            foreach (var name in map.Exits.GroupBy(e => e.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                problems.Add($"图「{map.Id}」的出口「{name.Key}」写了 {name.Count()} 次 —— 一张图上的出口各叫各的名字");
            }

            foreach (var exit in map.Exits)
            {
                problems.AddRange(LinkProblems(maps, map, exit));
            }
        }

        return problems.Count == 0
            ? new MapAtlas(maps, homes[0])
            : throw new InvalidDataException($"图与出口表有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
    }

    private static IEnumerable<string> LinkProblems(IReadOnlyDictionary<string, MapDefinition> maps, MapDefinition map, MapExitLink exit)
    {
        var where = $"图「{map.Id}」的出口「{exit.Id}」";
        if (exit.ToMap == map.Id)
        {
            yield return $"{where}通向它自己那张图 —— 出口要通向相邻的图";
            yield break;
        }

        if (!maps.TryGetValue(exit.ToMap, out var target))
        {
            yield return $"{where}通向的图「{exit.ToMap}」不在册（在册的有：{string.Join("、", maps.Keys.Order(StringComparer.Ordinal))}）";
            yield break;
        }

        if (target.ExitOf(exit.ToExit) is null)
        {
            yield return $"{where}通向图「{target.Id}」的出口「{exit.ToExit}」，那张图没有这条出口"
                + $"（它有：{string.Join("、", target.Exits.Select(e => e.Id))}）";
        }
    }
}
