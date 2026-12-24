using System.Reflection;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 从家旁边的货物箱拿东西进背包：点箱里一堆、再点背包里一处，空着就整堆拿过去；指着同一样没满的那一堆就合进去，合不下的留在箱里；
/// 背包放不下就不拿，那一堆一件不少地留在箱里；拿来拿去东西一件不多一件不少；没有往箱里放的入口。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「背包与仓库」与设计仓 design/背包系统.md 的「满了怎么办」。
/// 物品是测试自己的一小份：种子一堆 20、无品质，芜菁有品质，盾牌占 2×2；网格与随身栏多大是随手挑的。
/// </remarks>
public class CargoTakingTests
{
    private const string Seed = "seed";
    private const string Turnip = "turnip";
    private const string Shield = "shield";
    private const string Common = "common";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Seed, hasQuality: false, width: 1, height: 1),
            Item(Turnip, hasQuality: true, width: 1, height: 1),
            Item(Shield, hasQuality: false, width: 2, height: 2),
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    /// <summary>一份世界：背包是 3×2 的网格加随身栏两格，空的；箱里照给的先后送进来这几份。</summary>
    private static WorldState World(params (string ItemId, string? QualityId, int Count)[] deliveries)
    {
        var world = TestWorlds.On(
            Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), new Bag(3, 2, carryCells: 2, Items));
        foreach (var (itemId, qualityId, count) in deliveries)
        {
            world.Cargo.Deliver(itemId, qualityId, count, Items);
        }

        return world;
    }

    [Fact]
    public void 整堆拿进背包空着的一格_箱里那一堆没了()
    {
        var world = World((Seed, null, 12), (Turnip, Common, 3));

        Assert.Equal(CargoTakeResult.Taken, CargoTaking.Take(world, 0, BagPlace.Grid(4)));

        Assert.Equal(12, world.Bag.StackAt(BagPlace.Grid(4))?.Count);
        Assert.Equal([new CargoStack(Turnip, Common, 3)], world.Cargo.Stacks);
    }

    [Fact]
    public void 拿进随身栏那一排就拿在手上了()
    {
        var world = World((Seed, null, 12));

        Assert.Equal(CargoTakeResult.Taken, CargoTaking.Take(world, 0, BagPlace.Carry(1)));

        Assert.Equal(Seed, world.Bag.Carry[1]?.ItemId);
        Assert.True(world.Cargo.IsEmpty);
    }

    [Fact]
    public void 合进同一样没满的那一堆_合到堆上限为止_剩下的留在箱里()
    {
        var world = World((Seed, null, 12));
        Assert.True(world.Bag.TryAdd(Seed, null, 15));

        Assert.Equal(CargoTakeResult.PartlyTaken, CargoTaking.Take(world, 0, BagPlace.Carry(0)));

        Assert.Equal(20, world.Bag.Carry[0]?.Count);
        Assert.Equal([new CargoStack(Seed, null, 7)], world.Cargo.Stacks);
    }

    [Fact]
    public void 合进去正好拿完_算整堆拿过去了()
    {
        var world = World((Seed, null, 5));
        Assert.True(world.Bag.TryAdd(Seed, null, 15));

        Assert.Equal(CargoTakeResult.Taken, CargoTaking.Take(world, 0, BagPlace.Carry(0)));

        Assert.Equal(20, world.Bag.Carry[0]?.Count);
        Assert.True(world.Cargo.IsEmpty);
    }

    /// <summary>背包里那一格是芜菁：种子放不过去，背包一格不变，箱里那一堆一件不少。</summary>
    [Fact]
    public void 背包放不下就不拿_那一堆留在箱里()
    {
        var world = World((Seed, null, 12));
        Assert.True(world.Bag.TryAdd(Turnip, Common, 2));
        var bag = world.Bag.Clone();

        Assert.Equal(CargoTakeResult.Blocked, CargoTaking.Take(world, 0, BagPlace.Carry(0)));

        Assert.Equal([new CargoStack(Seed, null, 12)], world.Cargo.Stacks);
        Assert.Equal(bag.Carry, world.Bag.Carry);
        Assert.Equal(bag.Slots, world.Bag.Slots);
    }

    [Fact]
    public void 大东西指着随身栏那一排_什么都不动()
    {
        var world = World((Shield, null, 1));

        Assert.Equal(CargoTakeResult.TooBigForCarry, CargoTaking.Take(world, 0, BagPlace.Carry(0)));

        Assert.Equal([new CargoStack(Shield, null, 1)], world.Cargo.Stacks);
        Assert.True(world.Bag.IsEmpty);
    }

    /// <summary>拿成的、只拿了一部分的、拿不过去的都走一遍：每一样箱里加背包里的件数，始终是送进来的那么多。</summary>
    [Fact]
    public void 拿来拿去东西一件不多一件不少()
    {
        var world = World((Seed, null, 45), (Turnip, Common, 4), (Shield, null, 1));
        var delivered = new Dictionary<string, int> { [Seed] = 45, [Turnip] = 4, [Shield] = 1 };

        CargoTaking.Take(world, 0, BagPlace.Carry(0));
        CargoTaking.Take(world, 0, BagPlace.Carry(0));
        CargoTaking.Take(world, 2, BagPlace.Carry(1));
        CargoTaking.Take(world, 2, BagPlace.Grid(0));
        CargoTaking.Take(world, 1, BagPlace.Grid(5));

        foreach (var (itemId, count) in delivered)
        {
            var inBox = world.Cargo.Stacks.Where(s => s.ItemId == itemId).Sum(s => s.Count);
            var inBag = world.Bag.Carry.Concat(world.Bag.Slots).OfType<ItemStack>().Where(s => s.ItemId == itemId).Sum(s => s.Count);
            Assert.Equal(count, inBox + inBag);
        }
    }

    /// <summary>
    /// 货物箱只出不进：改它的公开方法只有送货与拿走两个，从箱里拿东西的也只有拿进背包这一个方向。
    /// 这一条失败，就是有人加了往箱里放的路，先回去读设计仓 design/背包系统.md 的「满了怎么办」。
    /// </summary>
    [Fact]
    public void 没有往箱里放的入口()
    {
        var boxChanges = typeof(CargoBox)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && m.ReturnType == typeof(void))
            .Select(m => m.Name)
            .Order(StringComparer.Ordinal);
        var taking = typeof(CargoTaking)
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name);

        Assert.Equal([nameof(CargoBox.Deliver), nameof(CargoBox.Take)], boxChanges);
        Assert.Equal([nameof(CargoTaking.Take)], taking);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void 箱里第几堆越界是调用方的错_什么都不动(int stack)
    {
        var world = World((Seed, null, 3));

        Assert.Throws<ArgumentOutOfRangeException>(() => CargoTaking.Take(world, stack, BagPlace.Grid(0)));

        Assert.Equal([new CargoStack(Seed, null, 3)], world.Cargo.Stacks);
        Assert.True(world.Bag.IsEmpty);
    }

    private static ItemDefinition Item(string id, bool hasQuality, int width, int height) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "herb",
        Footprint = new() { Width = width, Height = height },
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
