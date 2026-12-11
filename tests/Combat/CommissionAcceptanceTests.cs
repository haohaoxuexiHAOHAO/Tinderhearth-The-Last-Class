using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 接得下那一道检查：酒馆关没关门、今天出过征没有、冒险评级够不够、押金付不付得起、回不回得到 22:00 以前；
/// 原因一样一条，全列出来，空的就是接得了。
/// </summary>
/// <remarks>
/// 查哪几样在设计仓 design/任务系统.md 的「接得下与出得去」一节。用的是测试那一份委托：低那一档 3 小时、无门槛、不收押金，
/// 高那一档 6 小时、冒险评级要到 d（40 点）、押金 40 铜。钱包不给就是开新档时那一个，付得起。
/// 醒来是 6:30、时刻只按整小时往后推，所以测试里的时刻都落在半点上。
/// </remarks>
public class CommissionAcceptanceTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);

    private static CommissionContent Content => TestCommissions.Content;

    private static PostedCommission Posted(string templateId) => new(templateId, Day, "plain");

    /// <summary>那一天 6:30 醒来的世界，冒险评级给定点数，主角的钱包给定或是开新档时那一个。</summary>
    private static WorldState World(int ratingPoints = 0, Wallet? wallet = null) => new(
        Day,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        new CommissionBoard(),
        new AdventureRating(ratingPoints),
        TestCommissions.Seed,
        wallet ?? TestEconomy.NewWallet(),
        TestEconomy.NewDebt());

    private static IReadOnlyList<AcceptRefusal> Refusals(string templateId, WorldState world) =>
        CommissionAcceptance.RefusalsFor(Posted(templateId), world, Content);

    [Fact]
    public void 早上评级够的那一条_接得了()
    {
        Assert.Empty(Refusals(TestCommissions.Free, World()));
        Assert.Empty(Refusals(TestCommissions.HardA, World(ratingPoints: 40)));
    }

    [Fact]
    public void 冒险评级不够_接不了并写明要哪一档()
    {
        var refusal = Assert.Single(Refusals(TestCommissions.HardA, World(ratingPoints: 39)));

        var low = Assert.IsType<AcceptRefusal.RatingTooLow>(refusal);
        Assert.Equal("d", low.Needed.Id);
    }

    /// <summary>无门槛那一条不看评级：开局在最低那一档，它照样接得了。</summary>
    [Fact]
    public void 无门槛那一条不看冒险评级()
    {
        var world = World(ratingPoints: 0);

        Assert.True(Content.IsNoThreshold(Content.Templates[TestCommissions.Free]));
        Assert.DoesNotContain(Refusals(TestCommissions.Free, world), r => r is AcceptRefusal.RatingTooLow);
    }

    /// <summary>高那一档押金 40 铜：钱包里不够就接不了，写明还差多少。</summary>
    [Theory]
    [InlineData(39, 1)]
    [InlineData(0, 40)]
    public void 押金付不起的那一条_接不了并写明差多少(int copper, int shortCopper)
    {
        var refusal = Assert.Single(Refusals(TestCommissions.HardA, World(ratingPoints: 40, new Wallet(copper))));

        var shortOf = Assert.IsType<AcceptRefusal.DepositShort>(refusal);
        Assert.Equal(shortCopper, shortOf.ShortCopper);
    }

    [Fact]
    public void 钱正好够付押金_接得了()
    {
        Assert.Empty(Refusals(TestCommissions.HardA, World(ratingPoints: 40, new Wallet(40))));
    }

    /// <summary>无门槛那一条不收押金：钱包空了也接得了，它是手里没钱时一定接得了的那一条。</summary>
    [Fact]
    public void 无门槛那一条不收押金_钱包空了也接得了()
    {
        Assert.Equal(0, Content.DepositOf(Content.Templates[TestCommissions.Free]));
        Assert.Empty(Refusals(TestCommissions.Free, World(wallet: new Wallet(0))));
    }

    /// <summary>16:30 接 6 小时那一条是 22:30 回来，晚了；3 小时那一条 19:30 回来，赶得上。</summary>
    [Fact]
    public void 回不到二十二点以前的那一条_接不了并写明几点回来()
    {
        var world = World(ratingPoints: 40);
        world.AdvanceHours(10);

        var late = Assert.IsType<AcceptRefusal.BackTooLate>(Assert.Single(Refusals(TestCommissions.HardA, world)));
        Assert.Equal(ClockTime.At(22, 30), late.BackAt);
        Assert.Equal(ClockTime.At(22, 0), late.Latest);
        Assert.Empty(Refusals(TestCommissions.Free, world));
    }

    /// <summary>15:30 接 6 小时那一条，21:30 回来，赶得上。</summary>
    [Fact]
    public void 回来的时刻在二十二点以前_接得了()
    {
        var world = World(ratingPoints: 40);
        world.AdvanceHours(9);

        Assert.Empty(Refusals(TestCommissions.HardA, world));
    }

    [Fact]
    public void 今天出过征_哪一条都接不了_第二天又接得了()
    {
        var world = World(ratingPoints: 40);
        world.RecordDeparture(TestCommissions.Trip());

        Assert.IsType<AcceptRefusal.DepartedToday>(Assert.Single(Refusals(TestCommissions.Free, world)));
        Assert.IsType<AcceptRefusal.DepartedToday>(Assert.Single(Refusals(TestCommissions.HardA, world)));

        world.AdvanceDate();
        Assert.Empty(Refusals(TestCommissions.Free, world));
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(16, true)]
    public void 二十二点以后酒馆关门_接不了(int hoursLater, bool closed)
    {
        var world = World();
        world.AdvanceHours(hoursLater);

        Assert.Equal(closed, Refusals(TestCommissions.Free, world).OfType<AcceptRefusal.TavernClosed>().Any());
    }

    /// <summary>几样都不行时一样一条，照表里的先后：关门、出过征、评级、押金、回来太晚。</summary>
    [Fact]
    public void 几个原因一起列出来_照表里的先后()
    {
        var world = World(ratingPoints: 0, new Wallet(0));
        world.RecordDeparture(TestCommissions.Trip());
        world.AdvanceHours(16);

        var refusals = Refusals(TestCommissions.HardA, world);

        Assert.Collection(
            refusals,
            r => Assert.IsType<AcceptRefusal.TavernClosed>(r),
            r => Assert.IsType<AcceptRefusal.DepartedToday>(r),
            r => Assert.IsType<AcceptRefusal.RatingTooLow>(r),
            r => Assert.IsType<AcceptRefusal.DepositShort>(r),
            r => Assert.IsType<AcceptRefusal.BackTooLate>(r));
    }

    /// <summary>检查只读：板、时刻、今天出没出过征与钱包都不动，押金在出发那一刻才付。</summary>
    [Fact]
    public void 检查不动板与世界()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        var before = world.Commissions.Posted.ToList();
        var copper = world.Wallet.Copper;

        foreach (var posted in world.Commissions.Posted)
        {
            CommissionAcceptance.RefusalsFor(posted, world, Content);
        }

        Assert.Equal(before, world.Commissions.Posted);
        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.False(world.DepartedToday);
        Assert.Equal(copper, world.Wallet.Copper);
    }

    /// <summary>工程里那一份：简单那一档要到 D，轻松那一档谁都接得了。</summary>
    [Fact]
    public void 工程里那一份_简单那一档要到D()
    {
        var shipped = ShippedCommissions.Content();

        Assert.Equal("d", shipped.Config.RankNeededFor("easy").Id);
        Assert.Equal("e", shipped.Config.RankNeededFor("relaxed").Id);
    }
}
