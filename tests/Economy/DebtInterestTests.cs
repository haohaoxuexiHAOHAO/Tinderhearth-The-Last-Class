using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 债的利息：换季那一晚，每日结算的「债务计息」那一步记一次，按那一刻还欠的本金算刚过去那一季；第一季不记；
/// 利息单独记着、不生利息；不足 1 铜的舍掉；还清了不再记；记了多少进那一夜的摘要。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「废旧训练场」，单利与先后在设计仓 design/经济系统.md 的「债」一节。
/// 测试那一份季利率是 0.02、第一季免息；本金都是测试用值。开局那一天是第一年春季第一天，春季就是第一季。
/// </remarks>
public class DebtInterestTests
{
    private const int FallowDays = 7;

    private static readonly GameDate SpringEnd = new(1, Season.Spring, Calendar.DaysPerSeason);
    private static readonly GameDate SummerEnd = new(1, Season.Summer, Calendar.DaysPerSeason);
    private static readonly GameDate WinterEnd = new(1, Season.Winter, Calendar.DaysPerSeason);

    private static CurrentWorld World(GameDate date, Debt debt, int copper = 0) => new(new WorldState(
        date,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        new CommissionBoard(),
        AdventureRating.Start,
        TestCommissions.Seed,
        new Wallet(copper),
        debt));

    /// <summary>睡一觉：走每日结算那唯一的入口，交回这一夜的摘要。</summary>
    private static SettlementSummary Sleep(CurrentWorld world, EconomyConfig? economy = null)
    {
        var outcome = StandardSettlement
            .Create(new Dictionary<string, CropDefinition>(), TestCommissions.Content, TestCommissions.Students, economy ?? TestEconomy.Config,
                TestEnergy.Config, FallowDays, () => false, _ => { }, _ => { })
            .EndDay(world, DayEndSource.Sleep);
        Assert.True(outcome.Advanced, outcome.Reason);
        return outcome.Summary!;
    }

    private static (int Principal, int Interest) DebtOf(CurrentWorld world) =>
        (world.State.Debt.PrincipalCopper, world.State.Debt.InterestCopper);

    [Fact]
    public void 第一季免息_春季最后那一晚不记()
    {
        var world = World(SpringEnd, new Debt(987654, 0));

        var summary = Sleep(world);

        Assert.Equal(new GameDate(1, Season.Summer, 1), world.State.Date);
        Assert.Equal((987654, 0), DebtOf(world));
        Assert.Equal(0, summary.InterestCopper);
    }

    /// <summary>987654 × 0.02 = 19753.08：不足 1 铜的舍掉，记 19753。</summary>
    [Fact]
    public void 第二季末那一晚记一次_按那一刻还欠的本金乘季利率()
    {
        var world = World(SummerEnd, new Debt(987654, 0));

        var summary = Sleep(world);

        Assert.Equal((987654, 19753), DebtOf(world));
        Assert.Equal(19753, summary.InterestCopper);
    }

    [Fact]
    public void 不换季的那一夜一个铜都不记()
    {
        var world = World(new GameDate(1, Season.Summer, 12), new Debt(987654, 0));

        var summary = Sleep(world);

        Assert.Equal((987654, 0), DebtOf(world));
        Assert.Equal(0, summary.InterestCopper);
    }

    /// <summary>已经欠着 2000 的利息：这一季照旧只按本金 100000 算，再记 2000，不是 2040。</summary>
    [Fact]
    public void 利息单独记着不生利息()
    {
        var world = World(SummerEnd, new Debt(100000, 2000));

        Sleep(world);

        Assert.Equal((100000, 4000), DebtOf(world));
    }

    /// <summary>季末之前还了 20000 的本金：那一晚按还过之后的 80000 算，记 1600。</summary>
    [Fact]
    public void 季末之前还了一笔_按还过之后的本金算()
    {
        var world = World(SummerEnd, new Debt(100000, 0), copper: 50000);
        Assert.IsType<RepayResult.Repaid>(Repaying.Repay(world.State, new RepayChoice.Step(20000)));

        Sleep(world);

        Assert.Equal((80000, 1600), DebtOf(world));
    }

