using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>货架上的一样：哪一样、什么品质。每件多少照 <see cref="Ordering.QuoteOf"/> 现算，不存在这里。</summary>
/// <param name="ItemId">哪一样。</param>
/// <param name="QualityId">哪一档品质；不带品质的东西是 <c>null</c>。</param>
public sealed record ShelfItem(string ItemId, string? QualityId);

/// <summary>来福杂货店现在卖什么：在册的每一种作物的种子，一样一格，件数不限。</summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「来福杂货店」与「商店与星空补给队收购」：不进城也能在游戏菜单里向商店订货。
/// 上架看所在区的境况档、补货间隔按店的种类定，那两样跟设计仓台账 GP-43；现在货架上只有种子，在册的每一种作物一样，
/// 按种子的标识排，每次打开都是同一个先后。
/// </remarks>
public static class GeneralStore
{
    /// <summary>货架上那几样，按种子的标识排；几种作物用同一样种子的，只上一格。</summary>
    /// <param name="crops">在册的作物。</param>
    /// <param name="items">在册的物品：每一样种子都要在册。</param>
    public static IReadOnlyList<ShelfItem> Shelf(IEnumerable<CropDefinition> crops, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(crops);
        ArgumentNullException.ThrowIfNull(items);

        var seeds = crops.Select(c => c.SeedItemId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var missing = seeds.Where(id => !items.Items.ContainsKey(id)).ToList();
        return missing.Count == 0
            ? [.. seeds.Select(id => new ShelfItem(id, QualityId: null))]
            : throw new ArgumentException($"货架上的种子不在册：「{string.Join("」「", missing)}」", nameof(crops));
    }
}
