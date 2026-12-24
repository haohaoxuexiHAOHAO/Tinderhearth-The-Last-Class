using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>测试用的背包：一份很小的物品表，加一个空背包。只关心地块与日期的那些测试拿它填世界里背包那一格。</summary>
/// <remarks>
/// 芜菁有品质、一堆 20，变了的那一株收上来是变异芜菁（落在标了变异的那一档、有品质、一堆 20）；芜菁种子无品质、一堆 20。
/// 堆上限与星数范围是随手挑的，不是数值。
/// </remarks>
internal static class TestBags
{
    public const string Turnip = "item_turnip";
    public const string TurnipSeed = "item_turnip_seed";
    public const string MutatedTurnip = "item_turnip_mutated";
    public const string MutatedRarity = "mutated";

    /// <summary>一颗星：收上来的作物都是它。</summary>
    public const int OneStar = 1;

    /// <summary>三颗星：同一种东西星数不同时拿来分堆。</summary>
    public const int ThreeStars = 3;

    /// <summary>
    /// 测试用的星数规矩：1 到 10 星，每颗星涨 0.25。星色的色带照测试里那个「名字的第一个词」的色板：变异那一色与变异那一档的框色
    /// 同在 spirit 上，没变异那一色在 ember 上。
    /// </summary>
    public static readonly ItemStarRule Stars = new()
    {
        MinStars = 1,
        MaxStars = 10,
        UnmutatedColor = "ember 5",
        MutatedColor = "spirit 4",
        PriceStepPerStar = 0.25,
    };

    public static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Turnip, hasQuality: true) with { MutatesIntoId = MutatedTurnip },
            Item(TurnipSeed, hasQuality: false),
            Item(MutatedTurnip, hasQuality: true) with { RarityId = MutatedRarity },
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [
            new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" },
            new ItemTier
            {
                Id = MutatedRarity, NameKey = "item_rarity.mutated.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "spirit 3",
                MarksMutation = true,
            },
        ],
        Stars,
        name => name.Split(' ')[0]);

    /// <summary>一个空背包：一行 <paramref name="slots"/> 格的网格，格号与从前那一串格子一样从左往右数。</summary>
    public static Bag Empty(int slots = 4) => new(slots, 1, Items);

    /// <summary>读回一份一行的背包：给的那几格从左往右排。物品表不给就用这一份小表。</summary>
    public static Bag Row(IReadOnlyList<ItemStack?> slots, ItemCatalog? items = null) =>
        Bag.Restore(slots.Count, 1, slots, items ?? Items);

    private static ItemDefinition Item(string id, bool hasQuality) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "herb",
        Footprint = new() { Width = 1, Height = 1 },
        RarityId = "low",
        HasQuality = hasQuality,
        StackLimit = 20,
        BasePriceCopper = null,
        Discardable = true,
        Sellable = true,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };
}
