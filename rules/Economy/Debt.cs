namespace Tinderhearth.Rules.Economy;

/// <summary>还的一笔怎么抵：抵了欠着的利息多少、抵了本金多少，都以铜计。</summary>
/// <param name="InterestCopper">抵欠着的利息多少。</param>
/// <param name="PrincipalCopper">抵本金多少。</param>
public sealed record DebtPayment(int InterestCopper, int PrincipalCopper)
{
    /// <summary>这一笔一共多少。</summary>
    public int TotalCopper => checked(InterestCopper + PrincipalCopper);
}

/// <summary>主角欠鲨鱼商会的债：还欠的本金，与欠着还没还的利息，都以铜计。</summary>
/// <remarks>
/// 计息用单利：利息只按本金算、单独记着，不并进本金，也不再生利息（设计仓 design/经济系统.md 的「债」一节）。
/// 还款先抵欠着的利息，再抵本金。什么时候记利息、第一季免不免在 <see cref="DebtInterest"/>，还一笔从钱包出钱在 <see cref="Repaying"/>。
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
    public int PrincipalCopper { get; private set; }

    /// <summary>欠着还没还的利息，以铜计。</summary>
    public int InterestCopper { get; private set; }

    /// <summary>一共还欠多少：本金加欠着的利息。</summary>
    public int TotalCopper => checked(PrincipalCopper + InterestCopper);

    /// <summary>还清了没有：本金与利息都是 0。</summary>
    public bool IsPaidOff => TotalCopper == 0;

    /// <summary>照这个季利率，这一刻的本金一季记多少利息：只按本金算，不足 1 铜的舍掉。</summary>
    /// <param name="quarterlyRate">季利率，不为负。</param>
    /// <remarks>
    /// 乘之前把利率换成十进制小数：利率在二进制里存不准，本该乘出整数的那一笔可能差一点点，舍掉零头时就少了 1 铜。
    /// 不足 1 铜舍掉，写在设计仓 design/经济系统.md 的「债」一节。
    /// </remarks>
    public int InterestAt(double quarterlyRate)
    {
        if (!double.IsFinite(quarterlyRate) || quarterlyRate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quarterlyRate), quarterlyRate, "季利率要是一个不为负的数");
        }

        return decimal.ToInt32(decimal.Floor(PrincipalCopper * (decimal)quarterlyRate));
    }

    /// <summary>还这么多怎么抵：先抵欠着的利息，剩下的抵本金。不动这份债。</summary>
    /// <param name="copper">还多少，以铜计，不得为负，也不得多过一共还欠的。</param>
    public DebtPayment SplitOf(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        if (copper > TotalCopper)
        {
            throw new ArgumentOutOfRangeException(nameof(copper), copper, $"一共只欠 {TotalCopper} 铜，还不了这么多");
        }

        var interest = Math.Min(copper, InterestCopper);
        return new DebtPayment(interest, copper - interest);
    }

    /// <summary>还一笔：先抵欠着的利息，再抵本金，交回怎么抵的。钱从哪出不归这里，调它的一方先把钱付了。</summary>
    /// <param name="copper">还多少，以铜计，不得为负，也不得多过一共还欠的；被拒时这份债一点不动。</param>
    public DebtPayment Repay(int copper)
    {
        var payment = SplitOf(copper);
        InterestCopper -= payment.InterestCopper;
        PrincipalCopper -= payment.PrincipalCopper;
        return payment;
    }

    /// <summary>记一笔利息：单独记着，不并进本金。只有每日结算的「债务计息」那一步调它。</summary>
    /// <param name="copper">记多少，以铜计，不得为负。</param>
    public void AddInterest(int copper)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(copper);
        InterestCopper = checked(InterestCopper + copper);
    }

    /// <summary>整份复制。</summary>
    public Debt Clone() => new(PrincipalCopper, InterestCopper);
}
