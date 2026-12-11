using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 订货那一页写什么：每件多少、需求供给与点差写暂无、一共多少与钱够不够；还没有价时写订不了；那一问与订好了那一行
/// 写明哪一样、几件、多少钱；一次最多一满堆；放得进游戏菜单的内容区。
/// </summary>
/// <remarks>
/// 规则在设计仓 design/界面系统.md 的「订货与收购」。文本表用的是测试用的一份（每一条写成它自己的键），只判挑哪一句、
/// 填了什么；工程里那一份只核有没有那几条。
/// </remarks>
public class OrderPageTests
{
    private static readonly TextCatalog Text = new(
        OrderPage.TextKeys.Concat(MoneyText.TextKeys).ToDictionary(key => key, key => $"<{key}>")
            .Concat(new Dictionary<string, string>
            {
                [MoneyText.CopperKey] = "{0}铜",
                [MoneyText.SilverKey] = "{0}银",
                [MoneyText.GoldKey] = "{0}金",
                [MoneyText.BetweenKey] = "",
                [OrderPage.UnitPriceKey] = "每件{0}",
                [OrderPage.TotalKey] = "一共{0}",
                [OrderPage.ShortKey] = "还差{0}",
                [OrderPage.CountKey] = "{0}件",
                [OrderPage.AskKey] = "订{0}{1}件{2}",
                [OrderPage.DoneKey] = "好了{0}{1}件",
                [ItemNames.WithQualityKey] = "{0}（{1}）",
                [TestBags.Items.Items[TestBags.TurnipSeed].NameKey] = "芜菁种子",
                [TestBags.Items.Items[TestBags.Turnip].NameKey] = "芜菁",
                [TestBags.Items.Qualities.Single(q => q.Id == TestBags.Common).NameKey] = "寻常",
            })
            .GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.Last().Value));

    private static readonly ShelfItem Seed = new(TestBags.TurnipSeed, null);

    [Fact]
    public void 价钱那几行是每件多少_下面需求供给与点差各写暂无()
    {
        var lines = OrderPage.PriceLines(new OrderQuote(300, 1200, 0), Text);

        Assert.Equal(["每件3银", $"<{OrderPage.DemandKey}>", $"<{OrderPage.SupplyKey}>", $"<{OrderPage.SpreadKey}>"], lines);
        Assert.Equal(OrderPageLayout.PriceLineCount, lines.Count);
    }

    [Fact]
    public void 还没有价时那一行写订不了_一共多少那两行不写()
    {
        var quote = new OrderQuote(null, null, 0);

        Assert.Equal($"<{OrderPage.NoPriceKey}>", OrderPage.PriceLines(quote, Text)[0]);
        Assert.Empty(OrderPage.PayLines(quote, Text));
    }

    [Fact]
    public void 钱够写钱够_不够写还差多少()
    {
        Assert.Equal(["一共12银", $"<{OrderPage.EnoughKey}>"], OrderPage.PayLines(new OrderQuote(300, 1200, 0), Text));
        Assert.Equal(["一共12银", "还差1银50铜"], OrderPage.PayLines(new OrderQuote(300, 1200, 150), Text));
        Assert.Equal(OrderPageLayout.PayLineCount, OrderPage.PayLines(new OrderQuote(300, 1200, 0), Text).Count);
    }

    [Fact]
    public void 那一问写明哪一样几件一共多少_带品质的名字后面写品质()
    {
        Assert.Equal("订芜菁种子5件15银", OrderPage.Ask(Seed, 5, new OrderQuote(300, 1500, 0), TestBags.Items, Text));
        Assert.Equal(
            "订芜菁（寻常）2件16银",
            OrderPage.Ask(new ShelfItem(TestBags.Turnip, TestBags.Common), 2, new OrderQuote(800, 1600, 0), TestBags.Items, Text));
    }

    [Fact]
    public void 还没有价的那一样不该问()
    {
        Assert.Throws<ArgumentException>(() => OrderPage.Ask(Seed, 1, new OrderQuote(null, null, 0), TestBags.Items, Text));
    }

    [Fact]
    public void 屏上那一行订好了写哪一样几件_被拒写为什么()
    {
        Assert.Equal("好了芜菁种子3件", OrderPage.ResultLine(new OrderResult.Ordered(900), Seed, 3, TestBags.Items, Text));
        Assert.Equal($"<{OrderPage.NoPriceKey}>", OrderPage.ResultLine(new OrderResult.NoPrice(), Seed, 3, TestBags.Items, Text));
        Assert.Equal("还差2铜", OrderPage.ResultLine(new OrderResult.ShortOfMoney(2), Seed, 3, TestBags.Items, Text));
    }

    [Fact]
    public void 一次最多订一满堆()
    {
        Assert.Equal(TestBags.Items.Items[TestBags.TurnipSeed].StackLimit, OrderPage.MaxCountOf(Seed, TestBags.Items));
    }

    [Fact]
    public void 文本表里有这一页要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(OrderPage.TextKeys));
    }

    /// <summary>
    /// 右边那一列放得进按钮那一行下面那一块；货架那一片也放得进去，工程里那批种子一页排得下、不用滚。
    /// 排法与代码仓 src/UI/OrderPageView.cs 逐项对应。
    /// </summary>
    [Fact]
    public void 右边那一列与货架都放得进内容区_工程里的种子一页排得下()
    {
        var shipped = CropSheetE2ETests.ShippedCrops().Values.Select(c => c.SeedItemId).Distinct().Count();

        Assert.True(OrderPageLayout.DetailHeight <= BagPageLayout.BodyHeight,
            $"右边那一列要 {OrderPageLayout.DetailHeight}，下面那一块只有 {BagPageLayout.BodyHeight}");
        Assert.True(OrderPageLayout.FrameHeightNeeded(shipped) <= BagPageLayout.BodyHeight,
            $"{shipped} 样货要 {OrderPageLayout.FrameHeightNeeded(shipped)}，下面那一块只有 {BagPageLayout.BodyHeight}");
        Assert.InRange(shipped, 1, OrderPageLayout.MaxShelfItems);
        Assert.True(OrderPageLayout.DetailWidth > 0);
        Assert.Equal(GameMenuLayout.ContentWidth, OrderPageLayout.FrameWidth + BagPageLayout.GroupGap + OrderPageLayout.DetailWidth);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(15, 2)]
    public void 货架几样排几行_不够一行也占一行(int items, int rows)
    {
        Assert.Equal(rows, OrderPageLayout.ShelfRows(items));
    }

    [Fact]
    public void 第几样在第几列第几行_一行排满了换下一行()
    {
        Assert.Equal((0, 0), OrderPageLayout.PositionOf(0));
        Assert.Equal((OrderPageLayout.ShelfColumns - 1, 0), OrderPageLayout.PositionOf(OrderPageLayout.ShelfColumns - 1));
        Assert.Equal((0, 1), OrderPageLayout.PositionOf(OrderPageLayout.ShelfColumns));
    }
}
