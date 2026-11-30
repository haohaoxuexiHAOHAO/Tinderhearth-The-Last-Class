namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一张图的场景里摆的出口与那张图的出口表对不对得上：少了哪条、多了哪条，一次列全。</summary>
/// <remarks>
/// 两边按名字对：出口表里一条出口的 Id，就是场景里出口那一组下面那个节点的名字。少了的那条，人从那边走过来时没处站；
/// 多了的那条，推着走够了也不知道通向哪。引擎层把场景里那几个出口节点的名字交过来，判在这里。
/// </remarks>
public static class MapSceneCheck
{
    /// <summary>对不上的地方，一行一处；对得上时是空的。</summary>
    /// <param name="map">这张图在出口表里的那一份。</param>
    /// <param name="exitsInScene">场景里出口那一组下面那几个出口节点的名字。</param>
    public static IReadOnlyList<string> Problems(MapDefinition map, IEnumerable<string> exitsInScene)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(exitsInScene);

        var inScene = exitsInScene.ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var exit in map.Exits.Where(e => !inScene.Contains(e.Id)))
        {
            problems.Add($"场景里少了出口「{exit.Id}」：图「{map.Id}」的出口表写着它通向图「{exit.ToMap}」的出口「{exit.ToExit}」，"
                + "出口那一组下面要有一个叫这个名字的出口节点");
        }

        foreach (var name in inScene.Order(StringComparer.Ordinal).Where(n => map.ExitOf(n) is null))
        {
            problems.Add($"场景里多了出口「{name}」：图「{map.Id}」的出口表里没有这一条 —— 节点名要与表里的一样，"
                + $"或者先往内容目录 {MapDefinition.ContentDirectory}/ 下那一份里添一条");
        }

        return problems;
    }
}
