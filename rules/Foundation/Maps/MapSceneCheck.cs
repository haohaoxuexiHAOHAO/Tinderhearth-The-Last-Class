namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一张图的场景里摆的出口与门，与那张图在出口表里写的对不对得上：少了哪个、多了哪个，一次列全。</summary>
/// <remarks>
/// 两边按名字对：出口表里一条出口或一扇门的 Id，就是场景里那一组下面那个节点的名字。少了的那个，人从那边走过来时没处站；
/// 多了的那个，推够了或点了也不知道通向哪。出口与门各对各的：表里写的是门、场景里摆成出口，也算对不上。
/// 引擎层把场景里那几个节点的名字分成出口与门交过来，判在这里。
/// </remarks>
public static class MapSceneCheck
{
    /// <summary>对不上的地方，一行一处；对得上时是空的。</summary>
    /// <param name="map">这张图在出口表里的那一份。</param>
    /// <param name="exitsInScene">场景里那一组下面那几个出口节点的名字。</param>
    /// <param name="doorsInScene">场景里那一组下面那几个门节点的名字。</param>
    public static IReadOnlyList<string> Problems(MapDefinition map, IEnumerable<string> exitsInScene, IEnumerable<string> doorsInScene)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(exitsInScene);
        ArgumentNullException.ThrowIfNull(doorsInScene);

        var problems = new List<string>();
        Compare(map, "出口", "出口节点", [.. map.Exits.Select(e => (e.Id, $"图「{e.ToMap}」的出口「{e.ToExit}」"))], exitsInScene, problems);
        Compare(map, "门", "门节点", [.. map.Doors.Select(d => (d.Id, $"图「{d.ToMap}」的门「{d.ToDoor}」"))], doorsInScene, problems);
        return problems;
    }

    private static void Compare(
        MapDefinition map, string kind, string node, IReadOnlyList<(string Id, string To)> listed, IEnumerable<string> inScene, List<string> problems)
    {
        var present = inScene.ToHashSet(StringComparer.Ordinal);
        foreach (var (id, to) in listed.Where(l => !present.Contains(l.Id)))
        {
            problems.Add($"场景里少了{kind}「{id}」：图「{map.Id}」的出口表写着它通向{to}，那一组下面要有一个叫这个名字的{node}");
        }

        foreach (var name in present.Order(StringComparer.Ordinal).Where(n => listed.All(l => l.Id != n)))
        {
            problems.Add($"场景里多了{kind}「{name}」：图「{map.Id}」的出口表里没有这一{(kind == "门" ? "扇" : "条")}{kind} —— 节点名要与表里的一样，"
                + $"或者先往内容目录 {MapDefinition.ContentDirectory}/ 下那一份里添一{(kind == "门" ? "扇" : "条")}");
        }
    }
}
