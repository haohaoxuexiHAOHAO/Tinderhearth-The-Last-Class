using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 从背包外面放进来一堆（货物箱里的一堆这一类）：空着就整堆落在指着的那一处，左上角对准它、出了网格往里挪；指着同标识没满的那一堆就合进去，
/// 合到堆上限为止；压到别的东西、同标识那一堆满了、大东西指着随身栏那一排，都什么都不动。进来的那一堆记一个新的序号。
/// </summary>
/// <remarks>规则在设计仓 design/背包系统.md 的「放在哪与挪动」一节。物品用一份测试自己的小表，堆上限与网格大小是随手挑的、不是数值。</remarks>
public class BagPutTests
{
    private const string Turnip = "turnip";
    private const string Seed = "turnip_seed";
    private const string Shield = "shield";
    private const string Common = "common";

    /// <summary>芜菁有品质、一堆 20；种子无品质、一堆 20；盾牌占 2×2、一堆 1 件。</summary>
    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Turnip, hasQuality: true, stackLimit: 20),
            Item(Seed, hasQuality: false, stackLimit: 20),
            Item(Shield, hasQuality: false, stackLimit: 1, width: 2, height: 2),
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    /// <summary>网格 4×3，随身栏两格。</summary>
    private static Bag Empty() => new(4, 3, carryCells: 2, Items);

    [Fact]
    public void 空着的一格_整堆落在那里_记一个比已有的都新的序号()
    {
        var bag = Empty();
        Assert.True(bag.TryAdd(Turnip, Common, 3));
        var before = bag.Carry[0]!.Value.AcquiredSequence;

        var put = bag.PutAt(BagPlace.Grid(5), Seed, null, 12);

        Assert.Equal(new BagPut(BagPutResult.Placed, 12), put);
        var placed = bag.StackAt(BagPlace.Grid(5))!.Value;
        Assert.Equal((Seed, (string?)null, 12), (placed.ItemId, placed.QualityId, placed.Count));
        Assert.True(placed.AcquiredSequence > before);
    }

    [Fact]
    public void 随身栏那一排空着的一格也放得进去()
    {
        var bag = Empty();

        Assert.Equal(new BagPut(BagPutResult.Placed, 4), bag.PutAt(BagPlace.Carry(1), Seed, null, 4));

        Assert.Equal(4, bag.Carry[1]?.Count);
    }

    [Fact]
    public void 指着同标识没满的那一堆_合到堆上限为止_放不完的那几件不进来()
    {
        var bag = Empty();
        Assert.True(bag.TryAdd(Seed, null, 15));

        var put = bag.PutAt(BagPlace.Carry(0), Seed, null, 12);

        Assert.Equal(new BagPut(BagPutResult.Merged, 5), put);
        Assert.Equal(20, bag.Carry[0]?.Count);
        Assert.Null(bag.Carry[1]);
        Assert.All(bag.Slots, slot => Assert.Null(slot));
    }

    [Fact]
    public void 同标识那一堆满了_放不下_什么都没动()
    {
        var bag = Empty();
        Assert.True(bag.TryAdd(Seed, null, 20));

        Assert.Equal(new BagPut(BagPutResult.Blocked, 0), bag.PutAt(BagPlace.Carry(0), Seed, null, 3));

        Assert.Equal(20, bag.Carry[0]?.Count);
        Assert.Null(bag.Carry[1]);
    }

    [Fact]
    public void 指着别的东西_放不下_不互换()
    {
        var bag = Empty();
        Assert.True(bag.TryAdd(Turnip, Common, 2));
        var before = bag.Carry[0];

        Assert.Equal(new BagPut(BagPutResult.Blocked, 0), bag.PutAt(BagPlace.Carry(0), Seed, null, 3));

        Assert.Equal(before, bag.Carry[0]);
        Assert.Null(bag.Carry[1]);
    }

    [Fact]
    public void 大东西指着随身栏那一排进不去()
    {
        var bag = Empty();

        Assert.Equal(new BagPut(BagPutResult.TooBigForCarry, 0), bag.PutAt(BagPlace.Carry(0), Shield, null, 1));

        Assert.True(bag.IsEmpty);
    }

    /// <summary>4×3 的网格，指着右下角那一格（第 11 格）：2×2 的盾牌往里挪到左上角落在第 6 格，盖住 6、7、10、11。</summary>
    [Fact]
    public void 大东西左上角对准指着的那一格_出了网格往里挪到刚好放进去()
    {
        var bag = Empty();

        Assert.Equal(new BagPut(BagPutResult.Placed, 1), bag.PutAt(BagPlace.Grid(11), Shield, null, 1));

        Assert.Equal(Shield, bag.StackAt(BagPlace.Grid(6))?.ItemId);
        foreach (var cell in (int[])[6, 7, 10, 11])
        {
            Assert.Equal(BagPlace.Grid(6), bag.AnchorOf(BagPlace.Grid(cell)));
        }
    }

    /// <summary>指着的第 0 格空着，可 2×2 那一块要盖住第 5 格，那里有种子。</summary>
    [Fact]
    public void 指着的一格空着_大东西那一块压到别的堆_放不下_什么都没动()
    {
        var bag = new Bag(4, 3, carryCells: 0, Items);
        Assert.Equal(BagPutResult.Placed, bag.PutAt(BagPlace.Grid(5), Seed, null, 1).Result);

        Assert.Equal(new BagPut(BagPutResult.Blocked, 0), bag.PutAt(BagPlace.Grid(0), Shield, null, 1));

        Assert.Null(bag.AnchorOf(BagPlace.Grid(0)));
        Assert.Equal(Seed, bag.StackAt(BagPlace.Grid(5))?.ItemId);
    }

    [Fact]
    public void 一次比一堆多_物品不在册_品质对不上_位置越界都是调用方的错()
    {
        var bag = Empty();

        Assert.Throws<ArgumentOutOfRangeException>(() => bag.PutAt(BagPlace.Grid(0), Seed, null, 21));
        Assert.Throws<ArgumentOutOfRangeException>(() => bag.PutAt(BagPlace.Grid(0), Seed, null, 0));
        Assert.Throws<ArgumentException>(() => bag.PutAt(BagPlace.Grid(0), "missing", null, 1));
        Assert.Throws<ArgumentException>(() => bag.PutAt(BagPlace.Grid(0), Turnip, null, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => bag.PutAt(BagPlace.Grid(12), Seed, null, 1));
        Assert.True(bag.IsEmpty);
    }

    private static ItemDefinition Item(string id, bool hasQuality, int stackLimit, int width = 1, int height = 1) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = "herb",
        Footprint = new() { Width = width, Height = height },
        RarityId = "low",
        HasQuality = hasQuality,
        StackLimit = stackLimit,
        BasePriceCopper = null,
        Discardable = true,
        Sellable = true,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };
}
