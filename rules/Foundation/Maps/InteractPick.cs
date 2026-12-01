namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>在一张能走动的图上按下的那一下落到谁身上：一扇门，或者图上别的一样能用的东西（委托板这一类）；一样都不算就是 <c>null</c>，什么都不发生。</summary>
/// <remarks>
/// 门的规矩在设计仓 decisions/ADR-0027-进出室内改成点一下门.md：人要站在门口范围里才点得动；键鼠用鼠标右键、要指着那扇门，手柄没有指针，复用交互键。
/// 别的东西照床那样用：人站进它跟前那一块按交互键，不看指针。所以键鼠的交互键（左键与 F）只认别的东西、不进门，右键只认门；手柄只有交互键这一个，
/// 门与别的东西一起比。
///
/// 几样都算时挑离人最近的，一样近按名字、再按门在前，同一个局面每次挑的都是同一样。挑错不报错，表现是进了隔壁那栋楼，或者站在板跟前却出了门，
/// 所以挑法写在这里、有测试盯着（设计仓 design/地图与导航系统.md 的「交互点：站在跟前按交互键」一节）。
/// </remarks>
public static class InteractPick
{
    /// <summary>按下的是哪一种。</summary>
    public enum Press
    {
        /// <summary>鼠标右键：进门那一下，要指着门。</summary>
        EnterClick,

        /// <summary>键鼠的交互键（鼠标左键与 F）：用跟前那一样东西，不进门。</summary>
        InteractKey,

        /// <summary>手柄的交互键：门与别的东西一起比。</summary>
        GamepadInteract,
    }

    /// <summary>一扇门或一样东西这一下的情形。</summary>
    /// <param name="Id">它的名字。</param>
    /// <param name="IsDoor">是不是门。</param>
    /// <param name="InReach">人在不在它的范围里：门是门口范围，别的东西是它跟前那一块。</param>
    /// <param name="UnderPointer">鼠标指没指着它。只有右键进门那一下看这一格。</param>
    /// <param name="Distance">它离人多远，世界像素。</param>
    public readonly record struct Candidate(string Id, bool IsDoor, bool InReach, bool UnderPointer, float Distance);

    /// <summary>挑一样。</summary>
    /// <param name="candidates">这张图上每一扇门与每一样能用的东西这一下的情形。</param>
    /// <param name="press">按下的是哪一种。</param>
    public static Candidate? Pick(IEnumerable<Candidate> candidates, Press press)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return candidates
            .Where(c => c.InReach && Counts(c, press))
            .OrderBy(c => c.Distance)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .ThenBy(c => c.IsDoor ? 0 : 1)
            .Select(c => (Candidate?)c)
            .FirstOrDefault();
    }

    /// <summary>这一下认不认它：右键只认指着的门，键鼠的交互键只认不是门的，手柄的交互键都认。</summary>
    private static bool Counts(Candidate candidate, Press press) => press switch
    {
        Press.EnterClick => candidate.IsDoor && candidate.UnderPointer,
        Press.InteractKey => !candidate.IsDoor,
        Press.GamepadInteract => true,
        _ => throw new ArgumentOutOfRangeException(nameof(press), press, "按下的这一种这里没有挑法"),
    };
}
