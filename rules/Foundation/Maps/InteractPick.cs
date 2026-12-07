namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>
/// 在一张能走动的图上按下交互键的那一下落到哪：用一样东西（门、委托板、床这一类），落到当前操作格那一格上，或者什么都不做。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」：有提示时按键就用提示上那一样，鼠标照指着的那一样；进门那一半的来由在设计仓
/// decisions/ADR-0027-进出室内改成点一下门.md 开头的后续改向。
///
/// 按键（键鼠的 F、手柄的交互键）不看指针：人站在哪几样的范围里，就用离人最近的那一样；一样都不在，落到当前操作格。
/// 按键提示出在哪一样上问的也是这一下（<see cref="Prompted"/>），所以提示上写的就是按下去会用的那一样。
///
/// 鼠标左键看指针：指着一样东西、人又在它的范围里就用它；人不在范围里什么都不做，也不落到它底下那一格 ——
/// 屏幕上看得到就点得动，等于一次免费传送。没指着任何一样，落到指着的那一格，站在床边也一样。
///
/// 几样都算时挑离人最近的，一样近按名字、再按门在前，同一个局面每次挑的都是同一样。挑错不报错，表现是进了隔壁那栋楼，
/// 或者站在板跟前却出了门，所以挑法写在这里、有测试盯着（设计仓 design/地图与导航系统.md 的「交互点」一节）。
/// </remarks>
public static class InteractPick
{
    /// <summary>按下的是哪一种。</summary>
    public enum Press
    {
        /// <summary>按键：键鼠的 F、手柄的交互键。不看指针。</summary>
        Key,

        /// <summary>鼠标左键：看指着哪里。</summary>
        Pointer,
    }

    /// <summary>这一下落到哪一种。</summary>
    public enum Target
    {
        /// <summary>用一样东西：门进出、委托板打开、床睡。</summary>
        Thing,

        /// <summary>落到当前操作格那一格上：锄、播、浇、收。城区里没有地，这一下什么都不发生。</summary>
        Ground,

        /// <summary>什么都不做：鼠标点了一样东西，人却不在它的范围里。</summary>
        Nothing,
    }

    /// <summary>一扇门或一样东西这一下的情形。</summary>
    /// <param name="Id">它的名字。</param>
    /// <param name="IsDoor">是不是门。只在名字也一样时拿来排先后。</param>
    /// <param name="InReach">人在不在它的范围里：门是门口范围，别的东西是它跟前那一块。</param>
    /// <param name="UnderPointer">鼠标左键那一下指没指着它（点哪里算点到它那一块）。按键那一下不看这一格。</param>
    /// <param name="Distance">它离人多远，世界像素。</param>
    public readonly record struct Candidate(string Id, bool IsDoor, bool InReach, bool UnderPointer, float Distance);

    /// <summary>挑的结果。</summary>
    /// <param name="Target">落到哪一种。</param>
    /// <param name="Thing">
    /// 用的是哪一样；<see cref="Target.Nothing"/> 时是点了却够不着的那一样（打日志用），<see cref="Target.Ground"/> 时没有。
    /// </param>
    public readonly record struct Choice(Target Target, Candidate? Thing);

    /// <summary>挑这一下落到哪。</summary>
    /// <param name="candidates">这张图上每一扇门与每一样能用的东西这一下的情形。</param>
    /// <param name="press">按下的是哪一种。</param>
    public static Choice Pick(IEnumerable<Candidate> candidates, Press press)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var all = candidates.ToList();
        switch (press)
        {
            case Press.Key:
                return Nearest(all.Where(c => c.InReach)) is { } near
                    ? new Choice(Target.Thing, near)
                    : new Choice(Target.Ground, null);

            case Press.Pointer:
                var pointed = all.Where(c => c.UnderPointer).ToList();
                if (pointed.Count == 0)
                {
                    return new Choice(Target.Ground, null);
                }

                return Nearest(pointed.Where(c => c.InReach)) is { } usable
                    ? new Choice(Target.Thing, usable)
                    : new Choice(Target.Nothing, Nearest(pointed));

            default:
                throw new ArgumentOutOfRangeException(nameof(press), press, "按下的这一种这里没有挑法");
        }
    }

    /// <summary>按键提示出在哪一样上：就是这一刻按键会用的那一样；一样都不在范围里是 <c>null</c>，不出提示。</summary>
    public static Candidate? Prompted(IEnumerable<Candidate> candidates) => Pick(candidates, Press.Key).Thing;

    /// <summary>离人最近的那一样，一样近按名字、再按门在前；一样都没有是 <c>null</c>。</summary>
    private static Candidate? Nearest(IEnumerable<Candidate> candidates) => candidates
        .OrderBy(c => c.Distance)
        .ThenBy(c => c.Id, StringComparer.Ordinal)
        .ThenBy(c => c.IsDoor ? 0 : 1)
        .Select(c => (Candidate?)c)
        .FirstOrDefault();
}
