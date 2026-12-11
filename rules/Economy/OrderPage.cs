using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 游戏菜单里订货与收购那一页订货那一半写什么：右边那一列写选中那一样每件多少、需求供给与点差、一共多少、钱够不够；
/// 订之前问什么，订好了或被拒时屏上那一行写什么。
/// </summary>
/// <remarks>
/// 这一页答「这一笔买卖值不值，我的钱够不够」（设计仓 design/界面系统.md 的「订货与收购」一节）。需求、供给两层与点差还没有，
/// 那三行写暂无，归设计仓台账 GP-43；不藏那三行，玩家看得出价钱以后会分层。钱不够只拒不赊，写还差多少。
/// 字全在文本表里，这里只挑哪一句、填哪几个值。
/// </remarks>
public static class OrderPage
{
    /// <summary>页顶那一行最左边：哪一家店。</summary>
    public const string ShopKey = "ui.order.shop";

    /// <summary>订购那个按钮。</summary>
    public const string OrderKey = "ui.order.order";

    /// <summary>少订一件的那个按钮。</summary>
    public const string FewerKey = "ui.order.fewer";

    /// <summary>多订一件的那个按钮。</summary>
    public const string MoreKey = "ui.order.more";

    /// <summary>订几件，填件数。</summary>
    public const string CountKey = "ui.order.count";

    /// <summary>每件多少，填写好的钱。</summary>
    public const string UnitPriceKey = "ui.order.unit_price";

    /// <summary>这一样还没有价：价钱那一行写它，按下去被拒时屏上也写它。</summary>
    public const string NoPriceKey = "ui.order.no_price";

    /// <summary>需求那一层，还没有。</summary>
    public const string DemandKey = "ui.order.demand";

    /// <summary>供给那一层，还没有。</summary>
    public const string SupplyKey = "ui.order.supply";

    /// <summary>点差那一行，还没有。</summary>
    public const string SpreadKey = "ui.order.spread";

    /// <summary>一共多少，填写好的钱。</summary>
    public const string TotalKey = "ui.order.total";

    /// <summary>钱够。</summary>
    public const string EnoughKey = "ui.order.enough";

    /// <summary>钱不够，填还差多少（写好的钱）：那一列写它，按下去被拒时屏上也写它。</summary>
    public const string ShortKey = "ui.order.short";

    /// <summary>订之前那一问，依次填名字、件数与一共多少（写好的钱）。</summary>
    public const string AskKey = "ui.order.ask";

    /// <summary>那一问上确认订的按钮。</summary>
    public const string AskYesKey = "ui.order.ask_yes";

    /// <summary>那一问上取消的按钮：什么都不订。</summary>
    public const string AskNoKey = "ui.order.ask_no";

    /// <summary>订好了时屏上那一行（即时提示），依次填名字与件数。</summary>
    public const string DoneKey = "ui.order.done";

    /// <summary>货架上什么都没有时那一页写的那一句：是这一批就这些，不是界面没加载出来。</summary>
    public const string EmptyKey = "ui.order.empty";

    /// <summary>带品质的东西在那一问与那一行里怎么写名字，依次填名字与品质名。</summary>
    public const string WithQualityKey = "ui.order.with_quality";

    /// <summary>这一页要在文本表里有的那几条。</summary>
    public static IReadOnlyList<string> TextKeys =>
    [
        ShopKey, OrderKey, FewerKey, MoreKey, CountKey, UnitPriceKey, NoPriceKey, DemandKey, SupplyKey, SpreadKey,
        TotalKey, EnoughKey, ShortKey, AskKey, AskYesKey, AskNoKey, DoneKey, EmptyKey, WithQualityKey,
    ];

    /// <summary>一次最多订几件：那一样的一满堆。件数从 1 起，要多的分几次订。</summary>
    public static int MaxCountOf(ShelfItem item, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(items);
        return items.Items[item.ItemId].StackLimit;
    }

    /// <summary>右边那一列价钱那几行：每件多少（还没有价就写这一样还没有价），下面是需求、供给与点差，各写暂无。</summary>
    public static IReadOnlyList<string> PriceLines(OrderQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(text);

        return
        [
            quote.UnitCopper is { } unit ? Format(text, UnitPriceKey, MoneyText.Of(unit, text)) : text[NoPriceKey],
            text[DemandKey],
            text[SupplyKey],
            text[SpreadKey],
        ];
    }

    /// <summary>价钱那几行下面：一共多少，与钱够不够、不够还差多少。还没有价时这两行都不写，价钱那一行已经说了。</summary>
    public static IReadOnlyList<string> PayLines(OrderQuote quote, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(text);

        if (quote.TotalCopper is not { } total)
        {
            return [];
        }

        return
        [
            Format(text, TotalKey, MoneyText.Of(total, text)),
            quote.ShortCopper > 0 ? Format(text, ShortKey, MoneyText.Of(quote.ShortCopper, text)) : text[EnoughKey],
        ];
    }

    /// <summary>订几件那一格。</summary>
    public static string CountLine(int count, TextCatalog text) => Format(text, CountKey, count);

    /// <summary>订之前那一问：订的是哪一样、几件、一共多少，货送到哪。还没有价的那一样订不了，不该问。</summary>
    public static string Ask(ShelfItem item, int count, OrderQuote quote, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(quote);
        var total = quote.TotalCopper ?? throw new ArgumentException("还没有价的那一样订不了，不该问", nameof(quote));
        return Format(text, AskKey, NameOf(item, items, text), count, MoneyText.Of(total, text));
    }

    /// <summary>订好了、或者被拒时屏上那一行（即时提示）。</summary>
    public static string ResultLine(OrderResult result, ShelfItem item, int count, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result switch
        {
            OrderResult.Ordered => Format(text, DoneKey, NameOf(item, items, text), count),
            OrderResult.NoPrice => text[NoPriceKey],
            OrderResult.ShortOfMoney shortOf => Format(text, ShortKey, MoneyText.Of(shortOf.ShortCopper, text)),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "订货多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>那一样叫什么：带品质的东西名字后面写品质。</summary>
    private static string NameOf(ShelfItem item, ItemCatalog items, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);

        var name = text[items.Items[item.ItemId].NameKey];
        if (item.QualityId is not { } qualityId)
        {
            return name;
        }

        var quality = items.Qualities.FirstOrDefault(q => q.Id == qualityId)
            ?? throw new ArgumentException($"品质「{qualityId}」不在册", nameof(item));
        return Format(text, WithQualityKey, name, text[quality.NameKey]);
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
