using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 收购那一页写什么：几件、每件多少，需求供给与点差写暂无（与订货页同三行）、一共多少；卖不了时价钱那一行写为什么、不写一共多少；
/// 那一问与卖掉了那一行写明哪一样、几件、多少钱；没选时写怎么看价钱；背包每一级都放得进那一页。
/// </summary>
/// <remarks>
/// 规则在设计仓 design/界面系统.md 的「订货与收购」。文本表用的是测试用的一份（每一条写成它自己的键），只判挑哪一句、填了什么；
/// 工程里那一份只核有没有那几条。
/// </remarks>
public class SellPageTests
{
    private static readonly TextCatalog Text = new(
        SellPage.TextKeys.Concat(OrderPage.TextKeys).Concat(MoneyText.TextKeys).ToDictionary(key => key, key => $"<{key}>")
            .Concat(new Dictionary<string, string>
            {
                [MoneyText.CopperKey] = "{0}铜",
                [MoneyText.SilverKey] = "{0}银",
                [MoneyText.GoldKey] = "{0}金",
                [MoneyText.BetweenKey] = "",
                [SellPage.CountKey] = "{0}件",
                [SellPage.UnitPriceKey] = "每件{0}",
                [SellPage.TotalKey] = "一共{0}",
                [SellPage.AskKey] = "卖{0}{1}件{2}",
                [SellPage.DoneKey] = "卖掉{0}{1}件{2}",
                [ItemNames.WithQualityKey] = "{0}（{1}）",
                [TestBags.Items.Items[TestBags.Turnip].NameKey] = "芜菁",
                [TestBags.Items.Qualities.Single(q => q.Id == TestBags.Common).NameKey] = "寻常",
            })
            .GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.Last().Value));

    private static readonly SaleQuote Sellable = new(800, 4000, Refusal: null);

    [Fact]
    public void 价钱那几行是每件多少_下面需求供给与点差各写暂无_与订货页同三行()
    {
        var lines = SellPage.PriceLines(Sellable, Text);

        Assert.Equal(["每件8银", $"<{OrderPage.DemandKey}>", $"<{OrderPage.SupplyKey}>", $"<{OrderPage.SpreadKey}>"], lines);
        Assert.Equal(SellPageLayout.PriceLineCount, lines.Count);
    }

    [Theory]
    [InlineData(SaleRefusal.NotSellable, SellPage.NotSellableKey)]
    [InlineData(SaleRefusal.NoPrice, SellPage.NoPriceKey)]
    public void 卖不了时价钱那一行写为什么_一共多少那一行不写(SaleRefusal why, string key)
    {
        var quote = new SaleQuote(null, null, why);

        Assert.Equal($"<{key}>", SellPage.PriceLines(quote, Text)[0]);
        Assert.Null(SellPage.TotalLine(quote, Text));
        Assert.Equal($"<{key}>", SellPage.RefusalLine(why, Text));
    }

    [Fact]
    public void 几件与一共多少()
    {
        Assert.Equal("5件", SellPage.CountLine(5, Text));
        Assert.Equal("一共40银", SellPage.TotalLine(Sellable, Text));
    }

    /// <summary>右边那一列头上那一块下面那几行，正好是几件、价钱那几行与一共多少：页上留的行数与写出来的一样多。</summary>
    [Fact]
    public void 右边那一列留的行数与写出来的一样多()
    {
        var lines = 1 + SellPage.PriceLines(Sellable, Text).Count + 1;

        Assert.Equal(SellPageLayout.DetailLineCount, lines);
    }

    [Fact]
    public void 那一问写明哪一样几件一共多少_带品质的名字后面写品质()
    {
        Assert.Equal(
            "卖芜菁（寻常）5件40银",
            SellPage.Ask(TestBags.Turnip, TestBags.Common, 5, Sellable, TestBags.Items, Text));
    }

    [Fact]
    public void 卖不了的那一堆不该问()
    {
        Assert.Throws<ArgumentException>(
            () => SellPage.Ask(TestBags.Turnip, TestBags.Common, 5, new SaleQuote(null, null, SaleRefusal.NoPrice), TestBags.Items, Text));
    }

    [Fact]
    public void 屏上那一行卖掉了写哪一样几件进账多少_被拒写为什么()
    {
        Assert.Equal(
            "卖掉芜菁（寻常）5件40银",
            SellPage.ResultLine(new SaleResult.Sold(TestBags.Turnip, TestBags.Common, 5, 4000), TestBags.Items, Text));
        Assert.Equal(
            $"<{SellPage.NotSellableKey}>",
            SellPage.ResultLine(new SaleResult.Refused(SaleRefusal.NotSellable), TestBags.Items, Text));
    }

    [Fact]
    public void 没选时写怎么看价钱_背包空着写没有东西可卖()
    {
        Assert.Equal($"<{SellPage.PickKey}>", SellPage.HintLine(bagEmpty: false, Text));
        Assert.Equal($"<{SellPage.EmptyKey}>", SellPage.HintLine(bagEmpty: true, Text));
    }

    [Fact]
    public void 文本表里有这一页要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(SellPage.TextKeys));
    }

    /// <summary>
    /// 工程里背包的每一级都放得进那一页：背包那一块放得进下面那一块的高，右边那一列留得出一行字那么宽；右边那一列的高也放得下。
    /// 排法与代码仓 src/UI/SellPanel.cs 逐项对应。
    /// </summary>
    [Fact]
    public void 背包每一级都放得进那一页_右边那一列也放得下()
    {
        var config = GameConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "game.json")));

        Assert.All(config.BackpackGridByLevel, grid => Assert.True(SellPageLayout.Fits(grid, CarrySlotBar.SlotCount), $"{grid}"));
        Assert.True(SellPageLayout.DetailHeight <= SellPageLayout.BodyHeight,
            $"右边那一列要 {SellPageLayout.DetailHeight}，下面那一块只有 {SellPageLayout.BodyHeight}");
        Assert.Equal(
            CommissionBoardLayout.ContentHeight,
            SellPageLayout.ToolbarHeight + BagPageLayout.GroupGap + SellPageLayout.BodyHeight);
    }

    [Fact]
    public void 背包宽到右边那一列放不下一行字就不行()
    {
        // 一列一列加宽，右边那一列头一回窄过一行字的那个宽度不行；窄一列的那个还行，差的就是右边那一列的宽。
        var tooWide = Enumerable.Range(1, 64).First(w => SellPageLayout.DetailWidth(w) < SellPageLayout.DetailMinWidth);

        Assert.False(SellPageLayout.Fits(new GridSize(tooWide, 2), CarrySlotBar.SlotCount));
        Assert.True(SellPageLayout.Fits(new GridSize(tooWide - 1, 2), CarrySlotBar.SlotCount));
    }
}
