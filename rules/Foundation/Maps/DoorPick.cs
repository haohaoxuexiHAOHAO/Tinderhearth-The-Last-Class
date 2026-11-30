namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>按下进门那一下，进的是哪一扇门；一扇都不算就是 <c>null</c>，什么都不发生。</summary>
/// <remarks>
/// 规则在设计仓 decisions/ADR-0027-进出室内改成点一下门.md：人要站在那扇门的门口范围里才点得动，门口范围外点不进去。
/// 键鼠用鼠标右键，要指着那扇门；手柄没有指针，复用交互键，人站在哪扇门的门口范围里就是哪扇。几扇都算时挑离人最近的，
/// 一样近按名字排，同一个局面每次挑的都是同一扇。挑错不报错，表现是进了隔壁那栋楼，所以挑法写在这里、有测试盯着。
/// </remarks>
public static class DoorPick
{
    /// <summary>一扇门这一下的情形。</summary>
    /// <param name="Id">门的名字。</param>
    /// <param name="InReach">人在不在它的门口范围里。</param>
    /// <param name="UnderPointer">鼠标指没指着它。手柄那一下不看这一格。</param>
    /// <param name="Distance">它离人多远，世界像素。</param>
    public readonly record struct Candidate(string Id, bool InReach, bool UnderPointer, float Distance);

    /// <summary>挑一扇。</summary>
    /// <param name="doors">这张图上的每一扇门这一下的情形。</param>
    /// <param name="withPointer">这一下是不是指着点的（键鼠的右键）；手柄的交互键不是。</param>
    public static string? Pick(IEnumerable<Candidate> doors, bool withPointer)
    {
        ArgumentNullException.ThrowIfNull(doors);
        return doors
            .Where(d => d.InReach && (!withPointer || d.UnderPointer))
            .OrderBy(d => d.Distance)
            .ThenBy(d => d.Id, StringComparer.Ordinal)
            .Select(d => d.Id)
            .FirstOrDefault();
    }
}
