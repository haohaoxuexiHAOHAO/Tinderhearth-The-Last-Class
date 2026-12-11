using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>订一笔货要花多少、钱够不够。页上写的与按下去时判的是同一份（<see cref="Ordering.QuoteOf"/>）。</summary>
/// <param name="UnitCopper">每件多少，以铜计；还没有价是 <c>null</c>。</param>
/// <param name="TotalCopper">一共多少，以铜计；还没有价是 <c>null</c>。</param>
/// <param name="ShortCopper">还差多少，以铜计；钱够或还没有价是 0。</param>
public sealed record OrderQuote(int? UnitCopper, int? TotalCopper, int ShortCopper)
{
    /// <summary>订得了：有价，钱也够。</summary>
    public bool CanOrder => TotalCopper is not null && ShortCopper == 0;
}

/// <summary>订一笔货的结果：订好了，或者被拒、为什么。被拒时什么都不变。</summary>
public abstract record OrderResult
{
    private OrderResult()
    {
    }

    /// <summary>订好了：钱从主角的钱包扣掉了，货落进了家旁边的货物箱。</summary>
    /// <param name="TotalCopper">一共花了多少，以铜计。</param>
    public sealed record Ordered(int TotalCopper) : OrderResult;

    /// <summary>这一样还没有价，订不了。</summary>
    public sealed record NoPrice : OrderResult;

    /// <summary>钱不够：只拒不赊，一个铜都不扣。</summary>
    /// <param name="ShortCopper">还差多少，以铜计。</param>
    public sealed record ShortOfMoney(int ShortCopper) : OrderResult;
}

/// <summary>在游戏菜单里向商店订货：先核价钱够不够，都过了才扣钱、送货，要么全做、要么一样不变。</summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」：不进城也能订货；desc/经营规则.md 的「背包与仓库」：买先弹一道确认，
/// 那一道在界面那一侧。订的货当场落进家旁边的货物箱，不直接进背包（设计仓 design/背包系统.md 的「满了怎么办」），
/// 所以背包满不满不挡订货。价钱是成交价（<see cref="Prices.DealOf"/>）。
/// </remarks>
public static class Ordering
{
    /// <summary>订这么多件要花多少、钱够不够。</summary>
    /// <param name="wallet">主角的钱包。</param>
    /// <param name="item">订哪一样。</param>
    /// <param name="count">几件，至少 1 件。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static OrderQuote QuoteOf(Wallet wallet, ShelfItem item, int count, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        if (Prices.DealOf(item.ItemId, item.QualityId, items) is not { } unit)
        {
            return new OrderQuote(UnitCopper: null, TotalCopper: null, ShortCopper: 0);
        }

        var total = checked(unit * count);
        return new OrderQuote(unit, total, wallet.ShortfallOf(total));
    }

    /// <summary>订这一笔：有价、钱也够，就扣钱、把货送进货物箱；不然被拒，什么都不变。</summary>
    /// <param name="world">现在那一份世界：钱从主角的钱包出，货落进它的货物箱。</param>
    /// <param name="item">订哪一样。</param>
    /// <param name="count">几件，至少 1 件。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static OrderResult Place(WorldState world, ShelfItem item, int count, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(world);

        var quote = QuoteOf(world.Wallet, item, count, items);
        if (quote.TotalCopper is not { } total)
        {
            return new OrderResult.NoPrice();
        }

        if (quote.ShortCopper > 0)
        {
            return new OrderResult.ShortOfMoney(quote.ShortCopper);
        }

        // 送货那一下先在一个空箱上试一遍：那一样不在册、品质对不上时在扣钱之前就抛，钱包一个铜都不少。
        new CargoBox().Deliver(item.ItemId, item.QualityId, count, items);
        if (!world.Wallet.TrySpend(total))
        {
            throw new InvalidOperationException($"一共 {total} 铜，核过钱够，钱包却付不出 —— 核与付之间钱包变了");
        }

        world.Cargo.Deliver(item.ItemId, item.QualityId, count, items);
        return new OrderResult.Ordered(total);
    }
}
