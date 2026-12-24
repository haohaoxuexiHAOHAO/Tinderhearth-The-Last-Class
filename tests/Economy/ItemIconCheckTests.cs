using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>物品图标那一次核对，与图标应当多大。</summary>
/// <remarks>
/// 这几样失效全都不报错：缺图标的那一格空着，玩家分不清「没东西」与「有东西没图」；复制出来忘了改标识，后一份顶掉
/// 前一份，表现只是另一样东西缺图标；图标画得与占地不一样大，背包页里那一块画不满或者压出去。
/// 变异出来的是另一种物品，它缺图标与别的东西缺图标是同一条。
/// </remarks>
public class ItemIconCheckTests
{
    /// <summary>一格 16 像素：设计仓 production/像素绘制原则.md 的「像素基准」。引擎层传的是界面那一侧的基础单位。</summary>
    private const int CellPixels = 16;

    private const string Gem = "item_gem";

    private static readonly IconSize OneCell = new(Width: 16, Height: 16);

    private static readonly IconSize TwoByTwo = new(Width: 32, Height: 32);

    /// <summary>测试那份小表加一颗占 2×2、有品质、不会变异的宝石。</summary>
    private static readonly ItemCatalog WithGem = ItemCatalog.Build(
        [
            .. TestBags.Items.Items.Values,
            TestBags.Items.Items[TestBags.Turnip] with { Id = Gem, Footprint = new() { Width = 2, Height = 2 }, MutatesIntoId = null },
        ],
        TestBags.Items.Categories.Values,
        TestBags.Items.Rarities,
        TestBags.Items.Qualities,
        name => name.Split(' ')[0]);

    private static ItemIconEntry Seed() => new(TestBags.TurnipSeed, Icon: OneCell, NotDrawnYet: false);

    private static ItemIconEntry Turnip() => new(TestBags.Turnip, Icon: OneCell, NotDrawnYet: false);

    private static ItemIconEntry MutatedTurnip() => new(TestBags.MutatedTurnip, Icon: OneCell, NotDrawnYet: false);

    private static ItemIconEntry GemIcon(IconSize icon) => new(Gem, Icon: icon, NotDrawnYet: false);

    /// <summary>勾了「暂无」、图标那一格空着的那一份。</summary>
    private static ItemIconEntry NotDrawn(string itemId) => new(itemId, Icon: null, NotDrawnYet: true);

    /// <summary>报错里点名一样东西的写法：物品「标识」。芜菁的标识是种子与变异芜菁标识的开头，只比裸标识会认错。</summary>
    private static string Named(string itemId) => $"物品「{itemId}」";

    private static IReadOnlyList<string> Problems(ItemCatalog items, IReadOnlyList<ItemIconEntry?> icons) =>
        ItemIconCheck.Problems(items, icons, CellPixels);

    [Fact]
    public void 每一样都配对了时没有问题()
    {
        Assert.Empty(Problems(TestBags.Items, [Seed(), Turnip(), MutatedTurnip()]));
        Assert.Empty(Problems(TestBags.Items, [MutatedTurnip(), Turnip(), Seed()]));
    }

