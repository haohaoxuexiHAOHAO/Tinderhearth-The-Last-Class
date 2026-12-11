using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一堆东西为什么卖不了。</summary>
public enum SaleRefusal
{
    /// <summary>那一样的定义上写着不能卖（典籍这一类，<see cref="ItemDefinition.Sellable"/>）。</summary>
    NotSellable,

    /// <summary>那一样还没有价（<see cref="Prices.BaseOf"/>）。</summary>
    NoPrice,
}

/// <summary>卖一堆能卖多少：每件多少、一共多少；卖不了时为什么。页上写的与按下去时判的是同一份（<see cref="Selling.QuoteOf"/>）。</summary>
/// <param name="UnitCopper">每件多少，以铜计；卖不了是 <c>null</c>。</param>
/// <param name="TotalCopper">一共多少，以铜计；卖不了是 <c>null</c>。</param>
/// <param name="Refusal">为什么卖不了；卖得了是 <c>null</c>。</param>
public sealed record SaleQuote(int? UnitCopper, int? TotalCopper, SaleRefusal? Refusal)
{
    /// <summary>卖得了：定义上能卖，也有价。</summary>
    public bool CanSell => Refusal is null;
}

/// <summary>卖一堆的结果：卖掉了，或者被拒、为什么。被拒时什么都不变。</summary>
public abstract record SaleResult
{
    private SaleResult()
    {
    }

    /// <summary>卖掉了：那一整堆从背包里拿走了，钱进了主角的钱包。</summary>
    /// <param name="ItemId">卖的是哪一样。</param>
    /// <param name="QualityId">哪一档品质；不带品质的是 <c>null</c>。</param>
    /// <param name="Count">卖了几件：那一整堆。</param>
    /// <param name="TotalCopper">一共进了多少，以铜计。</param>
    public sealed record Sold(string ItemId, string? QualityId, int Count, int TotalCopper) : SaleResult;

    /// <summary>卖不了：背包与钱包都没动。</summary>
    /// <param name="Why">为什么。</param>
    public sealed record Refused(SaleRefusal Why) : SaleResult;
}

/// <summary>把主角背包里的东西卖给星空补给队：一次一整堆，先核卖不卖得了，都过了才拿走那一堆、进钱，要么全做、要么一样不变。</summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」：NPC 打开交易界面，不讨价还价；收购不受补给队自己钱包余额的限制，
/// 所以这里没有补给队的钱包，什么都收。desc/经营规则.md 的「背包与仓库」：卖先弹一道确认，那一道在界面那一侧。
/// 定义上写了不能卖的与还没有价的被拒，各是一种原因；两样都占着时先说不能卖：那一样有了价也卖不了。
/// 价钱是成交价（<see cref="Prices.DealOf"/>），与订货读同一处。拆堆还没有，所以一次卖一整堆。
/// 怎么搭在设计仓 design/经济系统.md 的「收购」一节。
/// </remarks>
public static class Selling
{
    /// <summary>这一样这么多件卖得了多少、卖不了为什么。</summary>
    /// <param name="itemId">哪一样，要在册。</param>
    /// <param name="qualityId">哪一档品质；不带品质的是 <c>null</c>。</param>
    /// <param name="count">几件，至少 1 件。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static SaleQuote QuoteOf(string itemId, string? qualityId, int count, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var item = items.Items.TryGetValue(itemId, out var found)
            ? found
            : throw new ArgumentException($"物品「{itemId}」不在册", nameof(itemId));
        if (!item.Sellable)
        {
            return new SaleQuote(UnitCopper: null, TotalCopper: null, SaleRefusal.NotSellable);
        }

        return Prices.DealOf(itemId, qualityId, items) is { } unit
            ? new SaleQuote(unit, checked(unit * count), Refusal: null)
            : new SaleQuote(UnitCopper: null, TotalCopper: null, SaleRefusal.NoPrice);
    }

    /// <summary>卖掉背包里占着这一处的那一整堆：卖得了就拿走那一堆、钱进主角的钱包；卖不了就被拒，什么都不变。</summary>
    /// <param name="world">现在那一份世界：东西从主角的背包出，钱进他的钱包。</param>
    /// <param name="place">背包里的哪一处：点到一堆占地里的任何一格都是那一堆。空着是调用方的错，当场抛。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static SaleResult Sell(WorldState world, BagPlace place, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(world);

        var bag = world.Bag;
        var at = bag.AnchorOf(place) ?? throw new ArgumentException($"背包{place}空着，没有东西卖得了", nameof(place));
        var stack = bag.StackAt(at)!.Value;
        var quote = QuoteOf(stack.ItemId, stack.QualityId, stack.Count, items);
        if (quote.Refusal is { } why)
        {
            return new SaleResult.Refused(why);
        }

        // 进账那一下先算一遍：钱包装不下这么多时在拿走那一堆之前就抛，背包一件不少。
        var total = quote.TotalCopper!.Value;
        _ = checked(world.Wallet.Copper + total);
        if (!bag.TryRemoveAt(at, stack.Count))
        {
            throw new InvalidOperationException($"背包{at}那一堆有 {stack.Count} 件，却拿不走 —— 核与拿之间背包变了");
        }

        world.Wallet.Add(total);
        return new SaleResult.Sold(stack.ItemId, stack.QualityId, stack.Count, total);
    }
}
