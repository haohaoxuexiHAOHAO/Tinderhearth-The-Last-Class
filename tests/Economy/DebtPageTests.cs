using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 债务那一页写什么：还欠本金、欠着的利息、每季利率、这一季末会记多少（第一季写免息、还清了写不再记）；
/// 「还多少」照配置里那几档由小到大，最后是能还多少还多少，每一种写这一下怎么抵或为什么还不了；还之前问一句，还了写结果。
/// </summary>
/// <remarks>
/// 这一页答什么、必须显示什么在设计仓 design/界面系统.md 的「债务」一节。用一份假文本表，钱写成「1金2银3铜」那样，
/// 每一句写成看得出填了什么的样子；工程里那一份另有一条核每一句都在、占位个数对得上。测试那一份季利率 0.02，还多少那两档是 500 与 20000。
/// </remarks>
public class DebtPageTests
{
    private static readonly GameDate Summer = new(1, Season.Summer, 10);
    private static readonly GameDate Spring = new(1, Season.Spring, 10);

    private static readonly TextCatalog Text = new(
        DebtPage.TextKeys.Concat(MoneyText.TextKeys).ToDictionary(key => key, key => $"<{key}>")
            .Concat(new Dictionary<string, string>
            {
                [MoneyText.CopperKey] = "{0}铜",
                [MoneyText.SilverKey] = "{0}银",
                [MoneyText.GoldKey] = "{0}金",
                [MoneyText.BetweenKey] = "",
                [DebtPage.PrincipalKey] = "本金{0}",
                [DebtPage.InterestKey] = "利息{0}",
                [DebtPage.RateKey] = "季利率{0}%",
                [DebtPage.SeasonEndKey] = "季末记{0}",
                [DebtPage.StepKey] = "还{0}",
                [DebtPage.SplitKey] = "还{0}：利{1}本{2}",
                [DebtPage.ShortKey] = "差{0}",
                [DebtPage.AskKey] = "问{0}/{1}/{2}",
                [DebtPage.DoneKey] = "还了{0}欠{1}",
                [DebtPage.DonePaidOffKey] = "还了{0}清",
            })
            .GroupBy(pair => pair.Key)
            .ToDictionary(group => group.Key, group => group.Last().Value));

    private static RepayQuote Quote(int copper, Debt debt, RepayChoice choice) => Repaying.QuoteOf(new Wallet(copper), debt, choice);

    /// <summary>987654 是 98 金 76 银 54 铜；这一季末记 987654 × 0.02 = 19753.08，舍掉零头是 1 金 97 银 53 铜。</summary>
    [Fact]
    public void 债那几行写本金_欠着的利息_季利率与这一季末会记多少()
    {
        var lines = DebtPage.FactLines(new Debt(987654, 1234), Summer, TestEconomy.Config, Text);

        Assert.Equal(["本金98金76银54铜", "利息12银34铜", "季利率2%", "季末记1金97银53铜"], lines);
        Assert.Equal(DebtPageLayout.FactLineCount, lines.Count);
    }

    [Fact]
    public void 第一季写免息_还清了写不再记利息()
    {
        Assert.Equal($"<{DebtPage.SeasonEndFreeKey}>", DebtPage.FactLines(new Debt(987654, 0), Spring, TestEconomy.Config, Text)[^1]);
        Assert.Equal($"<{DebtPage.SeasonEndPaidOffKey}>", DebtPage.FactLines(new Debt(0, 0), Summer, TestEconomy.Config, Text)[^1]);
        Assert.Equal("本金0铜", DebtPage.FactLines(new Debt(0, 0), Summer, TestEconomy.Config, Text)[0]);
    }

    [Theory]
    [InlineData(0.015, "1.5")]
    [InlineData(0.02, "2")]
    [InlineData(0.125, "12.5")]
    [InlineData(0, "0")]
    public void 季利率写成百分数里的那个数_后面不留多余的0(double rate, string expected)
    {
        Assert.Equal(expected, DebtPage.RateText(rate));
    }

    [Fact]
    public void 还多少照配置里那几档由小到大_最后是能还多少还多少()
    {
        var choices = DebtPage.Choices(TestEconomy.Config);

        Assert.Equal([new RepayChoice.Step(500), new RepayChoice.Step(20000), new RepayChoice.All()], choices);
        Assert.Equal(["还5银", "还2金", $"<{DebtPage.AllKey}>"], choices.Select(c => DebtPage.ChoiceLabel(c, Text)));
    }

