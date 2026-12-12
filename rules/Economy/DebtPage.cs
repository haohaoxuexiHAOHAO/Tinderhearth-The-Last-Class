using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 游戏菜单经营那一组里债务那一页写什么：债那几行（还欠本金、欠着的利息、每季利率、这一季末会记多少），
/// 「还多少」那几种选法各写什么、还之前问什么，还了或被拒时屏上那一行写什么。
/// </summary>
/// <remarks>
/// 这一页答「我还欠多少，这一季末会多记多少利息」（设计仓 design/界面系统.md 的「债务」一节）。还多少是配置里那几档，
/// 加「能还多少还多少」，每一种都写清这一下怎么抵：先抵欠着的利息，再抵本金。钱不够只拒，写还差多少。
/// 钱照 <see cref="MoneyText"/> 写成金币、银币、铜币。字全在文本表里，这里只挑哪一句、填哪几个值。
/// </remarks>
public static class DebtPage
{
    /// <summary>页顶那一行最左边：欠的是谁的钱。</summary>
    public const string LenderKey = "ui.debt.lender";

    /// <summary>还欠的本金，填写好的钱。</summary>
    public const string PrincipalKey = "ui.debt.principal";

    /// <summary>欠着还没还的利息，填写好的钱。</summary>
    public const string InterestKey = "ui.debt.interest";

    /// <summary>每季利率，填百分数里的那个数。</summary>
    public const string RateKey = "ui.debt.rate";

    /// <summary>这一季末会记多少，填写好的钱。</summary>
    public const string SeasonEndKey = "ui.debt.season_end";

    /// <summary>这一季免息：季末不记。</summary>
    public const string SeasonEndFreeKey = "ui.debt.season_end_free";

    /// <summary>已经还清：不再记利息。</summary>
    public const string SeasonEndPaidOffKey = "ui.debt.season_end_paid_off";

    /// <summary>一档固定的数那个按钮，填写好的钱。</summary>
    public const string StepKey = "ui.debt.step";

    /// <summary>能还多少还多少那个按钮。</summary>
    public const string AllKey = "ui.debt.all";

    /// <summary>还得了时按钮右边那一行，依次填这一下还多少、抵利息多少、抵本金多少（写好的钱）。</summary>
    public const string SplitKey = "ui.debt.split";

    /// <summary>已经还清了，没有要还的：按钮右边写它，按下去被拒时屏上也写它。</summary>
    public const string PaidOffKey = "ui.debt.refusal.paid_off";

    /// <summary>能还多少还多少，钱包里一个铜都没有。</summary>
    public const string EmptyWalletKey = "ui.debt.refusal.empty_wallet";

    /// <summary>钱不够，填还差多少（写好的钱）。</summary>
    public const string ShortKey = "ui.debt.refusal.short";

    /// <summary>还之前那一问，依次填这一下还多少、抵利息多少、抵本金多少（写好的钱）。</summary>
    public const string AskKey = "ui.debt.ask";

    /// <summary>那一问上确认还的按钮。</summary>
    public const string AskYesKey = "ui.debt.ask_yes";

    /// <summary>那一问上取消的按钮：一个铜都不还。</summary>
    public const string AskNoKey = "ui.debt.ask_no";

    /// <summary>还了、还没还清时屏上那一行（即时提示），依次填还了多少、一共还欠多少。</summary>
    public const string DoneKey = "ui.debt.done";

    /// <summary>还了、这一下还清了时屏上那一行，填还了多少。</summary>
    public const string DonePaidOffKey = "ui.debt.done_paid_off";

