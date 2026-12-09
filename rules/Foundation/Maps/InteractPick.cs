namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>
/// 在一张能走动的图上按 F（手柄是下面键）用哪一样：门、委托板、床这一类，人站进了范围的那几样里离人最近的那一样；
/// 一样都不在就不用。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」：F 只用跟前的东西，鼠标左键只对指着的那一格地做事，两样不共用一个键。
/// 所以这里不看指针，也不落到地上：跟前一样都没有时按 F 什么都不发生。按键提示出在哪一样上问的也是这一个挑法，
/// 提示上写的就是按下去会用的那一样。进门那一半的来由在设计仓 decisions/ADR-0027-进出室内改成点一下门.md 开头的后续改向。
///
/// 几样都够得着时挑离人最近的，一样近按名字、再按门在前，同一个局面每次挑的都是同一样。挑错不报错，表现是进了隔壁那栋楼，
/// 或者站在板跟前却出了门，所以挑法写在这里、有测试盯着（设计仓 design/地图与导航系统.md 的「交互点」一节）。
/// </remarks>
public static class InteractPick
{
    /// <summary>一扇门或一样东西这一刻的情形。</summary>
    /// <param name="Id">它的名字。</param>
    /// <param name="IsDoor">是不是门。只在名字也一样时拿来排先后。</param>
    /// <param name="InReach">人在不在它的范围里：门是门口范围，别的东西是它跟前那一块。</param>
    /// <param name="Distance">它离人多远，世界像素。</param>
    public readonly record struct Candidate(string Id, bool IsDoor, bool InReach, float Distance);

    /// <summary>这一刻按 F 用哪一样；一样都不在范围里是 <c>null</c>：不出提示，按了也什么都不做。</summary>
    /// <param name="candidates">这张图上每一扇门与每一样能用的东西这一刻的情形。</param>
    public static Candidate? Pick(IEnumerable<Candidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return candidates
            .Where(c => c.InReach)
            .OrderBy(c => c.Distance)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .ThenBy(c => c.IsDoor ? 0 : 1)
            .Select(c => (Candidate?)c)
            .FirstOrDefault();
    }
}
