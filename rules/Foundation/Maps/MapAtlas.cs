using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>全部能走动的图，读进来时已经互相核过：每条出口与每扇门通向的图与口子都在册，基地正好一张。</summary>
/// <remarks>
/// 启动时那一次核对与换图读的是同一处（<see cref="Load"/>）。对不上的一次全报，一行一处：出口或门指的图或口子不在册、
/// 一张图上出口与门重名、通向它自己那张图、一张图一个口子都没有、两张图用同一个场景、基地不是正好一张、一扇门连着两栋建筑。
/// 场景里摆的出口与门与这张表对不对得上，要等那张图的场景读进来才判得了，在 <see cref="MapSceneCheck"/>。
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

    /// <summary>一共几扇门，每张图各算各的：一栋房子的门在外面那张图上一扇、里面那张图上一扇。</summary>
    public int DoorCount => Maps.Values.Sum(m => m.Doors.Count);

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
            if (map.Exits.Count == 0 && map.Doors.Count == 0)
            {
                problems.Add($"图「{map.Id}」一条出口、一扇门都没有 —— 走进去就出不来");
            }

            // 出口与门摆在场景里同一组下面，节点名不能重，所以两样合起来各叫各的名字。
            var names = map.Exits.Select(e => e.Id).Concat(map.Doors.Select(d => d.Id));
            foreach (var name in names.GroupBy(n => n, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                problems.Add($"图「{map.Id}」的出口与门里「{name.Key}」写了 {name.Count()} 次 —— 一张图上的出口与门各叫各的名字");
            }

            // 出口指出口，门指门：人从哪一种口子出去，就从那边同一种口子进来。
            foreach (var exit in map.Exits)
            {
                var where = $"图「{map.Id}」的出口「{exit.Id}」";
                if (TargetOf(maps, map, where, exit.ToMap, problems) is { } target && target.ExitOf(exit.ToExit) is null)
                {
                    problems.Add($"{where}通向图「{target.Id}」的出口「{exit.ToExit}」，那张图没有这条出口"
                        + $"（{Listing(target.Exits.Select(e => e.Id), "条出口")}）");
                }
            }

            foreach (var door in map.Doors)
            {
                var where = $"图「{map.Id}」的门「{door.Id}」";
                if (TargetOf(maps, map, where, door.ToMap, problems) is not { } target)
                {
                    continue;
                }

                if (target.DoorOf(door.ToDoor) is null)
                {
                    problems.Add($"{where}通向图「{target.Id}」的门「{door.ToDoor}」，那张图没有这扇门"
                        + $"（{Listing(target.Doors.Select(d => d.Id), "扇门")}）");
                }

                // 门的按键提示照两边各是哪一种挑动词（rules/UI/PassageWords.cs），两栋建筑之间的门写什么还没定。
                if (map.Kind == MapKind.Building && target.Kind == MapKind.Building)
                {
                    problems.Add($"{where}通向的图「{target.Id}」也是一栋建筑 —— 两栋建筑之间的门写进入还是离开还没定，"
                        + "定了再加（设计仓 design/界面系统.md 的「按键提示」）");
                }
            }
        }

        return problems.Count == 0
            ? new MapAtlas(maps, homes[0])
            : throw new InvalidDataException($"图与出口表有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
    }

    /// <summary>一条出口或一扇门通向的那张图：在册、不是它自己那张就交回它；不对就记一处、交回 <c>null</c>。</summary>
    private static MapDefinition? TargetOf(
        IReadOnlyDictionary<string, MapDefinition> maps, MapDefinition map, string where, string toMap, List<string> problems)
    {
        if (toMap == map.Id)
        {
            problems.Add($"{where}通向它自己那张图 —— 要通向别的图");
            return null;
        }

        if (maps.TryGetValue(toMap, out var target))
        {
            return target;
        }

        problems.Add($"{where}通向的图「{toMap}」不在册（在册的有：{string.Join("、", maps.Keys.Order(StringComparer.Ordinal))}）");
        return null;
    }

    /// <summary>那张图上有哪几个，写进报错里。</summary>
    private static string Listing(IEnumerable<string> names, string unit)
    {
        var list = names.ToList();
        return list.Count == 0 ? $"它一{unit}都没有" : $"它有：{string.Join("、", list)}";
    }
}
