using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.Combat;

/// <summary>板上的一条现在接不下的一个原因。几种是一个封口的家族：别处加不进新的一种，看到哪一种就写哪一句。</summary>
public abstract record AcceptRefusal
{
    private AcceptRefusal()
    {
    }

    /// <summary>到了关门那一刻，锈月酒馆关门了。</summary>
    /// <param name="ClosesAt">几点关门。</param>
    public sealed record TavernClosed(ClockTime ClosesAt) : AcceptRefusal;

    /// <summary>今天已经出过征了：一天只出一趟。</summary>
    public sealed record DepartedToday : AcceptRefusal;

    /// <summary>冒险评级不够这一条的难度。</summary>
    /// <param name="Needed">要到哪一档：接得到这一档难度的那几档评级里最低的那一档。</param>
    public sealed record RatingTooLow(AdventureRank Needed) : AcceptRefusal;

    /// <summary>主角钱包里的钱不够付这一条的押金。</summary>
    /// <param name="ShortCopper">还差多少，以铜计。</param>
    public sealed record DepositShort(int ShortCopper) : AcceptRefusal;

    /// <summary>照这一条用掉的时间，回不到最晚回来那一刻以前。</summary>
    /// <param name="BackAt">现在接了就去，几点才回得来。</param>
    /// <param name="Latest">最晚几点回来。</param>
    public sealed record BackTooLate(ClockTime BackAt, ClockTime Latest) : AcceptRefusal;
}

/// <summary>接得下那一道检查：板上的一条现在接不接得下，交回一串原因，空的就是接得了。</summary>
/// <remarks>
/// 查哪几样、什么先后照设计仓 design/任务系统.md 的「接得下与出得去」那张表：酒馆关没关门、今天出过征没有、冒险评级够不够、
/// 主角的钱付不付得起押金、回不回得到最晚回来那一刻以前。精力在这一道不查：在板上还不知道带谁。
/// 无门槛那一条不看评级、不收押金，所以手里没钱也接得了（工作区根 desc/战斗规则.md 的「冒险评级与押金」）。
///
/// 几点关门、最晚几点回来都是 desc 写死的规则，不是要调的数，所以不进配置（工作区根 desc/特殊建筑.md 的「锈月酒馆」，
/// desc/战斗规则.md 的「准备页」）。
/// </remarks>
public static class CommissionAcceptance
{
    /// <summary>锈月酒馆几点关门：晚上 10 点。到了这一刻就接不了。</summary>
    public static ClockTime TavernCloses => ClockTime.At(22, 0);

    /// <summary>出征最晚几点回来：晚上 10 点。正好这一刻回来的接得了。</summary>
    public static ClockTime LatestReturn => ClockTime.At(22, 0);

    /// <summary>板上这一条现在接不接得下。</summary>
    /// <param name="posted">板上那一条。</param>
    /// <param name="world">现在的世界：几点、今天是哪天、今天出过征没有、冒险评级、主角的钱包。</param>
    /// <param name="content">委托模板与配置。</param>
    public static IReadOnlyList<AcceptRefusal> RefusalsFor(PostedCommission posted, WorldState world, CommissionContent content)
    {
        ArgumentNullException.ThrowIfNull(posted);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);

        var template = CommissionBoard.TemplateOf(posted, content);
        var config = content.Config;
        var refusals = new List<AcceptRefusal>();

        if (world.Time.Minutes >= TavernCloses.Minutes)
        {
            refusals.Add(new AcceptRefusal.TavernClosed(TavernCloses));
        }

        if (world.DepartedToday)
        {
            refusals.Add(new AcceptRefusal.DepartedToday());
        }

        if (!content.IsNoThreshold(template) && !config.Reaches(world.Rating.RankIn(config), template.DifficultyId))
        {
            refusals.Add(new AcceptRefusal.RatingTooLow(config.RankNeededFor(template.DifficultyId)));
        }

        var shortCopper = world.Wallet.ShortfallOf(content.DepositOf(template));
        if (shortCopper > 0)
        {
            refusals.Add(new AcceptRefusal.DepositShort(shortCopper));
        }

        var backAt = world.Time.PlusHours(content.CostOf(template).Hours);
        if (backAt.Minutes > LatestReturn.Minutes)
        {
            refusals.Add(new AcceptRefusal.BackTooLate(backAt, LatestReturn));
        }

        return refusals;
    }
}
