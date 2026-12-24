using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一件东西值多少：它的基础价，与卖、买时的成交价。</summary>
/// <remarks>
/// 基础价是物品定义上的价乘它那一档稀有度的系数，带品质的再乘品质系数：1 + 每颗星涨多少 ×（星数 − 1）
/// （设计仓 design/物品系统.md 的「基础价」一节，式子在工作区根 desc/各类公式计算.md 的「价格」）。
/// 有一样还没给值，这一件就没有价，交回 <c>null</c>：卖、买那一下被拒，不当成 1，也不当成 0。
/// 成交价现在就是基础价：需求、供给两层与点差还没有，归设计仓台账 GP-43。
/// </remarks>
public static class Prices
{
    /// <summary>这一件的基础价，以铜计，四舍五入到铜、最少 1 铜；有一样还没给值是 <c>null</c>。</summary>
    /// <param name="itemId">物品标识，要在册。</param>
    /// <param name="stars">几颗星，要在范围里；不带品质的东西是 <c>null</c>。</param>
    /// <param name="items">在册的物品、稀有度那几档与星数规矩。</param>
    public static int? BaseOf(string itemId, int? stars, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);

        if (items.StarsProblem(itemId, stars) is { } problem)
        {
            throw new ArgumentException(problem, nameof(stars));
        }

        var item = items.Items[itemId];
        var rarity = items.Rarities.FirstOrDefault(t => t.Id == item.RarityId)
            ?? throw new ArgumentException($"稀有度「{item.RarityId}」不在册", nameof(itemId));
        var quality = stars is { } count ? items.Stars.PriceFactorOf(count) : 1;
        if (item.BasePriceCopper is not { } price || rarity.BasePriceFactor is not { } rarityFactor)
        {
            return null;
        }

        return Math.Max(1, checked((int)Math.Round(price * rarityFactor * quality, MidpointRounding.AwayFromZero)));
    }

    /// <summary>这一件卖、买的成交价，以铜计；没有价是 <c>null</c>。现在就是基础价。</summary>
    /// <param name="itemId">物品标识，要在册。</param>
    /// <param name="stars">几颗星；不带品质的东西是 <c>null</c>。</param>
    /// <param name="items">在册的物品、稀有度那几档与星数规矩。</param>
    public static int? DealOf(string itemId, int? stars, ItemCatalog items) => BaseOf(itemId, stars, items);
}
