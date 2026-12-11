using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一件东西值多少：它的基础价，与卖、买时的成交价。</summary>
/// <remarks>
/// 基础价是物品定义上的价乘它那一档稀有度的系数，带品质的再乘品质的系数（设计仓 design/物品系统.md 的「基础价」一节）。
/// 有一样还没给值，这一件就没有价，交回 <c>null</c>：卖、买那一下被拒，不当成 1，也不当成 0。
/// 成交价现在就是基础价：需求、供给两层与点差还没有，归设计仓台账 GP-43。
/// </remarks>
public static class Prices
{
    /// <summary>这一件的基础价，以铜计，四舍五入到铜、最少 1 铜；有一样还没给值是 <c>null</c>。</summary>
    /// <param name="itemId">物品标识，要在册。</param>
    /// <param name="qualityId">品质标识，要在册；不带品质的东西是 <c>null</c>。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static int? BaseOf(string itemId, string? qualityId, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(items);

        var item = items.Items.TryGetValue(itemId, out var found)
            ? found
            : throw new ArgumentException($"物品「{itemId}」不在册", nameof(itemId));
        if (item.HasQuality != (qualityId is not null))
        {
            throw new ArgumentException(
                item.HasQuality ? $"「{itemId}」带品质，要给品质" : $"「{itemId}」不带品质，给的却是「{qualityId}」", nameof(qualityId));
        }

        var rarity = Tier(items.Rarities, item.RarityId, "稀有度");
        double? quality = qualityId is null ? 1 : Tier(items.Qualities, qualityId, "品质").BasePriceFactor;
        if (item.BasePriceCopper is not { } price || rarity.BasePriceFactor is not { } rarityFactor || quality is not { } qualityFactor)
        {
            return null;
        }

        return Math.Max(1, checked((int)Math.Round(price * rarityFactor * qualityFactor, MidpointRounding.AwayFromZero)));
    }

    /// <summary>这一件卖、买的成交价，以铜计；没有价是 <c>null</c>。现在就是基础价。</summary>
    /// <param name="itemId">物品标识，要在册。</param>
    /// <param name="qualityId">品质标识；不带品质的东西是 <c>null</c>。</param>
    /// <param name="items">在册的物品与两条轴的档位。</param>
    public static int? DealOf(string itemId, string? qualityId, ItemCatalog items) => BaseOf(itemId, qualityId, items);

    private static ItemTier Tier(IReadOnlyList<ItemTier> tiers, string id, string axis) =>
        tiers.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException($"{axis}「{id}」不在册", nameof(id));
}
