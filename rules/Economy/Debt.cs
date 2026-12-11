namespace Tinderhearth.Rules.Economy;

/// <summary>主角欠鲨鱼商会的债：还欠的本金，与欠着还没还的利息，都以铜计。</summary>
/// <remarks>
/// 计息用单利：利息只按本金算、单独记着，不并进本金，也不再生利息（设计仓 design/经济系统.md 的「债」一节）。
/// 换季那一晚记利息、还款先抵利息再抵本金，跟还债那一页一起做，归设计仓台账 GP-178。
/// 规则在工作区根 desc/特殊建筑.md 的「废旧训练场」：没有期限，逾期只多计息。
/// </remarks>
public sealed class Debt
{
    /// <summary>一份债。</summary>
    /// <param name="principalCopper">还欠的本金，以铜计，不得为负。</param>
    /// <param name="interestCopper">欠着还没还的利息，以铜计，不得为负。</param>
    public Debt(int principalCopper, int interestCopper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(principalCopper);
        ArgumentOutOfRangeException.ThrowIfNegative(interestCopper);
        PrincipalCopper = principalCopper;
        InterestCopper = interestCopper;
    }

    /// <summary>还欠的本金，以铜计。</summary>
    public int PrincipalCopper { get; }

    /// <summary>欠着还没还的利息，以铜计。</summary>
    public int InterestCopper { get; }

    /// <summary>一共还欠多少：本金加欠着的利息。</summary>
    public int TotalCopper => checked(PrincipalCopper + InterestCopper);

    /// <summary>还清了没有：本金与利息都是 0。</summary>
    public bool IsPaidOff => TotalCopper == 0;

    /// <summary>整份复制。</summary>
    public Debt Clone() => new(PrincipalCopper, InterestCopper);
}
