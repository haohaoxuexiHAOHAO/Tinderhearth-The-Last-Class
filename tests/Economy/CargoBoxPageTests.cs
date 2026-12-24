using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 家旁边的货物箱那一页：箱里的东西按送来的先后一堆一堆找第一块空地摆，一行摆满了往下多一行；页顶写手上或指着的那一堆是什么，
/// 都没有时写怎么拿或箱里空着；拿不过去时屏上那一行写为什么；背包各级都放得进那一页。
/// </summary>
/// <remarks>
/// 规则在设计仓 design/经济系统.md 的「货物箱」一节。文本表用的是测试用的一份（每一条写成它自己的键），只判挑哪一句、填了什么；
/// 工程里那一份只核有没有那几条。物品是测试自己的一小份：种子无品质，芜菁有品质，盾牌占 2×2。
/// </remarks>
public class CargoBoxPageTests
{
    private const string Seed = "seed";
    private const string Turnip = "turnip";
    private const string Shield = "shield";
    private const string Common = "common";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [Item(Seed, hasQuality: false, 1, 1), Item(Turnip, hasQuality: true, 1, 1), Item(Shield, hasQuality: false, 2, 2)],
        [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
        [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
        [new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" }],
        name => name.Split(' ')[0]);

    private static readonly TextCatalog Text = new(
        CargoBoxPage.TextKeys.Append(BagPage.TooBigForCarryKey).ToDictionary(key => key, key => $"<{key}>")
            .Concat(new Dictionary<string, string>
            {
                [CargoBoxPage.StackKey] = "{0}{1}件",
                [ItemNames.WithQualityKey] = "{0}（{1}）",
                [CargoBoxPage.HeldKey] = "拿着{0}",
                [Items.Items[Seed].NameKey] = "种子",
                [Items.Items[Turnip].NameKey] = "芜菁",
                [Items.Qualities.Single(q => q.Id == Common).NameKey] = "寻常",
            })
            .GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.Last().Value));

    // ── 箱里的东西摆在哪 ───────────────────────────────────────────────

    [Fact]
    public void 一格的东西按送来的先后从左往右排_一行摆满了往下多一行()
    {
        var box = new CargoBox();
        for (var i = 0; i < CargoBoxLayout.Columns + 1; i++)
        {
            box.Deliver(Seed, null, 20, Items);
        }

        var blocks = CargoBoxPage.BlocksOf(box, Items);

        Assert.Equal(Enumerable.Range(0, CargoBoxLayout.Columns + 1), blocks.Select(b => b.Stack));
        Assert.Equal((CargoBoxLayout.Columns - 1, 0), (blocks[^2].Column, blocks[^2].Row));
        Assert.Equal((0, 1), (blocks[^1].Column, blocks[^1].Row));
        Assert.Equal(2, CargoBoxPage.RowsOf(blocks));
    }

    /// <summary>一格、2×2、一格：第二堆占第 1–2 列、头两行，第三堆是第一行里接着的那一格；箱里画两行。</summary>
    [Fact]
    public void 大东西照占地占一块_后来的一格找第一块空地()
    {
        var box = new CargoBox();
        box.Deliver(Seed, null, 1, Items);
        box.Deliver(Shield, null, 1, Items);
        box.Deliver(Turnip, Common, 2, Items);

        var blocks = CargoBoxPage.BlocksOf(box, Items);

        Assert.Equal(
            [(0, 0, 1, 1), (1, 0, 2, 2), (3, 0, 1, 1)],
            blocks.Select(b => (b.Column, b.Row, b.Width, b.Height)));
        Assert.Equal(2, CargoBoxPage.RowsOf(blocks));
        Assert.Equal(new BagCell(Turnip, Common, 2, "copper 3", "ash 6"), blocks[2].Content);
    }

    [Fact]
    public void 箱里空着也画一行()
    {
        Assert.Equal(1, CargoBoxPage.RowsOf(CargoBoxPage.BlocksOf(new CargoBox(), Items)));
    }

    [Fact]
    public void 比一行还宽的一样摆不进箱里()
    {
        var wide = ItemCatalog.Build(
            [Item("plank", hasQuality: false, CargoBoxLayout.Columns + 1, 1)],
            [new ItemCategory { Id = "herb", NameKey = "item_category.herb.name", ParentId = null }],
            [new ItemTier { Id = "low", NameKey = "item_rarity.low.name", SortOrder = 1, BasePriceFactor = null, DisplayColor = "copper 3" }],
            [new ItemTier { Id = Common, NameKey = "item_quality.common.name", SortOrder = 2, BasePriceFactor = null, DisplayColor = "ash 6" }],
            name => name.Split(' ')[0]);
        var box = new CargoBox();
        box.Deliver("plank", null, 1, wide);

        Assert.Throws<InvalidOperationException>(() => CargoBoxPage.BlocksOf(box, wide));
    }

    /// <summary>工程里在册的每一样都不比箱里的一行宽：订得到、以后奖励得到的都摆得进去。</summary>
    [Fact]
    public void 工程里每一样东西都摆得进箱里的一行()
    {
        var items = ShippedItems.Load();

        Assert.All(items.Items.Values, item => Assert.InRange(item.Footprint.Width, 1, CargoBoxLayout.Columns));
    }

    // ── 页顶写什么 ────────────────────────────────────────────────────

    [Fact]
    public void 手上拿着箱里一堆就写它_带品质的名字后面写品质()
    {
        Assert.Equal("拿着种子12件", CargoBoxPage.StatusLine(new CargoStack(Seed, null, 12), null, false, Items, Text));
        Assert.Equal(
            "拿着芜菁（寻常）3件",
            CargoBoxPage.StatusLine(new CargoStack(Turnip, Common, 3), new BagCell(Seed, null, 1, "copper 3", null), false, Items, Text));
    }

    [Fact]
    public void 没拿东西时写指着的那一堆_都没有时写怎么拿_箱里空着写箱里什么都没有()
    {
        Assert.Equal("种子5件", CargoBoxPage.StatusLine(null, new BagCell(Seed, null, 5, "copper 3", null), true, Items, Text));
        Assert.Equal($"<{CargoBoxPage.HintKey}>", CargoBoxPage.StatusLine(null, null, false, Items, Text));
        Assert.Equal($"<{CargoBoxPage.EmptyKey}>", CargoBoxPage.StatusLine(null, null, true, Items, Text));
    }

    // ── 拿不过去时写什么 ──────────────────────────────────────────────

    [Fact]
    public void 拿过去了不出提示()
    {
        var bag = new Bag(2, 1, carryCells: 0, Items);
        var stack = new CargoStack(Seed, null, 3);

        Assert.Null(CargoBoxPage.RefusalLine(CargoTakeResult.Taken, bag, stack, Text));
        Assert.Null(CargoBoxPage.RefusalLine(CargoTakeResult.PartlyTaken, bag, stack, Text));
    }

    [Fact]
    public void 指着的那一处放不下_背包里别处还放得下_写换一处()
    {
        var bag = new Bag(2, 1, carryCells: 0, Items);
        Assert.True(bag.TryAdd(Turnip, Common, 1));

        Assert.Equal(
            $"<{CargoBoxPage.BlockedKey}>",
            CargoBoxPage.RefusalLine(CargoTakeResult.Blocked, bag, new CargoStack(Seed, null, 3), Text));
    }

    [Fact]
    public void 背包里一处都放不下_写背包满了()
    {
        var bag = new Bag(1, 1, carryCells: 0, Items);
        Assert.True(bag.TryAdd(Turnip, Common, 1));

        Assert.Equal(
            $"<{CargoBoxPage.BagFullKey}>",
            CargoBoxPage.RefusalLine(CargoTakeResult.Blocked, bag, new CargoStack(Seed, null, 3), Text));
    }

    [Fact]
    public void 有空格却凑不出那么大一块_写挪一挪()
    {
        var bag = new Bag(2, 2, carryCells: 0, Items);
        Assert.Equal(BagPutResult.Placed, bag.PutAt(BagPlace.Grid(3), Seed, null, 1).Result);

        Assert.Equal(
            $"<{CargoBoxPage.NoRoomForSizeKey}>",
            CargoBoxPage.RefusalLine(CargoTakeResult.Blocked, bag, new CargoStack(Shield, null, 1), Text));
    }

    [Fact]
    public void 大东西进不了随身栏_与背包页同一句()
    {
        Assert.Equal(
            $"<{BagPage.TooBigForCarryKey}>",
            CargoBoxPage.RefusalLine(CargoTakeResult.TooBigForCarry, new Bag(2, 2, Items), new CargoStack(Shield, null, 1), Text));
    }

    [Fact]
    public void 文本表里有这一页要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(CargoBoxPage.TextKeys));
    }

    // ── 放不放得下 ────────────────────────────────────────────────────

    /// <summary>工程里背包的每一级都放得进那一页：两块底板并排不比浅底宽，背包那一块放得进它的底板。排法与代码仓 src/UI/CargoBoxPanel.cs 逐项对应。</summary>
    [Fact]
    public void 背包每一级都放得进那一页_箱里至少看得见几行()
    {
        var config = GameConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "game.json")));

        Assert.All(config.BackpackGridByLevel, grid => Assert.True(CargoBoxLayout.Fits(grid, CarrySlotBar.SlotCount), $"{grid}"));
        Assert.True(CargoBoxLayout.VisibleRows >= 2, $"箱里只看得见 {CargoBoxLayout.VisibleRows} 行");
        Assert.True(
            BagPageLayout.FrameHeightNeeded(CargoBoxLayout.VisibleRows, 0) <= CargoBoxLayout.GridFrameHeight,
            $"看得见的那几行要 {BagPageLayout.FrameHeightNeeded(CargoBoxLayout.VisibleRows, 0)}，底板只有 {CargoBoxLayout.GridFrameHeight}");
    }

    [Fact]
    public void 背包比那一页宽就放不下()
    {
        Assert.False(CargoBoxLayout.Fits(new GridSize(20, 2), CarrySlotBar.SlotCount));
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
