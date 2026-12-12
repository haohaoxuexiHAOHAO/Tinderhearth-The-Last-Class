namespace Tinderhearth.Rules.Economy;

/// <summary>债的利息什么时候记、记多少：换季那一晚记一次，按那一刻还欠的本金算刚过去那一季；第一季不记。</summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「废旧训练场」：按季计息，第一季免息；单利与先后在设计仓 design/经济系统.md 的「债」一节。
/// 记那一下接在每日结算的「债务计息」那一步（<see cref="StandardSettlement"/>）；债务那一页写「这一季末会记多少」读的也是这里，
/// 所以页上写的与那一晚记的是同一个数。第一季是开局那一天所在的那一季（<see cref="Calendar.StartDate"/>）。
/// </remarks>
public static class DebtInterest
{
    /// <summary>某一季的季末那一晚记多少：第一季免息时那一季记 0，不然照那一刻还欠的本金乘季利率，不足 1 铜的舍掉。</summary>
    /// <param name="debt">那一刻的债。</param>
    /// <param name="dayInSeason">那一季里随便哪一天：页上交今天，结算交结算的那一天（日期推进之前那一天）。</param>
    /// <param name="economy">季利率与第一季免不免息。</param>
    public static int AtSeasonEnd(Debt debt, GameDate dayInSeason, EconomyConfig economy)
    {
        ArgumentNullException.ThrowIfNull(debt);
        ArgumentNullException.ThrowIfNull(economy);
        return IsFreeSeason(dayInSeason, economy) ? 0 : debt.InterestAt(economy.DebtQuarterlyRate);
    }

    /// <summary>这一天所在的那一季免不免息：配置里写了第一季免息，而这一天在开局那一季里。</summary>
    public static bool IsFreeSeason(GameDate dayInSeason, EconomyConfig economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        var start = Calendar.StartDate;
        return economy.DebtFirstSeasonFree && dayInSeason.Year == start.Year && dayInSeason.Season == start.Season;
    }
}