    [Fact]
    public void 在册物品缺图标_一种一行()
    {
        var problems = Problems(TestBags.Items, []);

        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, p => p.Contains(Named(TestBags.Turnip)) && p.Contains("没有图标"));
        Assert.Contains(problems, p => p.Contains(Named(TestBags.TurnipSeed)) && p.Contains("没有图标"));
        Assert.Contains(problems, p => p.Contains(Named(TestBags.MutatedTurnip)) && p.Contains("没有图标"));
    }

    /// <summary>变异出来的那一种用它自己的图标资源：原来那一种配了图，不顶替它那一份。</summary>
    [Fact]
    public void 变异出来的那一种没配图标_照样报一行()
    {
        var problem = Assert.Single(Problems(TestBags.Items, [Seed(), Turnip()]));

        Assert.Contains(Named(TestBags.MutatedTurnip), problem);
        Assert.Contains("没有图标", problem);
    }

    [Fact]
    public void 两份配给同一个物品_点名是哪两项()
    {
        // 照指南配好一份再复制、忘了改标识：后一份顶掉前一份，而芜菁就成了「在册但没有图标」。
        var problems = Problems(TestBags.Items, [Seed(), Seed(), MutatedTurnip()]);

        Assert.Contains(problems, p => p.Contains("第 0 项与第 1 项") && p.Contains(TestBags.TurnipSeed));
        Assert.Contains(problems, p => p.Contains(Named(TestBags.Turnip)) && p.Contains("没有图标"));
    }

    [Fact]
    public void 图标那一张空着_不在册的物品_空着的一项_各报一行且一次全报()
    {
        var problems = Problems(TestBags.Items,
        [
            Seed() with { Icon = null },
            new ItemIconEntry("item_turnp", Icon: OneCell, NotDrawnYet: false),
            null,
            Turnip(),
            MutatedTurnip(),
        ]);

        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, p => p.Contains(TestBags.TurnipSeed) && p.Contains("（Icon）是空的"));
        Assert.Contains(problems, p => p.Contains("item_turnp") && p.Contains("不在册"));
        Assert.Contains(problems, p => p.Contains("第 2 项") && p.Contains("空的"));
    }

    [Theory]
    [InlineData(1, 1, 16, 16)]
    [InlineData(2, 2, 32, 32)]
    [InlineData(1, 3, 16, 48)]
    [InlineData(3, 2, 48, 32)]
    public void 图标应当多大_占地的宽高各乘一格的像素数(int width, int height, int expectedWidth, int expectedHeight)
    {
        var footprint = new ItemFootprint { Width = width, Height = height };

        Assert.Equal(new IconSize(Width: expectedWidth, Height: expectedHeight), ItemIconCheck.IconSizeFor(footprint, CellPixels));
    }

    [Fact]
    public void 大东西的图标正好是它那一块那么大时没有问题()
    {
        Assert.Empty(Problems(WithGem, [Seed(), Turnip(), MutatedTurnip(), GemIcon(TwoByTwo)]));
    }

    [Fact]
    public void 图标尺寸与占地对不上_一行写清应当多大与实际多大()
    {
        var problem = Assert.Single(Problems(TestBags.Items, [Seed() with { Icon = TwoByTwo }, Turnip(), MutatedTurnip()]));

        Assert.Contains(TestBags.TurnipSeed, problem);
        Assert.Contains("占地 1×1", problem);
        Assert.Contains("应当正好 16×16", problem);
        Assert.Contains("Icon 是 32×32", problem);
    }

    [Fact]
    public void 大东西画成一格那么大_报的是它那一块的大小()
    {
        var problem = Assert.Single(Problems(WithGem, [Seed(), Turnip(), MutatedTurnip(), GemIcon(OneCell)]));

        Assert.Contains(Gem, problem);
        Assert.Contains("占地 2×2", problem);
        Assert.Contains("应当正好 32×32", problem);
        Assert.Contains("Icon 是 16×16", problem);
    }

    [Fact]
    public void 勾了暂无的那一样不配图也没有问题_有品质的与大东西都一样()
    {
        Assert.Empty(Problems(
            WithGem,
            [NotDrawn(TestBags.TurnipSeed), NotDrawn(TestBags.Turnip), NotDrawn(TestBags.MutatedTurnip), NotDrawn(Gem)]));
        Assert.Empty(Problems(TestBags.Items, [Seed(), NotDrawn(TestBags.Turnip), NotDrawn(TestBags.MutatedTurnip)]));
    }

    [Fact]
    public void 暂无不顶替漏配_在册却一份都没有的照旧报()
    {
        // 「暂无」要显式勾：什么都没配的那一样仍然是漏填，不许当成暂无放过去。
        var problem = Assert.Single(Problems(TestBags.Items, [NotDrawn(TestBags.TurnipSeed), NotDrawn(TestBags.MutatedTurnip)]));

        Assert.Contains(Named(TestBags.Turnip), problem);
        Assert.Contains("没有图标", problem);
    }

    [Fact]
    public void 勾了暂无又配了图_一件报一行写清两条出路()
    {
        var seed = NotDrawn(TestBags.TurnipSeed) with { Icon = OneCell };
        var turnip = NotDrawn(TestBags.Turnip) with { Icon = OneCell };

        var problems = Problems(TestBags.Items, [seed, turnip, MutatedTurnip()]);

        Assert.Equal(2, problems.Count);
        Assert.All(problems, p => Assert.Contains("去掉暂无", p));
        Assert.All(problems, p => Assert.Contains("清空", p));
        Assert.Contains(problems, p => p.Contains(Named(TestBags.TurnipSeed)));
        Assert.Contains(problems, p => p.Contains(Named(TestBags.Turnip)));
    }

    [Fact]
    public void 暂无的那一份照样核重与不在册()
    {
        var problems = Problems(
            TestBags.Items,
            [NotDrawn(TestBags.TurnipSeed), NotDrawn(TestBags.TurnipSeed), Turnip(), MutatedTurnip(), NotDrawn("item_turnp")]);

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("都配给了物品") && p.Contains(TestBags.TurnipSeed));
        Assert.Contains(problems, p => p.Contains("item_turnp") && p.Contains("不在册"));
    }

    [Fact]
    public void 还是暂无的那几样按标识排_不重复_空着的那一项不算()
    {
        string[] expected = [.. new[] { TestBags.TurnipSeed, TestBags.Turnip }.Order(StringComparer.Ordinal)];

        var listed = ItemIconCheck.NotDrawnYet(
            [NotDrawn(TestBags.TurnipSeed), null, Seed() with { ItemId = "item_other" }, NotDrawn(TestBags.Turnip), NotDrawn(TestBags.TurnipSeed)]);

        Assert.Equal(expected, listed);
        Assert.Empty(ItemIconCheck.NotDrawnYet([Seed(), Turnip(), MutatedTurnip()]));
    }
}