    [Fact]
    public void 按钮右边那一行_还得了写这一下怎么抵_还不了写为什么()
    {
        var debt = new Debt(5000, 300);

        Assert.Equal("还5银：利3银本2银", DebtPage.ChoiceLine(Quote(1000, debt, new RepayChoice.Step(500)), Text));
        Assert.Equal("还7银：利3银本4银", DebtPage.ChoiceLine(Quote(700, debt, new RepayChoice.All()), Text));
        Assert.Equal("差1银", DebtPage.ChoiceLine(Quote(400, debt, new RepayChoice.Step(500)), Text));
        Assert.Equal($"<{DebtPage.EmptyWalletKey}>", DebtPage.ChoiceLine(Quote(0, debt, new RepayChoice.All()), Text));
        Assert.Equal($"<{DebtPage.PaidOffKey}>", DebtPage.ChoiceLine(Quote(1000, new Debt(0, 0), new RepayChoice.Step(500)), Text));
    }

    [Fact]
    public void 还之前那一问写还多少_先抵利息多少再抵本金多少_还不了的不问()
    {
        var debt = new Debt(5000, 300);

        Assert.Equal("问5银/3银/2银", DebtPage.Ask(Quote(1000, debt, new RepayChoice.Step(500)), Text));
        Assert.Throws<ArgumentException>(() => DebtPage.Ask(Quote(400, debt, new RepayChoice.Step(500)), Text));
    }

    [Fact]
    public void 还了屏上写还了多少与还欠多少_还清了写还清了_被拒写为什么()
    {
        var repaid = new RepayResult.Repaid(new DebtPayment(300, 200));

        Assert.Equal("还了5银欠48银", DebtPage.ResultLine(repaid, new Debt(4800, 0), Text));
        Assert.Equal("还了5银清", DebtPage.ResultLine(repaid, new Debt(0, 0), Text));
        Assert.Equal("差1银", DebtPage.ResultLine(new RepayResult.Refused(new RepayRefusal.ShortOfMoney(100)), new Debt(5000, 300), Text));
    }

    /// <summary>工程里的文本表：这一页要的每一句都在，每一种情形都填得进去，填出来没有缺文本的占位。</summary>
    [Fact]
    public void 工程里的文本表有这一页的每一句_占位个数对得上()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var debt = new Debt(5000, 300);
        var step = new RepayChoice.Step(500);

        Assert.Empty(table.MissingKeys(DebtPage.TextKeys));
        Assert.Empty(table.MissingKeys(MoneyText.TextKeys));
        string[] lines =
        [
            .. DebtPage.FactLines(debt, Summer, TestEconomy.Config, table),
            .. DebtPage.FactLines(debt, Spring, TestEconomy.Config, table),
            .. DebtPage.FactLines(new Debt(0, 0), Summer, TestEconomy.Config, table),
            .. DebtPage.Choices(TestEconomy.Config).Select(c => DebtPage.ChoiceLabel(c, table)),
            DebtPage.ChoiceLine(Quote(1000, debt, step), table),
            DebtPage.ChoiceLine(Quote(400, debt, step), table),
            DebtPage.ChoiceLine(Quote(0, debt, new RepayChoice.All()), table),
            DebtPage.ChoiceLine(Quote(1000, new Debt(0, 0), step), table),
            DebtPage.Ask(Quote(1000, debt, step), table),
            DebtPage.ResultLine(new RepayResult.Repaid(new DebtPayment(300, 200)), new Debt(4800, 0), table),
            DebtPage.ResultLine(new RepayResult.Repaid(new DebtPayment(300, 200)), new Debt(0, 0), table),
            table[DebtPage.AskYesKey],
            table[DebtPage.AskNoKey],
            table[DebtPage.LenderKey],
        ];
        Assert.All(lines, line => Assert.DoesNotContain("{", line));
        Assert.All(lines, line => Assert.DoesNotContain("◆", line));
    }

    /// <summary>
    /// 工程里那几档加能还多少还多少，一种一行，整页放得进游戏菜单的内容区；按钮上的字不比最长那一句长。
    /// 排法与代码仓 src/UI/DebtPageView.cs 逐项对应。
    /// </summary>
    [Fact]
    public void 这一页放得进内容区_按钮上的字放得下()
    {
        var shipped = EconomyConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "economy.json")));
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var choices = DebtPage.Choices(shipped);

        Assert.True(DebtPageLayout.Height(choices.Count) <= GameMenuLayout.ContentHeight,
            $"{choices.Count} 种还多少要 {DebtPageLayout.Height(choices.Count)}，内容区只有 {GameMenuLayout.ContentHeight}");
        Assert.True(DebtPageLayout.ChoiceLineWidth > 0);
        Assert.All(choices, c => Assert.InRange(DebtPage.ChoiceLabel(c, table).Length, 1, DebtPageLayout.ChoiceLabelChars));
    }

    [Fact]
    public void 这一页至少一种还多少()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DebtPageLayout.Height(0));
    }
}
