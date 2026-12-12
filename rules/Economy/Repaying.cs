namespace Tinderhearth.Rules.Economy;

/// <summary>债务页上「还多少」的一种选法：配置里那几档固定的数里的一档，或者能还多少还多少。</summary>
public abstract record RepayChoice
{
    private RepayChoice()
    {
    }

    /// <summary>还这么多；一共还欠的比它少时，只还还欠的那么多。</summary>
    public sealed record Step : RepayChoice
    {
        /// <summary>一档。</summary>
        /// <param name="copper">这一档多少，以铜计，至少 1 铜。</param>
        public Step(int copper)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(copper, 1);
            Copper = copper;
        }

        /// <summary>这一档多少，以铜计。</summary>
        public int Copper { get; }
    }

    /// <summary>能还多少还多少：钱包里有多少还多少；一共还欠的比它少时，只还还欠的那么多。</summary>
    public sealed record All : RepayChoice;
}

/// <summary>还不了的一个原因。几种是一个封口的家族，看到哪一种就写哪一句。</summary>
public abstract record RepayRefusal
{
    private RepayRefusal()
    {
    }

    /// <summary>已经还清了：没有要还的。</summary>
    public sealed record PaidOff : RepayRefusal;

    /// <summary>能还多少还多少，可钱包里一个铜都没有。</summary>
    public sealed record EmptyWallet : RepayRefusal;

    /// <summary>钱不够：只拒，一个铜都不扣。</summary>
    /// <param name="ShortCopper">还差多少，以铜计。</param>
    public sealed record ShortOfMoney(int ShortCopper) : RepayRefusal;
}

/// <summary>照一种选法这一下还多少、怎么抵、还不还得了。页上写的与按下去时判的是同一份（<see cref="Repaying.QuoteOf"/>）。</summary>
/// <param name="AmountCopper">这一下还多少，以铜计；还清了的、钱包空着的能还多少还多少是 0。</param>
/// <param name="Payment">这一下怎么抵：先抵欠着的利息，再抵本金。</param>
/// <param name="Refusal">还不了的原因；还得了是 <c>null</c>。</param>
public sealed record RepayQuote(int AmountCopper, DebtPayment Payment, RepayRefusal? Refusal)
{
    /// <summary>还得了。</summary>
    public bool CanRepay => Refusal is null;
}

/// <summary>还一笔的结果：还了、怎么抵的，或者被拒、为什么。被拒时什么都不变。</summary>
public abstract record RepayResult
{
    private RepayResult()
    {
    }

    /// <summary>还了：钱从主角的钱包扣掉了，先抵了欠着的利息，再抵了本金。</summary>
    /// <param name="Payment">怎么抵的。</param>
    public sealed record Repaid(DebtPayment Payment) : RepayResult;

    /// <summary>被拒了。</summary>
    /// <param name="Why">为什么。</param>
    public sealed record Refused(RepayRefusal Why) : RepayResult;
}

/// <summary>在游戏菜单里还一笔债：先核要还多少、钱够不够，都过了才扣钱、抵债，要么全做、要么一样不变。</summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「废旧训练场」：只能从主角的钱包里出，没有期限；先抵利息再抵本金在设计仓 design/经济系统.md 的「债」一节。
/// 还一笔先弹一道确认，那一道在界面那一侧（设计仓 design/界面系统.md 的「债务」一节）。
/// </remarks>
public static class Repaying
{
    /// <summary>照这一种选法，这一下还多少、怎么抵、还不还得了。</summary>
    /// <param name="wallet">主角的钱包。</param>
    /// <param name="debt">主角欠的债。</param>
    /// <param name="choice">还多少的那一种选法。</param>
    public static RepayQuote QuoteOf(Wallet wallet, Debt debt, RepayChoice choice)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(debt);
        ArgumentNullException.ThrowIfNull(choice);

        var nothing = new DebtPayment(0, 0);
        if (debt.IsPaidOff)
        {
            return new RepayQuote(0, nothing, new RepayRefusal.PaidOff());
        }

        var owed = debt.TotalCopper;
        switch (choice)
        {
            case RepayChoice.Step step:
                var amount = Math.Min(step.Copper, owed);
                var shortCopper = wallet.ShortfallOf(amount);
                return new RepayQuote(amount, debt.SplitOf(amount), shortCopper > 0 ? new RepayRefusal.ShortOfMoney(shortCopper) : null);
            case RepayChoice.All:
                var all = Math.Min(wallet.Copper, owed);
                return all == 0
                    ? new RepayQuote(0, nothing, new RepayRefusal.EmptyWallet())
                    : new RepayQuote(all, debt.SplitOf(all), Refusal: null);
            default:
                throw new ArgumentOutOfRangeException(nameof(choice), choice, "还多少多了一种选法，这里没有算它");
        }
    }

    /// <summary>还这一笔：还得了就从主角的钱包扣钱、先抵利息再抵本金；不然被拒，什么都不变。</summary>
    /// <param name="world">现在那一份世界：钱从主角的钱包出，抵的是他欠的那份债。</param>
    /// <param name="choice">还多少的那一种选法。</param>
    public static RepayResult Repay(WorldState world, RepayChoice choice)
    {
        ArgumentNullException.ThrowIfNull(world);

        var quote = QuoteOf(world.Wallet, world.Debt, choice);
        if (quote.Refusal is { } why)
        {
            return new RepayResult.Refused(why);
        }

        if (!world.Wallet.TrySpend(quote.AmountCopper))
        {
            throw new InvalidOperationException($"还 {quote.AmountCopper} 铜，核过钱够，钱包却付不出 —— 核与付之间钱包变了");
        }

        return new RepayResult.Repaid(world.Debt.Repay(quote.AmountCopper));
    }
}
