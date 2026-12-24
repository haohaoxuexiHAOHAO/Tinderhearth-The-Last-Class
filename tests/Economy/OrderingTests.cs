using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 向来福杂货店订货：货架上是在册的每一种作物的种子；一共多少是每件的成交价乘件数；钱够就扣钱、货当场落进货物箱，
/// 钱不够只拒不赊、写还差多少，还没有价的订不了，被拒时什么都不变。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」与设计仓 design/背包系统.md 的「满了怎么办」。
/// 物品、价钱与钱包里的钱都是测试用值；钱包里是测试那一份经济配置的起始资金。
/// </remarks>
public class OrderingTests
{
    private const string Seed = "seed_priced";
    private const string NoPriceSeed = "seed_no_price";
    private const string Herb = "herb";
    private const string Good = "good";
    private const int SeedPrice = 300;

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Seed, hasQuality: false, price: SeedPrice),
            Item(NoPriceSeed, hasQuality: false, price: null),
            Item(Herb, hasQuality: true, price: 800),
        ],
        [new ItemCategory { Id = "seed", NameKey = "item_category.seed.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = 1, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Good, NameKey = "item_quality.good.name", SortOrder = 1, BasePriceFactor = 1.25, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    private static readonly ShelfItem SeedOnShelf = new(Seed, QualityId: null);

    private static WorldState World() =>
        TestWorlds.On(Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

    [Fact]
    public void 一共多少是每件的成交价乘件数_钱够时差零()
    {
        var quote = Ordering.QuoteOf(new Wallet(10000), SeedOnShelf, 4, Items);

        Assert.Equal(new OrderQuote(SeedPrice, SeedPrice * 4, ShortCopper: 0), quote);
        Assert.True(quote.CanOrder);
    }

    [Fact]
    public void 钱不够时说得出还差多少_订不了()
    {
        var quote = Ordering.QuoteOf(new Wallet(1000), SeedOnShelf, 4, Items);

        Assert.Equal(200, quote.ShortCopper);
        Assert.False(quote.CanOrder);
    }

    [Fact]
    public void 还没有价的那一样一共多少也没有_订不了()
    {
        var quote = Ordering.QuoteOf(new Wallet(10000), new ShelfItem(NoPriceSeed, null), 1, Items);

        Assert.Equal(new OrderQuote(null, null, 0), quote);
        Assert.False(quote.CanOrder);
    }

    [Fact]
    public void 订得了就扣钱_货当场落进货物箱()
    {
        var world = World();
        var before = world.Wallet.Copper;

        var result = Ordering.Place(world, SeedOnShelf, 14, Items);

        Assert.Equal(new OrderResult.Ordered(SeedPrice * 14), result);
        Assert.Equal(before - (SeedPrice * 14), world.Wallet.Copper);
        Assert.Equal(14, world.Cargo.CountOf(Seed, null));
        Assert.True(world.Bag.IsEmpty);
    }

    /// <summary>钱包里正好够 14 件、不够 15 件：只拒不赊，钱一个铜都不少，货物箱一件不多。</summary>
    [Fact]
    public void 钱不够只拒不赊_什么都不变()
    {
        var world = World();
        var before = world.Wallet.Copper;
        Assert.InRange(before, SeedPrice * 14, (SeedPrice * 15) - 1);

        var result = Ordering.Place(world, SeedOnShelf, 15, Items);

        Assert.Equal(new OrderResult.ShortOfMoney((SeedPrice * 15) - before), result);
        Assert.Equal(before, world.Wallet.Copper);
        Assert.True(world.Cargo.IsEmpty);
    }

    [Fact]
    public void 还没有价的订不了_什么都不变()
    {
        var world = World();
        var before = world.Wallet.Copper;

        var result = Ordering.Place(world, new ShelfItem(NoPriceSeed, null), 1, Items);

        Assert.IsType<OrderResult.NoPrice>(result);
        Assert.Equal(before, world.Wallet.Copper);
        Assert.True(world.Cargo.IsEmpty);
    }

    [Fact]
    public void 带品质的货照那一档的价_落进箱里的也是那一档()
    {
        var world = World();

        var result = Ordering.Place(world, new ShelfItem(Herb, Good), 2, Items);

        Assert.Equal(new OrderResult.Ordered(2000), result);
        Assert.Equal(2, world.Cargo.CountOf(Herb, Good));
    }

    [Fact]
    public void 件数不到1件被拒_钱包不变()
    {
        var world = World();
        var before = world.Wallet.Copper;

        Assert.Throws<ArgumentOutOfRangeException>(() => Ordering.Place(world, SeedOnShelf, 0, Items));

        Assert.Equal(before, world.Wallet.Copper);
    }

    [Fact]
    public void 货架上是每一种作物的种子_按标识排_同一样种子只上一格()
    {
        CropDefinition[] crops =
        [
            Crop("crop_b", "seed_b"),
            Crop("crop_a", "seed_a"),
            Crop("crop_c", "seed_a"),
        ];
        var items = ItemCatalog.Build(
            [Item("seed_a", hasQuality: false, price: 1), Item("seed_b", hasQuality: false, price: 1)],
            [new ItemCategory { Id = "seed", NameKey = "item_category.seed.name", ParentId = null }],
            [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = 1, DisplayColor = "copper 3" }],
            [new ItemTier { Id = Good, NameKey = "item_quality.good.name", SortOrder = 1, BasePriceFactor = 1, DisplayColor = "ash 6" }],
            name => name.Split(' ')[0]);

        var shelf = GeneralStore.Shelf(crops, items);

        Assert.Equal([new ShelfItem("seed_a", null), new ShelfItem("seed_b", null)], shelf);
    }

    /// <summary>工程里那批作物都上得了货架，而且每一样都有价：开局订得到第一批种子。</summary>
    [Fact]
    public void 工程里每一种作物的种子都上了货架_每一样都订得了()
    {
        var items = ShippedItems.Load();
        var crops = CropSheetE2ETests.ShippedCrops().Values.ToList();

        var shelf = GeneralStore.Shelf(crops, items);

        Assert.Equal(crops.Select(c => c.SeedItemId).Distinct().Count(), shelf.Count);
        Assert.All(shelf, s => Assert.True(Ordering.QuoteOf(new Wallet(int.MaxValue / 2), s, 1, items).CanOrder, s.ItemId));
    }

    private static CropDefinition Crop(string id, string seed) => new()
    {
        Id = id,
        StageDays = [1, 1],
        RegrowFromStage = null,
        Seasons = [Season.Spring],
        SeedItemId = seed,
        YieldItemId = Herb,
    };

    private static ItemDefinition Item(string id, bool hasQuality, int? price) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "seed",
        Footprint = new() { Width = 1, Height = 1 },
        RarityId = "low",
        HasQuality = hasQuality,
        StackLimit = 20,
        BasePriceCopper = price,
        Discardable = true,
        Sellable = true,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };
}
