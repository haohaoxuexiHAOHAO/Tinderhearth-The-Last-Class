using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>背包里的一键整理、挪格与丢弃，以及随身栏那一排不被整理换掉。</summary>
/// <remarks>
/// 这几样失效都不报错：整理读了原来的格号，整理两次就是两个样子；整理多并了或少并了一件，总数悄悄变了；
/// 整理碰了随身栏，玩家手上那一格换了东西而他没按任何键；摆不下时动了一半，东西就被摆丢了一半。物品表是测试自己的：
/// 芜菁在药材下面、有品质、一堆 20；铁在矿石下面、有品质、一堆 10；药材与矿石都在材料下面；种子无品质；
/// 信件无品质、一堆 1、不可丢弃；箱子在矿石下面、无品质、一堆 1、占 2×2。堆上限是随手挑的，不是数值。
/// </remarks>
public class BagArrangementTests
{
    private const string Turnip = "turnip";
    private const string Iron = "iron";
    private const string Seed = "seed";
    private const string Letter = "letter";
    private const string Crate = "crate";
    private const string Common = "common";
    private const string Fine = "fine";
    private const string Mutated = "mutated";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Turnip, "herb", hasQuality: true, stack: 20),
            Item(Iron, "ore", hasQuality: true, stack: 10),
            Item(Seed, "seed", hasQuality: false, stack: 20),
            Item(Letter, "quest", hasQuality: false, stack: 1, discardable: false),
            Item(Crate, "ore", hasQuality: false, stack: 1, width: 2, height: 2),
        ],
        [
            Category("material", parent: null),
            Category("herb", parent: "material"),
            Category("ore", parent: "material"),
            Category("seed", parent: null),
            Category("quest", parent: null),
        ],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
        [
            new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" },
            new ItemTier { Id = Fine, NameKey = "item_quality.fine.name", SortOrder = 3, BasePriceFactor = null, DisplayColor = "ash 7" },
            new ItemTier { Id = Mutated, NameKey = "item_quality.mutated.name", SortOrder = 5, BasePriceFactor = null, DisplayColor = "spirit 3" },
        ],
        name => name.Split(' ')[0]);

    /// <summary>放五样进一个 8 格、没有随身栏那一排的背包，按放进去的先后各占一格：种子最早、信件最近。</summary>
    private static Bag FiveKinds()
    {
        var bag = new Bag(8, 1, Items);
        Assert.True(bag.TryAdd(Seed, null, 5));
        Assert.True(bag.TryAdd(Turnip, Common, 3));
        Assert.True(bag.TryAdd(Iron, Fine, 2));
        Assert.True(bag.TryAdd(Turnip, Mutated, 4));
        Assert.True(bag.TryAdd(Letter, null, 1));
        return bag;
    }

    private static ItemStack Stack(string item, string? quality, int count, int sequence) => new(item, quality, count, sequence);

    /// <summary>读回一份一行、没有随身栏那一排的背包：给的那几格从左往右排。</summary>
    private static Bag Row(IReadOnlyList<ItemStack?> slots) => Bag.Restore(slots.Count, 1, slots, Items);

    /// <summary>读回一份带随身栏那一排的背包，网格是一行。</summary>
    private static Bag WithCarry(IReadOnlyList<ItemStack?> carry, IReadOnlyList<ItemStack?> grid) =>
        Bag.Restore(carry, grid.Count, 1, grid, Items);

    /// <summary>网格每一格写成「种类:品质:件数」，空格写 _，一眼看得出摆法。</summary>
    private static string Layout(Bag bag) => Describe(bag.Slots);

    /// <summary>随身栏那一排，写法同 <see cref="Layout"/>。</summary>
    private static string CarryLayout(Bag bag) => Describe(bag.Carry);

    private static string Describe(IEnumerable<ItemStack?> cells) =>
        string.Join(" ", cells.Select(s => s is { } x ? $"{x.ItemId}:{x.QualityId ?? "-"}:{x.Count}" : "_"));

    private static Dictionary<(string, string?), int> Totals(Bag bag) =>
        bag.Carry.Concat(bag.Slots).OfType<ItemStack>()
            .GroupBy(s => (s.ItemId, s.QualityId)).ToDictionary(g => g.Key, g => g.Sum(s => s.Count));

    /// <summary>
    /// 照类别排，大类下面的小类挨着大类（芜菁在药材、铁在矿石，两样都在材料下面），再到信件、种子；
    /// 同一种芜菁里变异那一档排在寻常前面。
    /// </summary>
    [Fact]
    public void 一键整理照类别排_同一种里品质好的在前_整理两次结果相同()
    {
        var bag = FiveKinds();
        const string expected = "turnip:mutated:4 turnip:common:3 iron:fine:2 letter:-:1 seed:-:5 _ _ _";

        Assert.Equal(BagArrangeResult.Arranged, bag.Tidy());
        Assert.Equal(expected, Layout(bag));

        Assert.Equal(BagArrangeResult.Arranged, bag.Tidy());
        Assert.Equal(expected, Layout(bag));
    }

    [Fact]
    public void 整理出来的样子不读原来的格号_打乱了再整理还是同一个样子()
    {
        var sorted = FiveKinds();
        sorted.Tidy();

        var shuffled = FiveKinds();
        Assert.Equal(BagMoveResult.Moved, shuffled.Move(0, 7));
        Assert.Equal(BagMoveResult.Moved, shuffled.Move(2, 5));
        Assert.Equal(BagMoveResult.Moved, shuffled.Move(1, 6));
        shuffled.Tidy();

        Assert.Equal(Layout(sorted), Layout(shuffled));
    }

    [Fact]
    public void 一键整理把同标识的散堆并成满堆加至多一个零头_装满的不动_总数一件不变()
    {
        var bag = Row(
        [
            Stack(Turnip, Common, 15, 1), null, Stack(Turnip, Common, 15, 4), Stack(Turnip, Common, 20, 2),
            Stack(Turnip, Mutated, 3, 3), null, Stack(Seed, null, 5, 5), Stack(Seed, null, 7, 6),
        ]);
        var before = Totals(bag);

        bag.Tidy();

        Assert.Equal(before, Totals(bag));
        Assert.Equal(8, bag.SlotCount);
        Assert.Equal("turnip:mutated:3 turnip:common:20 turnip:common:20 turnip:common:10 seed:-:12 _ _ _", Layout(bag));

        // 并出来的那几堆记参与合并的散堆里最近的那个序号；原本装满的那一堆照旧。
        var commons = bag.Slots.OfType<ItemStack>().Where(s => s.Holds(Turnip, Common)).Select(s => s.AcquiredSequence).Order();
        Assert.Equal([2, 4, 4], commons);
        Assert.Equal(6, bag.Slots.OfType<ItemStack>().Single(s => s.ItemId == Seed).AcquiredSequence);
    }

    [Fact]
    public void 整理两次与整理一次一样_没有散堆又排好了时整理什么都不变()
    {
        var bag = Row(
        [
            Stack(Seed, null, 5, 1), Stack(Turnip, Common, 15, 2), null, Stack(Turnip, Common, 8, 3), Stack(Iron, Fine, 4, 4),
        ]);

        bag.Tidy();
        var once = Layout(bag);
        bag.Tidy();

        Assert.Equal(once, Layout(bag));

        var tidy = Row(
        [
            Stack(Turnip, Common, 7, 3), Stack(Iron, Fine, 4, 2), Stack(Seed, null, 5, 1), null,
        ]);
        var untouched = Layout(tidy);

        tidy.Tidy();

        Assert.Equal(untouched, Layout(tidy));
    }

    [Fact]
    public void 随身栏那一排整理一格都不碰_网格里的散堆也不并进随身栏那一堆()
    {
        var bag = WithCarry(
            [Stack(Seed, null, 5, 1), Stack(Turnip, Common, 3, 2), null],
            [Stack(Iron, Fine, 2, 3), Stack(Turnip, Common, 4, 4), null, Stack(Seed, null, 6, 5)]);
        var carry = CarryLayout(bag);
        var before = Totals(bag);

        bag.Tidy();
        Assert.Equal(carry, CarryLayout(bag));
        Assert.Equal("turnip:common:4 iron:fine:2 seed:-:6 _", Layout(bag));
        Assert.Equal(before, Totals(bag));
    }

    [Fact]
    public void 整理之后随身栏那一排一格不变_空着的那一格也没被网格里的东西填上()
    {
        // 随身栏那一排是零散的种子与铁、最后一格空着；网格里也是零散的种子与铁。整理把网格里的并起来、排好，
        // 随身栏那一排一格不变 —— 玩家手上那一格不会在他没按任何键时换了东西，空着的那一格也不会被填上。
        var carryCells = CarrySlotBar.SlotCount;
        ItemStack? Scattered(int i) => Stack(i % 2 == 0 ? Seed : Iron, i % 2 == 0 ? null : Fine, 1, i + 1);
        var carry = Enumerable.Range(0, carryCells).Select(i => i < carryCells - 1 ? Scattered(i) : null).ToList();
        var grid = Enumerable.Range(carryCells, 6).Select(Scattered).ToList();
        var bag = WithCarry(carry, grid);
        var before = CarryLayout(bag);
        var gridBefore = Layout(bag);

        bag.Tidy();
        Assert.Equal(before, CarryLayout(bag));
        Assert.Null(bag.Carry[^1]);
        Assert.NotEqual(gridBefore, Layout(bag));

        // 反过来：同一批随身栏里的东西放在网格里，整理就会把它们并起来、挪开 —— 上面那几条不是碰巧没动。
        var exposed = Row(carry);
        exposed.Tidy();
        Assert.NotEqual(before, Layout(exposed));
    }

    /// <summary>
    /// 照新的先后摆不下全部时，整理一格不动、说得出是摆不下。3×2 的网格里箱子在左上角盖着 2×2，右边那一列两堆芜菁，
    /// 正好摆满；芜菁在药材、箱子在矿石，照类别芜菁在前、先占了上面一行左边两格，箱子就找不到一块 2×2 了。
    /// 同样几样放进 4×2 的网格，摆得下 —— 一堆一堆照先后找第一块够大的空地。
    /// </summary>
    [Fact]
    public void 照新的先后摆不下全部时整理一格不动_原来的摆法放得下()
    {
        var bag = Bag.Restore(
            3, 2, [Stack(Crate, null, 1, 1), null, Stack(Turnip, Mutated, 4, 2), null, null, Stack(Turnip, Common, 3, 3)], Items);
        var before = Layout(bag);

        Assert.Equal(BagArrangeResult.NoRoom, bag.Tidy());
        Assert.Equal(before, Layout(bag));

        var wider = Bag.Restore(
            4, 2, [Stack(Crate, null, 1, 1), null, Stack(Turnip, Mutated, 4, 2), null, null, null, Stack(Turnip, Common, 3, 3), null],
            Items);
        Assert.Equal(BagArrangeResult.Arranged, wider.Tidy());
        Assert.Equal("turnip:mutated:4 turnip:common:3 crate:-:1 _ _ _ _ _", Layout(wider));
    }

    [Fact]
    public void 挪格_目标格空着就搬过去_有别的东西就不动_不互换()
    {
        var bag = FiveKinds();

        Assert.Equal(BagMoveResult.Moved, bag.Move(0, 6));
        Assert.Equal("_ turnip:common:3 iron:fine:2 turnip:mutated:4 letter:-:1 _ seed:-:5 _", Layout(bag));

        // 寻常芜菁指到精铁上、指到变异芜菁上：都是别的东西，两边都不动。
        Assert.Equal(BagMoveResult.Blocked, bag.Move(1, 2));
        Assert.Equal(BagMoveResult.Blocked, bag.Move(1, 3));
        Assert.Equal("_ turnip:common:3 iron:fine:2 turnip:mutated:4 letter:-:1 _ seed:-:5 _", Layout(bag));

        Assert.Equal(BagMoveResult.Moved, bag.Move(3, 3));
        Assert.Equal("_ turnip:common:3 iron:fine:2 turnip:mutated:4 letter:-:1 _ seed:-:5 _", Layout(bag));

        Assert.Throws<ArgumentOutOfRangeException>(() => bag.Move(1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => bag.Move(-1, 0));
        Assert.Throws<ArgumentException>(() => bag.Move(0, 5));
    }

    /// <summary>指到同标识的一堆上：合进去到堆上限为止，剩下的留在原处；那一堆满了就什么都不动。</summary>
    [Fact]
    public void 挪格_指到同标识的一堆上就合进去_到堆上限为止_剩下的留在原处()
    {
        var two = Row([Stack(Turnip, Common, 3, 2), Stack(Turnip, Common, 4, 1)]);
        Assert.Equal(BagMoveResult.Merged, two.Move(0, 1));
        Assert.Equal([null, Stack(Turnip, Common, 7, 2)], two.Slots);

        var near = Row([Stack(Turnip, Common, 15, 1), Stack(Turnip, Common, 10, 2)]);
        Assert.Equal(BagMoveResult.Merged, near.Move(0, 1));
        Assert.Equal([Stack(Turnip, Common, 5, 1), Stack(Turnip, Common, 20, 2)], near.Slots);

        Assert.Equal(BagMoveResult.Blocked, near.Move(0, 1));
        Assert.Equal([Stack(Turnip, Common, 5, 1), Stack(Turnip, Common, 20, 2)], near.Slots);
    }

    [Fact]
    public void 丢弃把一整堆移出背包_不可丢弃的被拒且一件不少_空格没东西可丢()
    {
        var bag = FiveKinds();

        Assert.Equal(BagDiscardResult.Discarded, bag.TryDiscardAt(1));
        Assert.Null(bag.Slots[1]);

        Assert.Equal(BagDiscardResult.NotDiscardable, bag.TryDiscardAt(4));
        Assert.Equal(Letter, bag.Slots[4]?.ItemId);

        Assert.Equal(BagDiscardResult.NothingThere, bag.TryDiscardAt(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => bag.TryDiscardAt(8));
    }

    /// <summary>页上的号先随身栏那一排、再网格；点页上的格挪的、丢的就是背包里那一处。越界当场抛。</summary>
    [Fact]
    public void 页上的号先随身栏再网格_越界当场抛()
    {
        var bag = WithCarry([Stack(Seed, null, 5, 1), null], [null, Stack(Iron, Fine, 2, 2), null]);

        Assert.Equal(BagPlace.Carry(0), BagControls.PlaceOf(bag, 0));
        Assert.Equal(BagPlace.Carry(1), BagControls.PlaceOf(bag, 1));
        Assert.Equal(BagPlace.Grid(0), BagControls.PlaceOf(bag, 2));
        Assert.Equal(BagPlace.Grid(2), BagControls.PlaceOf(bag, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => BagControls.PlaceOf(bag, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => BagControls.PlaceOf(bag, -1));

        Assert.Equal(BagMoveResult.Moved, BagControls.Move(bag, 0, 2));
        Assert.Equal("_ _", CarryLayout(bag));
        Assert.Equal("seed:-:5 iron:fine:2 _", Layout(bag));

        Assert.Equal(BagMoveResult.Moved, BagControls.Move(bag, 3, 1));
        Assert.Equal("_ iron:fine:2", CarryLayout(bag));
        Assert.Equal(BagDiscardResult.Discarded, BagControls.Discard(bag, 1));
        Assert.Equal("_ _", CarryLayout(bag));
    }

    private static ItemCategory Category(string id, string? parent) =>
        new() { Id = id, NameKey = $"item_category.{id}.name", ParentId = parent };

    private static ItemDefinition Item(
        string id, string category, bool hasQuality, int stack, bool discardable = true, int width = 1, int height = 1) => new()
    {
        Id = id,
        NameKey = $"item.{id}.name",
        DescriptionKey = $"item.{id}.description",
        CategoryId = category,
        Footprint = new() { Width = width, Height = height },
        RarityId = "low",
        HasQuality = hasQuality,
        StackLimit = stack,
        BasePriceCopper = null,
        Discardable = discardable,
        Sellable = true,
        UseEffectId = null,
        ConfirmBeforeUse = false,
        MutatesIntoId = null,
    };
}
