using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>委托板那一页写什么：页顶写冒险评级与几点，每一条写全那几样，无门槛那一条认得出来，接不了的原因写在那一条里。</summary>
/// <remarks>
/// 必须显示的那几样在设计仓 design/界面系统.md 的「派工、委托板、订货与建造下单」一节。用的是一份假文本表，
/// 每一句写成看得出填了什么的样子；工程里那一份另有一条核每一句都在、占位个数对得上。
/// </remarks>
public class CommissionBoardPageTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);

    private static readonly TextCatalog Fake = new(
        TestCommissions.Content.TextKeys.ToDictionary(key => key, key => key)
            .Concat(new Dictionary<string, string>
            {
                [MoneyText.GoldKey] = "{0}g",
                [MoneyText.SilverKey] = "{0}s",
                [MoneyText.CopperKey] = "{0}c",
                [MoneyText.BetweenKey] = "+",
                [CommissionBoardPage.RatingKey] = "rating:{0}",
                [CommissionBoardPage.NowKey] = "now:{0}",
                [CommissionBoardPage.NoThresholdKey] = "free",
                [CommissionBoardPage.HoursKey] = "{0}h",
                [CommissionBoardPage.EnergyKey] = "{0}e",
                [CommissionBoardPage.DepositKey] = "dep:{0}",
                [CommissionBoardPage.PartyKey] = "{0}-{1}",
                [CommissionBoardPage.PartyExactKey] = "={0}",
                [CommissionBoardPage.TraitKey] = "trait:{0}",
                [CommissionBoardPage.DaysLeftKey] = "{0}d",
                [CommissionBoardPage.RefusedKey] = "no:{0}",
                [CommissionBoardPage.RefusalJoinKey] = "|",
                [CommissionBoardPage.TavernClosedKey] = "closed@{0}",
                [CommissionBoardPage.DepartedTodayKey] = "departed",
                [CommissionBoardPage.RatingTooLowKey] = "need:{0}",
                [CommissionBoardPage.DepositShortKey] = "short:{0}",
                [CommissionBoardPage.BackTooLateKey] = "back:{0}>{1}",
                [CommissionBoardPage.EmptyKey] = "empty",
            })
            .ToDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>那一天 6:30 的世界：板上照给定的先后放那几条，冒险评级给定点数，主角的钱包是开新档时那一个。</summary>
    private static WorldState World(int ratingPoints, params PostedCommission[] posted) =>
        World(ratingPoints, TestEconomy.NewWallet(), posted);

    /// <summary>同上，主角的钱包给定。</summary>
    private static WorldState World(int ratingPoints, Wallet wallet, params PostedCommission[] posted) => new(
        Day,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        CommissionBoard.Restore(posted),
        new AdventureRating(ratingPoints),
        TestCommissions.Seed,
        wallet,
        TestEconomy.NewDebt());

    private static PostedCommission Posted(string templateId, GameDate postedOn) => new(templateId, postedOn, "plain");

    [Fact]
    public void 每一条写难度目标与代价_照板上的先后()
    {
        var world = World(40, Posted(TestCommissions.HardA, Day), Posted(TestCommissions.Free, new GameDate(1, Season.Spring, 1)));

        var rows = CommissionBoardPage.Rows(world, TestCommissions.Content, Fake);

        Assert.Equal([TestCommissions.HardA, TestCommissions.Free], rows.Select(r => r.Posted.TemplateId));
        var hard = rows[0];
        Assert.Equal("commission.difficulty.high.name", hard.Difficulty);
        Assert.Equal("commission.hard_a.objective", hard.Objective);
        Assert.Equal(["6h", "40e", "dep:40c", "2-4", "trait:commission.trait.plain.name", "3d"], hard.Details);
        Assert.Equal(["3h", "20e", "dep:0c", "2-4", "trait:commission.trait.plain.name", "1d"], rows[1].Details);
    }

    /// <summary>押金照钱的写法写成金币、银币、铜币：12345 铜是 1 金 23 银 45 铜。</summary>
    [Fact]
    public void 押金写成金币银币铜币()
    {
        var high = TestCommissions.Config.Difficulties[1] with { DepositCopper = 12345 };
        var config = TestCommissions.Config with { Difficulties = [TestCommissions.Config.Difficulties[0], high] };
        var content = CommissionContent.Build(TestCommissions.Content.Templates, config);
        var world = World(40, Posted(TestCommissions.HardA, Day));

        var row = Assert.Single(CommissionBoardPage.Rows(world, content, Fake));

        Assert.Contains("dep:1g+23s+45c", row.Details);
    }

    /// <summary>高那一档押金 40 铜，钱包里只有 15 铜：那一条接不了，写还差 25 铜；无门槛那一条照旧接得了。</summary>
    [Fact]
    public void 押金付不起的那一条写还差多少()
    {
        var world = World(40, new Wallet(15), Posted(TestCommissions.HardA, Day), Posted(TestCommissions.Free, Day));

        var rows = CommissionBoardPage.Rows(world, TestCommissions.Content, Fake);

        Assert.False(rows[0].Acceptable);
        Assert.Equal("no:short:25c", rows[0].RefusalLine);
        Assert.True(rows[1].Acceptable);
    }

    [Fact]
    public void 无门槛那一条写无门槛_别的不写()
    {
        var world = World(40, Posted(TestCommissions.Free, Day), Posted(TestCommissions.HardB, Day));

        var rows = CommissionBoardPage.Rows(world, TestCommissions.Content, Fake);

        Assert.Equal("free", rows[0].Tag);
        Assert.Null(rows[1].Tag);
    }

    [Fact]
    public void 接不了的写原因_接得了的不写()
    {
        var world = World(0, Posted(TestCommissions.Free, Day), Posted(TestCommissions.HardA, Day));

        var rows = CommissionBoardPage.Rows(world, TestCommissions.Content, Fake);

        Assert.True(rows[0].Acceptable);
        Assert.Null(rows[0].RefusalLine);
        Assert.False(rows[1].Acceptable);
        Assert.Equal("no:need:commission.rank.d.name", rows[1].RefusalLine);
    }

    [Fact]
    public void 几个原因连成一句()
    {
        var world = World(0, Posted(TestCommissions.HardA, Day));
        world.RecordDeparture(TestCommissions.Trip());
        world.AdvanceHours(10);

        var row = Assert.Single(CommissionBoardPage.Rows(world, TestCommissions.Content, Fake));

        Assert.Equal("no:departed|need:commission.rank.d.name|back:22:30>22:00", row.RefusalLine);
    }

    [Fact]
    public void 支持几人最少与最多一样时只写一个数()
    {
        var exact = TestCommissions.Template("solo", TestCommissions.Low) with { MinParty = 3, MaxParty = 3 };
        var content = CommissionContent.Build(
            new Dictionary<string, CommissionTemplate> { ["solo"] = exact }, TestCommissions.Config);
        var world = World(0, Posted("solo", Day));

        var row = Assert.Single(CommissionBoardPage.Rows(world, content, Fake));

        Assert.Contains("=3", row.Details);
    }

    [Fact]
    public void 页顶写现在那一档冒险评级与现在几点()
    {
        var world = World(40);
        world.AdvanceHours(2);

        Assert.Equal("rating:commission.rank.d.name", CommissionBoardPage.RatingLine(world, TestCommissions.Content, Fake));
        Assert.Equal("now:8:30", CommissionBoardPage.NowLine(world, Fake));
        Assert.Empty(CommissionBoardPage.Rows(world, TestCommissions.Content, Fake));
        Assert.Equal("empty", CommissionBoardPage.EmptyLine(Fake));
    }

    /// <summary>
    /// 21:30 看高那一档 6 小时那一条：回来是 27:30，照钟面写成 3:30。再过 3 小时是 24:30，页顶也照钟面写成 0:30。
    /// 作息表上过了午夜照样往上数，那是记法，屏上照钟面写。
    /// </summary>
    [Fact]
    public void 过了午夜的时刻照钟面写()
    {
        var world = World(40, Posted(TestCommissions.HardA, Day));
        world.AdvanceHours(15);

        Assert.Equal("now:21:30", CommissionBoardPage.NowLine(world, Fake));
        Assert.Equal("no:back:3:30>22:00", Assert.Single(CommissionBoardPage.Rows(world, TestCommissions.Content, Fake)).RefusalLine);

        world.AdvanceHours(3);

        Assert.Equal("now:0:30", CommissionBoardPage.NowLine(world, Fake));
    }

    [Fact]
    public void 写这一页不动板上那几条()
    {
        var world = World(0, Posted(TestCommissions.Free, Day), Posted(TestCommissions.HardA, Day));
        var before = world.Commissions.Posted.ToList();

        CommissionBoardPage.Rows(world, TestCommissions.Content, Fake);

        Assert.Equal(before, world.Commissions.Posted);
    }

    /// <summary>
    /// 工程里的文本表：这一页要的每一句都在，每一种原因都填得进去，填出来没有缺文本的占位。
    /// 钱包是空的、评级在最低那一档、今天出过征、过了关门那一刻：要押金的那一条五种原因全占。
    /// </summary>
    [Fact]
    public void 工程里的文本表有这一页的每一句_占位个数对得上()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var content = ShippedCommissions.Content();
        var world = new WorldState(
            Day,
            PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
            TestBags.Empty(),
            CommissionBoard.Restore([.. content.Templates.Keys.Order(StringComparer.Ordinal).Select(id => new PostedCommission(id, Day, "ordinary"))]),
            AdventureRating.Start,
            TestCommissions.Seed,
            new Wallet(0),
            TestEconomy.NewDebt());
        world.RecordDeparture(TestCommissions.Trip());
        world.AdvanceHours(16);

        Assert.Empty(table.MissingKeys(CommissionBoardPage.TextKeys));
        Assert.Empty(table.MissingKeys(MoneyText.TextKeys));
        var rows = CommissionBoardPage.Rows(world, content, table);
        var lines = rows.SelectMany(r => new[] { r.Difficulty, r.Tag, r.Objective, r.RefusalLine }.Concat(r.Details)).OfType<string>()
            .Append(CommissionBoardPage.RatingLine(world, content, table))
            .Append(CommissionBoardPage.NowLine(world, table))
            .ToList();
        Assert.All(lines, line => Assert.DoesNotContain("{", line));
        Assert.Contains(rows, r => r.Refusals.Count == 5);
    }
}