    [Fact]
    public void 还清了不再记利息()
    {
        var world = World(SummerEnd, new Debt(0, 0));

        var summary = Sleep(world);

        Assert.True(world.State.Debt.IsPaidOff);
        Assert.Equal(0, summary.InterestCopper);
    }

    [Fact]
    public void 配置写了第一季也计息_春季最后那一晚照记()
    {
        var world = World(SpringEnd, new Debt(100000, 0));

        Sleep(world, TestEconomy.Config with { DebtFirstSeasonFree = false });

        Assert.Equal((100000, 2000), DebtOf(world));
    }

    /// <summary>冬季最后那一晚换年也是换季；第二年的春季不是第一季，它的季末照记。</summary>
    [Fact]
    public void 换年那一晚照记_第二年的春季不算第一季()
    {
        var world = World(WinterEnd, new Debt(100000, 0));

        Sleep(world);

        Assert.Equal(new GameDate(2, Season.Spring, 1), world.State.Date);
        Assert.Equal((100000, 2000), DebtOf(world));
        Assert.False(DebtInterest.IsFreeSeason(world.State.Date, TestEconomy.Config));
        Assert.True(DebtInterest.IsFreeSeason(Calendar.StartDate, TestEconomy.Config));
    }

    /// <summary>页上写的「这一季末会记多少」与那一晚记的是同一个数：夏季第 25 天看一眼，睡到季末那一晚再比。</summary>
    [Fact]
    public void 页上算的这一季末会记多少与那一晚记的是同一个数()
    {
        var world = World(new GameDate(1, Season.Summer, 25), new Debt(987654, 0));
        var due = DebtInterest.AtSeasonEnd(world.State.Debt, world.State.Date, TestEconomy.Config);

        while (world.State.Date.Season == Season.Summer)
        {
            Sleep(world);
        }

        Assert.Equal(due, world.State.Debt.InterestCopper);
        Assert.Equal(0, DebtInterest.AtSeasonEnd(world.State.Debt, SpringEnd, TestEconomy.Config));
    }

    /// <summary>不足 1 铜的舍掉；利率在二进制里存不准，本该是整数的那一笔不少 1 铜。</summary>
    [Theory]
    [InlineData(2000000, 0.015, 30000)]
    [InlineData(1999999, 0.015, 29999)]
    [InlineData(200, 0.015, 3)]
    [InlineData(66, 0.015, 0)]
    [InlineData(987654, 0.02, 19753)]
    [InlineData(300, 0.07, 21)]
    [InlineData(100, 0.29, 29)]
    [InlineData(100000, 0, 0)]
    public void 一季的利息只按本金算_不足1铜的舍掉(int principal, double rate, int expected)
    {
        Assert.Equal(expected, new Debt(principal, 999).InterestAt(rate));
    }

    [Fact]
    public void 季利率不是一个不为负的数被拒()
    {
        var debt = new Debt(100, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => debt.InterestAt(-0.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => debt.InterestAt(double.NaN));
    }

    /// <summary>记利息那一下也在这一夜的事务里：写档失败，这一夜记的利息跟着作废，债还是睡前那样。</summary>
    [Fact]
    public void 写档失败这一夜的利息不记()
    {
        var world = World(SummerEnd, new Debt(987654, 0));

        var outcome = StandardSettlement
            .Create(new Dictionary<string, CropDefinition>(), TestCommissions.Content, TestCommissions.Students, TestEconomy.Config,
                TestEnergy.Config, FallowDays, () => false, _ => throw new IOException("存档写不进去"), _ => { })
            .EndDay(world, DayEndSource.Sleep);

        Assert.False(outcome.Advanced);
        Assert.Equal((987654, 0), DebtOf(world));
    }
}
