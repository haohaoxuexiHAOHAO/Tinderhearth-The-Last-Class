using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 卖给星空补给队：一次一整堆，钱照成交价进主角的钱包；定义上不能卖的、还没有价的被拒，各有一种原因，被拒时什么都不变；
/// 补给队收东西不看自己有多少钱；卖完写档读回，钱与背包都对得上。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」。物品与价钱是测试用值：芜菁每件 800 铜、有品质，寻常那一档系数 1.25；
/// 典籍不能卖；种子还没有价；盾牌占 2×2。写档读回那一条读工程里的物品与配置（<see cref="BaseSetup"/>）。
/// </remarks>
public class SellingTests
{
    private const string Turnip = "turnip";
    private const string Tome = "tome";
    private const string Seed = "seed_no_price";
    private const string Shield = "shield";
    private const string Fine = "fine";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Turnip, hasQuality: true, price: 800),
            Item(Tome, hasQuality: false, price: 5000, sellable: false),
            Item(Seed, hasQuality: false, price: null),
            Item("tome_no_price", hasQuality: false, price: null, sellable: false),
            Item(Shield, hasQuality: false, price: 300, width: 2, height: 2),
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = 1, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Fine, NameKey = "item_quality.fine.name", SortOrder = 1, BasePriceFactor = 1.25, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    /// <summary>一份世界：背包是 3×2 的网格、没有随身栏，空的；钱包里是测试那一份经济配置的起始资金。</summary>
    private static WorldState World() =>
        TestWorlds.On(Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), new Bag(3, 2, Items));

    [Fact]
    public void 卖得了就拿走那一整堆_钱照成交价进主角的钱包()
    {
        var world = World();
        Assert.True(world.Bag.TryAdd(Turnip, Fine, 7));
        var before = world.Wallet.Copper;

        var result = Selling.Sell(world, BagPlace.Grid(0), Items);

        Assert.Equal(new SaleResult.Sold(Turnip, Fine, 7, 1000 * 7), result);
        Assert.Equal(before + 7000, world.Wallet.Copper);
        Assert.True(world.Bag.IsEmpty);
    }

    [Fact]
    public void 页上写的与按下去时判的是同一份()
    {
        Assert.Equal(new SaleQuote(1000, 7000, Refusal: null), Selling.QuoteOf(Turnip, Fine, 7, Items));
        Assert.True(Selling.QuoteOf(Turnip, Fine, 7, Items).CanSell);
    }

    [Fact]
    public void 点到大东西占地里的哪一格都是那一堆()
    {
        var world = World();
        Assert.True(world.Bag.TryAdd(Shield, null, 1));

        var result = Selling.Sell(world, BagPlace.Grid(4), Items);

        Assert.Equal(new SaleResult.Sold(Shield, null, 1, 300), result);
        Assert.True(world.Bag.IsEmpty);
    }

    [Fact]
    public void 定义上不能卖的被拒_背包与钱包都不变()
    {
        var world = World();
        Assert.True(world.Bag.TryAdd(Tome, null, 1));
        var before = world.Wallet.Copper;

        Assert.Equal(new SaleResult.Refused(SaleRefusal.NotSellable), Selling.Sell(world, BagPlace.Grid(0), Items));

        Assert.Equal(before, world.Wallet.Copper);
        Assert.Equal(Tome, world.Bag.StackAt(BagPlace.Grid(0))?.ItemId);
    }

    [Fact]
    public void 还没有价的被拒_背包与钱包都不变()
    {
        var world = World();
        Assert.True(world.Bag.TryAdd(Seed, null, 3));
        var before = world.Wallet.Copper;

        Assert.Equal(new SaleResult.Refused(SaleRefusal.NoPrice), Selling.Sell(world, BagPlace.Grid(0), Items));

        Assert.Equal(before, world.Wallet.Copper);
        Assert.Equal(3, world.Bag.StackAt(BagPlace.Grid(0))?.Count);
    }

    /// <summary>那一样有了价也卖不了，所以先说不能卖：说「还没有价」会让人以为等它有了价就卖得了。</summary>
    [Fact]
    public void 不能卖又没有价时先说不能卖()
    {
        Assert.Equal(SaleRefusal.NotSellable, Selling.QuoteOf("tome_no_price", null, 1, Items).Refusal);
    }

    /// <summary>补给队收东西不看自己有多少钱（工作区根 desc/特殊建筑.md 的「商店与星空补给队收购」）：卖不了只有这两种原因，没有一种是对方钱不够。</summary>
    [Fact]
    public void 补给队收东西不看自己有多少钱()
    {
        Assert.Equal([SaleRefusal.NotSellable, SaleRefusal.NoPrice], Enum.GetValues<SaleRefusal>());
    }

    [Fact]
    public void 空格卖不了是调用方的错_什么都不变()
    {
        var world = World();
        var before = world.Wallet.Copper;

        Assert.Throws<ArgumentException>(() => Selling.Sell(world, BagPlace.Grid(0), Items));

        Assert.Equal(before, world.Wallet.Copper);
    }

    /// <summary>
    /// 收一样工程里的收成进背包，卖掉，写档再读回：读回来的钱包与背包与卖完那一刻一样。读的是工程里的物品与配置，写档写进内存。
    /// </summary>
    [Fact]
    public void 卖完写档读回_钱与背包都对得上()
    {
        var setup = new BaseSetup(rolls: []);
        var world = setup.NewGame().State;
        var harvest = setup.Crops.Values.Select(c => c.YieldItemId).Order(StringComparer.Ordinal).First();
        Assert.True(world.Bag.TryAdd(harvest, Harvesting.HarvestQualityId, 5));
        Assert.True(world.Bag.TryAdd(setup.Items.Items[harvest].MutatesIntoId!, Harvesting.HarvestQualityId, 2));
        var place = BagPlace.Carry(0);
        var sold = Assert.IsType<SaleResult.Sold>(Selling.Sell(world, place, setup.Items));

        var loaded = setup.Load(setup.Write(world));

        Assert.Equal(world.Wallet.Copper, loaded.Wallet.Copper);
        Assert.Equal(TestEconomy.Config.StartCopper + sold.TotalCopper, loaded.Wallet.Copper);
        Assert.Equal(world.Bag.Carry, loaded.Bag.Carry);
        Assert.Equal(world.Bag.Slots, loaded.Bag.Slots);
        Assert.Null(loaded.Bag.StackAt(place));
    }

    private static ItemDefinition Item(
        string id, bool hasQuality, int? price, bool sellable = true, int width = 1, int height = 1) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "herb",
        Footprint = new() { Width = width, Height = height },
        RarityId = "low",
        HasQuality = hasQuality,
        StackLimit = 20,
        BasePriceCopper = price,
        Discardable = true,
        Sellable = sellable,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };
}