    /// <summary>这一页要在文本表里有的那几条。写钱的那几段在 <see cref="MoneyText.TextKeys"/>。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        LenderKey, PrincipalKey, InterestKey, RateKey, SeasonEndKey, SeasonEndFreeKey, SeasonEndPaidOffKey, StepKey, AllKey,
        SplitKey, PaidOffKey, EmptyWalletKey, ShortKey, AskKey, AskYesKey, AskNoKey, DoneKey, DonePaidOffKey,
    ];

    /// <summary>「还多少」那几种选法，照页上从上到下的先后：配置里那几档由小到大，最后是能还多少还多少。</summary>
    public static IReadOnlyList<RepayChoice> Choices(EconomyConfig economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        return [.. economy.RepayStepsCopper.Select(copper => new RepayChoice.Step(copper)), new RepayChoice.All()];
    }

    /// <summary>债那几行：还欠本金、欠着的利息、每季利率，最后是这一季末会记多少（免息与已还清各写一句）。</summary>
    /// <param name="debt">主角欠的债。</param>
    /// <param name="today">今天：这一季末记不记、记多少照今天所在的那一季算（<see cref="DebtInterest"/>）。</param>
    /// <param name="economy">季利率与第一季免不免息。</param>
    /// <param name="text">文本表。</param>
    public static IReadOnlyList<string> FactLines(Debt debt, GameDate today, EconomyConfig economy, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(debt);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(text);

        var seasonEnd = debt.IsPaidOff ? text[SeasonEndPaidOffKey]
            : DebtInterest.IsFreeSeason(today, economy) ? text[SeasonEndFreeKey]
            : Format(text, SeasonEndKey, MoneyText.Of(DebtInterest.AtSeasonEnd(debt, today, economy), text));
        return
        [
            Format(text, PrincipalKey, MoneyText.Of(debt.PrincipalCopper, text)),
            Format(text, InterestKey, MoneyText.Of(debt.InterestCopper, text)),
            Format(text, RateKey, RateText(economy.DebtQuarterlyRate)),
            seasonEnd,
        ];
    }

    /// <summary>季利率写成百分数里的那个数：0.015 写成 1.5，后面不留多余的 0。</summary>
    public static string RateText(double quarterlyRate)
    {
        if (!double.IsFinite(quarterlyRate) || quarterlyRate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quarterlyRate), quarterlyRate, "季利率要是一个不为负的数");
        }

        return ((decimal)quarterlyRate * 100m).ToString("0.####", CultureInfo.InvariantCulture);
    }

    /// <summary>一种选法那个按钮上写什么：一档写还多少，最后那一个写能还多少还多少。</summary>
    public static string ChoiceLabel(RepayChoice choice, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(text);
        return choice switch
        {
            RepayChoice.Step step => Format(text, StepKey, MoneyText.Of(step.Copper, text)),
            RepayChoice.All => text[AllKey],
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, "还多少多了一种选法，这里没有给它一句"),
        };
    }

    /// <summary>按钮右边那一行：还得了写这一下还多少、怎么抵；还不了写为什么，钱不够写还差多少。</summary>
    public static string ChoiceLine(RepayQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(text);
        return quote.Refusal is { } why
            ? RefusalLine(why, text)
            : Format(
                text,
                SplitKey,
                MoneyText.Of(quote.AmountCopper, text),
                MoneyText.Of(quote.Payment.InterestCopper, text),
                MoneyText.Of(quote.Payment.PrincipalCopper, text));
    }

    /// <summary>还之前那一问：还多少、先抵利息多少、再抵本金多少。还不了的那一种不该问。</summary>
    public static string Ask(RepayQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(text);
        if (!quote.CanRepay)
        {
            throw new ArgumentException("还不了的那一种不该问", nameof(quote));
        }

        return Format(
            text,
            AskKey,
            MoneyText.Of(quote.AmountCopper, text),
            MoneyText.Of(quote.Payment.InterestCopper, text),
            MoneyText.Of(quote.Payment.PrincipalCopper, text));
    }

    /// <summary>还了、或者被拒时屏上那一行（即时提示）：还了写还了多少与还欠多少，这一下还清了就写还清了。</summary>
    /// <param name="result">还的结果。</param>
    /// <param name="after">还过之后的那份债。</param>
    /// <param name="text">文本表。</param>
    public static string ResultLine(RepayResult result, Debt after, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(text);
        return result switch
        {
            RepayResult.Repaid repaid when after.IsPaidOff =>
                Format(text, DonePaidOffKey, MoneyText.Of(repaid.Payment.TotalCopper, text)),
            RepayResult.Repaid repaid =>
                Format(text, DoneKey, MoneyText.Of(repaid.Payment.TotalCopper, text), MoneyText.Of(after.TotalCopper, text)),
            RepayResult.Refused refused => RefusalLine(refused.Why, text),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "还债多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>还不了的一个原因写成哪一句。</summary>
    private static string RefusalLine(RepayRefusal refusal, TextCatalog text) => refusal switch
    {
        RepayRefusal.PaidOff => text[PaidOffKey],
        RepayRefusal.EmptyWallet => text[EmptyWalletKey],
        RepayRefusal.ShortOfMoney shortOf => Format(text, ShortKey, MoneyText.Of(shortOf.ShortCopper, text)),
        _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "还不了多了一种原因，这里没有给它一句"),
    };

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
