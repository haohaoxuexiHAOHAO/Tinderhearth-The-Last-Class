using Tinderhearth.Rules.Combat;

namespace Tinderhearth.Rules.Economy;

/// <summary>每日结算推进的那一份世界：今天是哪一天、那片地、主角的背包、委托板与冒险评级，加上世界种子。</summary>
/// <remarks>
/// 结算在它的一份副本上跑、写档成功才换上去（设计仓 design/每日结算系统.md 的「整串加自动存档是一次事务」一节），
/// 所以它必须整份复制得出来：<see cref="Clone"/> 出来的副本与原件不共用任何会变的东西。往这里加一样东西时，
/// <see cref="Clone"/> 要跟着复制它，复制那几条测试会提醒。
/// </remarks>
public sealed class WorldState
{
    public WorldState(GameDate date, PlotGrid plots, Bag bag, CommissionBoard commissions, AdventureRating rating, int seed)
    {
        ArgumentNullException.ThrowIfNull(plots);
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(commissions);

        Date = date;
        Plots = plots;
        Bag = bag;
        Commissions = commissions;
        Rating = rating;
        Seed = seed;
    }

    /// <summary>今天是哪一天。</summary>
    public GameDate Date { get; private set; }

    /// <summary>那片地。</summary>
    public PlotGrid Plots { get; }

    /// <summary>主角的背包。</summary>
    public Bag Bag { get; }

    /// <summary>锈月酒馆那块委托板。</summary>
    public CommissionBoard Commissions { get; }

    /// <summary>冒险评级，整支队伍一个。</summary>
    public AdventureRating Rating { get; }

    /// <summary>世界种子：开新档时定下，之后不变。按种子掷的东西（委托板每天补满）都从它与日期掷。</summary>
    public int Seed { get; }

    /// <summary>
    /// 开新档：日期是开局那一天，地是场景里那片地的起始状态，背包是空的，冒险评级在最低那一档，委托板照开局那一天补满。
    /// </summary>
    /// <remarks>
    /// 开局时背包里什么都没有：起始资金只够买第一批种子（工作区根 desc/经营规则.md 的「开局」一节）。
    /// 交进来的背包装着东西就抛。委托板走的是每日结算里那同一个补满，不另写一条开局的路。
    /// </remarks>
    /// <param name="plots">场景里那片地的起始状态。</param>
    /// <param name="bag">开新档时的背包，空的。</param>
    /// <param name="commissions">委托模板与配置。</param>
    /// <param name="seed">这一局的世界种子。</param>
    public static WorldState NewGame(PlotGrid plots, Bag bag, CommissionContent commissions, int seed)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(commissions);
        if (!bag.IsEmpty)
        {
            throw new ArgumentException("开新档时背包是空的，交进来的那一份装着东西", nameof(bag));
        }

        var board = new CommissionBoard();
        board.Refill(commissions, seed, Calendar.StartDate);
        return new(Calendar.StartDate, plots, bag, commissions: board, rating: AdventureRating.Start, seed: seed);
    }

    /// <summary>日期往前推一天。只有每日结算的「日期推进」那一步调它。</summary>
    public void AdvanceDate() => Date = Date.Next();

    /// <summary>整份复制。</summary>
    public WorldState Clone() =>
        new(Date, Plots.Clone(), Bag.Clone(), commissions: Commissions.Clone(), rating: Rating, seed: Seed);
}
