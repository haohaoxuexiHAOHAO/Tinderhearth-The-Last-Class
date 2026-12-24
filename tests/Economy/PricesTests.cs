using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 一件东西的价：基础价是定义上的价乘稀有度的系数，带品质的再乘品质的系数，四舍五入到铜、最少 1 铜；
/// 有一样还没给值就没有价；成交价现在就是基础价。
/// </summary>
/// <remarks>
/// 规则在设计仓 design/物品系统.md 的「基础价」与工作区根 desc/各类公式计算.md 的「价格」。物品与档位是测试用的一小份，
/// 价与系数都是随手挑的数；工程里那一批只核每一种作物的种子与收获物都有价，不核是多少。
/// </remarks>
public class PricesTests
{
    private const string Harvest = "harvest";
    private const string Seed = "seed";
    private const string Good = "good";
    private const string Unpriced = "unpriced";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Harvest, hasQuality: true, price: 800, rarity: "rare"),
            Item(Seed, hasQuality: false, price: 300, rarity: "rare"),
            Item("cheap", hasQuality: false, price: 5, rarity: "half"),
            Item("tiny", hasQuality: false, price: 3, rarity: "tenth"),
            Item("no_price", hasQuality: true, price: null, rarity: "rare"),
            Item("no_rarity_factor", hasQuality: false, price: 300, rarity: "unrated"),
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [
            Tier("rare", sortOrder: 1, factor: 1.5, color: "copper 3"),
            Tier("half", sortOrder: 2, factor: 0.5, color: "ash 7"),
            Tier("tenth", sortOrder: 3, factor: 0.1, color: "gold 5"),
            Tier("unrated", sortOrder: 4, factor: null, color: "moss 2"),
        ],
        [
            Tier(Good, sortOrder: 2, factor: 1.25, color: "ash 6"),
            Tier(Unpriced, sortOrder: 3, factor: null, color: "spirit 3"),
        ],
        name => name.Split(' ')[0]);

    [Fact]
    public void 带品质的是定义上的价乘稀有度系数再乘品质系数()
    {
        Assert.Equal(1500, Prices.BaseOf(Harvest, Good, Items));
    }

    [Fact]
    public void 不带品质的不乘品质系数()
    {
        Assert.Equal(450, Prices.BaseOf(Seed, null, Items));
    }

    /// <summary>5 × 0.5 = 2.5 往上进成 3；3 × 0.1 = 0.3 不足 1 铜，按 1 铜算：能卖的东西不会一个铜都不值。</summary>
    [Fact]
    public void 四舍五入到铜_最少1铜()
    {
        Assert.Equal(3, Prices.BaseOf("cheap", null, Items));
        Assert.Equal(1, Prices.BaseOf("tiny", null, Items));
    }

    [Theory]
    [InlineData("no_price", Good)]
    [InlineData("no_rarity_factor", null)]
    [InlineData(Harvest, Unpriced)]
    public void 有一样还没给值就没有价_不当成1(string itemId, string? qualityId)
    {
        Assert.Null(Prices.BaseOf(itemId, qualityId, Items));
    }

    [Theory]
    [InlineData(Harvest, Good)]
    [InlineData(Seed, null)]
    [InlineData("no_price", Good)]
    public void 成交价现在就是基础价(string itemId, string? qualityId)
    {
        Assert.Equal(Prices.BaseOf(itemId, qualityId, Items), Prices.DealOf(itemId, qualityId, Items));
    }

    [Fact]
    public void 品质与有没有品质对不上就抛_物品不在册也抛()
    {
        Assert.Throws<ArgumentException>(() => Prices.BaseOf(Harvest, null, Items));
        Assert.Throws<ArgumentException>(() => Prices.BaseOf(Seed, Good, Items));
        Assert.Throws<ArgumentException>(() => Prices.BaseOf("missing", null, Items));
        Assert.Throws<ArgumentException>(() => Prices.BaseOf(Harvest, "missing", Items));
    }

    /// <summary>种子要买得到、收上来的要卖得掉：工程里每一种作物的种子、收获物与变异出来的那一种都有价。</summary>
    [Fact]
    public void 工程里每一种作物的种子与收获物都有价()
    {
        var items = ShippedItems.Load();
        var crops = CropSheetE2ETests.ShippedCrops().Values.ToList();

        var unpriced = crops
            .SelectMany(c => new[]
            {
                (c.SeedItemId, (string?)null),
                (c.YieldItemId, Harvesting.HarvestQualityId),
                (c.MutatedYieldItemId(items) ?? c.YieldItemId, Harvesting.HarvestQualityId),
            })
            .Where(p => Prices.BaseOf(p.Item1, p.Item2, items) is null)
            .Select(p => $"{p.Item1}（{p.Item2 ?? "无品质"}）")
            .ToList();

        Assert.NotEmpty(crops);
        Assert.Empty(unpriced);
    }

    private static ItemDefinition Item(string id, bool hasQuality, int? price, string rarity) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "herb",
        Footprint = new() { Width = 1, Height = 1 },
        RarityId = rarity,
        HasQuality = hasQuality,
        StackLimit = 20,
        BasePriceCopper = price,
        Discardable = true,
        Sellable = true,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };

    private static ItemTier Tier(string id, int sortOrder, double? factor, string color) => new()
    {
        Id = id,
        NameKey = $"item_tier.{id}.name",
        SortOrder = sortOrder,
        BasePriceFactor = factor,
        DisplayColor = color,
    };
}
