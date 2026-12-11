using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 星空补给队跟前打开的收购那一页写什么：右边那一列写选中那一堆几件、每件多少、需求供给与点差、一共多少，卖不了时写为什么；
/// 卖之前问什么，卖掉了或被拒时屏上那一行写什么。
/// </summary>
/// <remarks>
/// 这一页是订货与收购那一页收购的那一半，答的是同一个问题：这一笔买卖值不值（设计仓 design/界面系统.md 的「订货与收购」一节）。
/// 需求、供给与点差那三行与订货那一半是同三行（<see cref="OrderPage.DemandKey"/> 那三条）：两半读的是同一份价，那三层还没有，写暂无。
/// 补给队收东西不看自己有多少钱，所以没有「钱够不够」那一行。字全在文本表里，这里只挑哪一句、填哪几个值。
/// </remarks>
public static class SellPage
{
    /// <summary>页顶最左边：跟谁交易。</summary>
    public const string TitleKey = "ui.sell.title";

    /// <summary>出售那个按钮。</summary>
    public const string SellKey = "ui.sell.sell";

    /// <summary>选中那一堆几件，填件数。</summary>
    public const string CountKey = "ui.sell.count";

    /// <summary>每件多少，填写好的钱。</summary>
    public const string UnitPriceKey = "ui.sell.unit_price";

    /// <summary>这一样还没有价：价钱那一行写它，按下去被拒时屏上也写它。</summary>
    public const string NoPriceKey = "ui.sell.no_price";

    /// <summary>这一样定义上不能卖：价钱那一行写它，按下去被拒时屏上也写它。</summary>
    public const string NotSellableKey = "ui.sell.not_sellable";

    /// <summary>一共多少，填写好的钱。</summary>
    public const string TotalKey = "ui.sell.total";

    /// <summary>卖之前那一问，依次填名字、件数与一共多少（写好的钱）。</summary>
    public const string AskKey = "ui.sell.ask";

    /// <summary>那一问上确认卖的按钮。</summary>
    public const string AskYesKey = "ui.sell.ask_yes";

    /// <summary>那一问上取消的按钮：什么都不卖。</summary>
    public const string AskNoKey = "ui.sell.ask_no";

    /// <summary>卖掉了时屏上那一行（即时提示），依次填名字、件数与一共多少（写好的钱）。</summary>
    public const string DoneKey = "ui.sell.done";

    /// <summary>还没选中哪一堆时右边那一列写的那一句：怎么看价钱。</summary>
    public const string PickKey = "ui.sell.pick";

    /// <summary>背包里什么都没有时右边那一列写的那一句。</summary>
    public const string EmptyKey = "ui.sell.empty";

    /// <summary>这一页要在文本表里有的那几条。需求、供给与点差那三条在 <see cref="OrderPage.TextKeys"/> 里。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        TitleKey, SellKey, CountKey, UnitPriceKey, NoPriceKey, NotSellableKey, TotalKey, AskKey, AskYesKey, AskNoKey,
        DoneKey, PickKey, EmptyKey,
    ];

    /// <summary>选中那一堆几件那一行。</summary>
    public static string CountLine(int count, TextCatalog text) => Format(text, CountKey, count);

    /// <summary>价钱那几行：每件多少（卖不了就写为什么），下面是需求、供给与点差，各写暂无。</summary>
    public static IReadOnlyList<string> PriceLines(SaleQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(text);

        return
        [
            quote.UnitCopper is { } unit
                ? Format(text, UnitPriceKey, MoneyText.Of(unit, text))
                : RefusalLine(quote.Refusal ?? throw new ArgumentException("没有价也没有原因", nameof(quote)), text),
            text[OrderPage.DemandKey],
            text[OrderPage.SupplyKey],
            text[OrderPage.SpreadKey],
        ];
    }

    /// <summary>价钱那几行下面那一行：一共多少；卖不了时是 <c>null</c>，不写，价钱那一行已经说了为什么。</summary>
    public static string? TotalLine(SaleQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        return quote.TotalCopper is { } total ? Format(text, TotalKey, MoneyText.Of(total, text)) : null;
    }

    /// <summary>为什么卖不了那一句：价钱那一行与按下去被拒时屏上那一行都写它。</summary>
    public static string RefusalLine(SaleRefusal why, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return why switch
        {
            SaleRefusal.NotSellable => text[NotSellableKey],
            SaleRefusal.NoPrice => text[NoPriceKey],
            _ => throw new ArgumentOutOfRangeException(nameof(why), why, "卖不了多了一种原因，这里没有给它一句"),
        };
    }

    /// <summary>卖之前那一问：卖的是哪一样、几件、一共多少。卖不了的那一堆不该问。</summary>
    public static string Ask(string itemId, string? qualityId, int count, SaleQuote quote, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        var total = quote.TotalCopper ?? throw new ArgumentException("卖不了的那一堆不该问", nameof(quote));
        return Format(text, AskKey, ItemNames.Of(itemId, qualityId, items, text), count, MoneyText.Of(total, text));
    }

    /// <summary>卖掉了、或者被拒时屏上那一行（即时提示）。</summary>
    public static string ResultLine(SaleResult result, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result switch
        {
            SaleResult.Sold sold => Format(
                text, DoneKey, ItemNames.Of(sold.ItemId, sold.QualityId, items, text), sold.Count, MoneyText.Of(sold.TotalCopper, text)),
            SaleResult.Refused refused => RefusalLine(refused.Why, text),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "收购多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>还没选中哪一堆时右边那一列写什么：背包空着就说没有东西可卖，不然说怎么看价钱。</summary>
    public static string HintLine(bool bagEmpty, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text[bagEmpty ? EmptyKey : PickKey];
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        ArgumentNullException.ThrowIfNull(text);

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
