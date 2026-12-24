using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 背包页上按方向键：一堆占几格都只停一下，走进一块落在对着原来那一行（列）的那一格；这一行上没有格了才去那一边最近的那一样；
/// 拿着一堆时，拿起来的那一块里一格一格走。每一堆、每一格空地都走得到。
/// </summary>
/// <remarks>物品用一份测试自己的小表：盾占 2×2，石头、种子、芜菁各占 1 格。</remarks>
public class BagPageFocusTests
{
    private const string Turnip = "turnip";
    private const string Seed = "turnip_seed";
    private const string Stone = "stone";
    private const string Shield = "shield";
    private const string Common = "common";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            Item(Turnip, hasQuality: true, stackLimit: 20),
            Item(Seed, hasQuality: false, stackLimit: 20),
            Item(Stone, hasQuality: false, stackLimit: 5),
            Item(Shield, hasQuality: false, stackLimit: 1, width: 2, height: 2),
        ],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    /// <summary>
    /// 随身栏 4 格（第 0 格一堆种子），下面 4×3 的网格：盾在网格 (0, 0)、石头在 (3, 0)。页上的号：
    /// 第 0 行是随身栏 0–3；第 1 行 4（盾）5（盾）6 7（石头）；第 2 行 8（盾）9（盾）10 11；第 3 行 12–15。
    /// </summary>
    private static Bag Sample() => Bag.Restore(
        [Stack(Seed, null, 3, 1), null, null, null],
        4, 3,
        [Stack(Shield, null, 1, 2), null, null, Stack(Stone, null, 2, 3), null, null, null, null, null, null, null, null],
        Items);

    [Fact]
    public void 一堆占几格都只停一下_按一下就出了那一块()
    {
        var focus = BagPageFocus.Of(Sample(), held: null);

        Assert.Equal(5, focus.Next(6, FocusDirection.Left));
        Assert.Equal(6, focus.Next(5, FocusDirection.Right));
        Assert.Equal(13, focus.Next(5, FocusDirection.Down));
        Assert.Equal(1, focus.Next(9, FocusDirection.Up));
    }

    [Fact]
    public void 走进一块_落在对着原来那一行或那一列的那一格()
    {
        var focus = BagPageFocus.Of(Sample(), held: null);

        // 从盾右边、第 2 行那一格往左：落在盾的第 2 行，不是它左上角那一格（页上第 4 格）。
        Assert.Equal(9, focus.Next(10, FocusDirection.Left));
        // 从盾下面、第 1 列那一格往上：落在盾的第 1 列。
        Assert.Equal(9, focus.Next(13, FocusDirection.Up));
    }

    [Fact]
    public void 那一边一样都没有_就是走出网格()
    {
        var focus = BagPageFocus.Of(Sample(), held: null);

        Assert.Null(focus.Next(0, FocusDirection.Up));
        Assert.Null(focus.Next(7, FocusDirection.Right));
        Assert.Null(focus.Next(12, FocusDirection.Down));
        Assert.Null(focus.Next(12, FocusDirection.Left));
        // 盾贴着左边：从它右边那一列往左，越过整块之后什么都没有。
        Assert.Null(focus.Next(5, FocusDirection.Left));
    }

    [Fact]
    public void 拿着一堆时_拿起来的那一块里一格一格走_别的那几块照旧一下越过()
    {
        var holdingShield = BagPageFocus.Of(Sample(), held: 4);

        Assert.Equal(5, holdingShield.Next(4, FocusDirection.Right));
        Assert.Equal(8, holdingShield.Next(4, FocusDirection.Down));
        Assert.Equal(6, holdingShield.Next(5, FocusDirection.Right));

        var holdingSeed = BagPageFocus.Of(Sample(), held: 0);

        Assert.Equal(13, holdingSeed.Next(5, FocusDirection.Down));
    }

    [Fact]
    public void 往网格外面找时_从现在这一样朝那一边的边上对着这一行的那一格找()
    {
        var focus = BagPageFocus.Of(Sample(), held: null);

        // 盾占页上 4、5、8、9：从它左下那一格往右，边上那一格是右下；从右上那一格往左，是左上。
        Assert.Equal(9, focus.EdgeToward(8, FocusDirection.Right));
        Assert.Equal(4, focus.EdgeToward(5, FocusDirection.Left));
        Assert.Equal(9, focus.EdgeToward(5, FocusDirection.Down));
        Assert.Equal(5, focus.EdgeToward(9, FocusDirection.Up));
        // 一格大的就是它自己；拿着盾时，盾的每一格也各是一样。
        Assert.Equal(6, focus.EdgeToward(6, FocusDirection.Right));
        Assert.Equal(4, BagPageFocus.Of(Sample(), held: 4).EdgeToward(4, FocusDirection.Right));
    }

    [Fact]
    public void 随身栏那一排不满一行时_往上走到最近的那一格()
    {
        // 随身栏 3 格、网格 4 宽：网格第一行最右那一格（页上第 6 格）上面没有格。
        var bag = Bag.Restore([null, null, null], 4, 2, new ItemStack?[8], Items);
        var focus = BagPageFocus.Of(bag, held: null);

        Assert.Equal(2, focus.Next(6, FocusDirection.Up));
    }

    [Fact]
    public void 随身栏那一排比网格窄时_往上往下走到正对着的那一格()
    {
        // 随身栏 2 格、网格 4 宽：随身栏在第 0、1 列。网格第一行第 1 列（页上第 3 格）往上是随身栏第 2 格，
        // 第 2 列（页上第 4 格）往上那一列没有格，去最近的随身栏第 2 格；随身栏第 2 格往下是网格第一行第 1 列。
        var bag = Bag.Restore([null, null], 4, 2, new ItemStack?[8], Items);
        var focus = BagPageFocus.Of(bag, held: null);

        Assert.Equal(1, focus.Next(3, FocusDirection.Up));
        Assert.Equal(0, focus.Next(2, FocusDirection.Up));
        Assert.Equal(1, focus.Next(4, FocusDirection.Up));
        Assert.Equal(3, focus.Next(1, FocusDirection.Down));
    }

    [Fact]
    public void 随身栏那一排比网格宽时_一行排开_上下左右照样走得通()
    {
        // 随身栏 5 格、网格 3×2：随身栏在第 0 行第 0–4 列，网格第一行是页上第 5–7 格。
        // 随身栏第 4 格（页上第 4 格）下面那一列没有格，去下面最近的那一格 —— 网格第一行最右那一格；
        // 随身栏第 3、4 格往右照样一格一格走；网格第一行第 1 列往上是随身栏第 1 格。
        var bag = Bag.Restore([null, null, null, null, null], 3, 2, new ItemStack?[6], Items);
        var focus = BagPageFocus.Of(bag, held: null);

        Assert.Equal(7, focus.Next(4, FocusDirection.Down));
        Assert.Equal(4, focus.Next(3, FocusDirection.Right));
        Assert.Null(focus.Next(4, FocusDirection.Right));
        Assert.Equal(1, focus.Next(6, FocusDirection.Up));
        AssertAllReachable(bag);
    }

    [Fact]
    public void 这一行上没有格了_才去那一边最近的那一样()
    {
        // 随身栏 3 格、网格 4 宽：随身栏最后一格（页上第 2 格）右边没有格，去右边最近的那一格 —— 网格第一行最右那一格；
        // 那一格右边什么都没有，走出网格。
        var bag = Bag.Restore([null, null, null], 4, 2, new ItemStack?[8], Items);
        var focus = BagPageFocus.Of(bag, held: null);

        Assert.Equal(6, focus.Next(2, FocusDirection.Right));
        Assert.Null(focus.Next(6, FocusDirection.Right));
    }

    [Fact]
    public void 每一堆每一格空地都走得到()
    {
        AssertAllReachable(Sample());

        // 3×3 塞满，一格一堆：没有空地，也一样一样走得到。
        var full = Bag.Restore(
            3, 3,
            [
                Stack(Turnip, Common, 1, 1), Stack(Stone, null, 1, 2), Stack(Stone, null, 1, 3),
                Stack(Stone, null, 1, 4), Stack(Stone, null, 1, 5), Stack(Turnip, Common, 1, 6),
                Stack(Stone, null, 1, 7), Stack(Turnip, Common, 1, 8), Stack(Stone, null, 1, 9),
            ],
            Items);
        AssertAllReachable(full);
    }

    [Fact]
    public void 说手上拿着一格空地_当场报错()
    {
        Assert.Throws<ArgumentException>(() => BagPageFocus.Of(Sample(), held: 6));
    }

    /// <summary>从每一格出发，一直按方向键，走得到每一样。</summary>
    private static void AssertAllReachable(Bag bag)
    {
        var focus = BagPageFocus.Of(bag, held: null);
        var cells = Enumerable.Range(0, bag.CarryCount + bag.SlotCount).ToList();
        var everything = cells.Select(i => ThingAt(bag, i)).ToHashSet();

        foreach (var start in cells)
        {
            var reached = new HashSet<int> { start };
            var queue = new Queue<int>([start]);
            while (queue.TryDequeue(out var at))
            {
                foreach (var direction in Enum.GetValues<FocusDirection>())
                {
                    if (focus.Next(at, direction) is { } next && reached.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            var missed = everything.Except(reached.Select(i => ThingAt(bag, i))).ToList();
            Assert.True(missed.Count == 0, $"从页上第 {start} 格出发走不到：{string.Join("、", missed)}");
        }
    }

    /// <summary>一格算哪一样：被一堆盖着的算那一堆（记它左上角那一格的号），空格算它自己。</summary>
    private static int ThingAt(Bag bag, int index) => BagPage.AnchorIndexOf(bag, index) ?? index;

    private static ItemStack Stack(string item, string? quality, int count, int sequence) => new(item, quality, count, sequence);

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
