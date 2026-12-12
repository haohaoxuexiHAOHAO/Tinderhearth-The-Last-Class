using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 还债：还的先抵欠着的利息，再抵本金，钱只从主角的钱包出；钱不够只拒、写差多少，一个铜都不动；一档比还欠的多只还还欠的；
/// 能还多少还多少是钱包与还欠的取小的那个；还清了哪一种都还不了。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/特殊建筑.md 的「废旧训练场」，先抵利息再抵本金在设计仓 design/经济系统.md 的「债」一节。
/// 钱数都是测试用值。
/// </remarks>
public class RepayingTests
{
    private static WorldState World(int copper, Debt debt) => new(
        new GameDate(1, Season.Summer, 3),
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        new CommissionBoard(),
        AdventureRating.Start,
        TestCommissions.Seed,
        new Wallet(copper),
        debt);

    private static RepayChoice Step(int copper) => new RepayChoice.Step(copper);

    private static (int Principal, int Interest) DebtOf(WorldState world) => (world.Debt.PrincipalCopper, world.Debt.InterestCopper);

    [Fact]
    public void 还一笔先抵欠着的利息再抵本金_钱从主角的钱包出()
    {
        var world = World(1000, new Debt(5000, 300));

        var result = Repaying.Repay(world, Step(500));

        Assert.Equal(new RepayResult.Repaid(new DebtPayment(300, 200)), result);
        Assert.Equal(500, world.Wallet.Copper);
        Assert.Equal((4800, 0), DebtOf(world));
    }

    [Fact]
    public void 利息比这一笔多_只抵利息_本金不动()
    {
        var world = World(1000, new Debt(5000, 800));

        Assert.Equal(new RepayResult.Repaid(new DebtPayment(500, 0)), Repaying.Repay(world, Step(500)));
        Assert.Equal((5000, 300), DebtOf(world));
    }

    [Fact]
    public void 钱不够只拒_写差多少_钱与债一个铜都不动()
    {
        var world = World(400, new Debt(5000, 300));

        var result = Repaying.Repay(world, Step(500));

        Assert.Equal(new RepayResult.Refused(new RepayRefusal.ShortOfMoney(100)), result);
        Assert.Equal(400, world.Wallet.Copper);
        Assert.Equal((5000, 300), DebtOf(world));
    }

    /// <summary>还欠 200（本金 150、利息 50），选还 500 的那一档：只还 200，还清了，钱包里剩 800。</summary>
    [Fact]
    public void 一档比还欠的多_只还还欠的那么多_还清了()
    {
        var world = World(1000, new Debt(150, 50));

        var result = Repaying.Repay(world, Step(500));

        Assert.Equal(new RepayResult.Repaid(new DebtPayment(50, 150)), result);
        Assert.Equal(800, world.Wallet.Copper);
        Assert.True(world.Debt.IsPaidOff);
    }

    [Theory]
    [InlineData(700, 5000, 300, 700, 300, 400)]
    [InlineData(1000, 150, 50, 200, 50, 150)]
    public void 能还多少还多少_钱包与还欠的取小的那个(
        int copper, int principal, int interest, int amount, int interestPaid, int principalPaid)
    {
        var world = World(copper, new Debt(principal, interest));

        var quote = Repaying.QuoteOf(world.Wallet, world.Debt, new RepayChoice.All());
        var result = Repaying.Repay(world, new RepayChoice.All());

        Assert.Equal(amount, quote.AmountCopper);
        Assert.Equal(new RepayResult.Repaid(new DebtPayment(interestPaid, principalPaid)), result);
        Assert.Equal(copper - amount, world.Wallet.Copper);
    }

    [Fact]
    public void 能还多少还多少_钱包空着被拒()
    {
        var world = World(0, new Debt(5000, 0));

        Assert.Equal(new RepayResult.Refused(new RepayRefusal.EmptyWallet()), Repaying.Repay(world, new RepayChoice.All()));
        Assert.Equal((5000, 0), DebtOf(world));
    }

    [Fact]
    public void 还清了哪一种都还不了_钱包不动()
    {
        var world = World(1000, new Debt(0, 0));

        foreach (var choice in DebtPage.Choices(TestEconomy.Config))
        {
            Assert.Equal(new RepayResult.Refused(new RepayRefusal.PaidOff()), Repaying.Repay(world, choice));
        }

        Assert.Equal(1000, world.Wallet.Copper);
    }

    /// <summary>页上写的与按下去时做的是同一份：问之前算的怎么抵，就是还了之后真抵的。</summary>
    [Fact]
    public void 页上算的与按下去时做的是同一份()
    {
        var world = World(30000, new Debt(100000, 1234));
        var choice = Step(20000);

        var quote = Repaying.QuoteOf(world.Wallet, world.Debt, choice);
        var result = Assert.IsType<RepayResult.Repaid>(Repaying.Repay(world, choice));

        Assert.True(quote.CanRepay);
        Assert.Equal(quote.Payment, result.Payment);
        Assert.Equal(quote.AmountCopper, result.Payment.TotalCopper);
    }

    [Fact]
    public void 一档至少1铜()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RepayChoice.Step(0));
    }

    [Fact]
    public void 债自己_还得比还欠的多被拒_一点不动()
    {
        var debt = new Debt(100, 10);

        Assert.Throws<ArgumentOutOfRangeException>(() => debt.Repay(111));
        Assert.Throws<ArgumentOutOfRangeException>(() => debt.Repay(-1));
        Assert.Equal((100, 10), (debt.PrincipalCopper, debt.InterestCopper));

        Assert.Equal(new DebtPayment(10, 100), debt.Repay(110));
        Assert.True(debt.IsPaidOff);
    }

    /// <summary>利息单独记着，不并进本金：下一季照旧只按本金算。</summary>
    [Fact]
    public void 记利息不并进本金()
    {
        var debt = new Debt(100000, 0);

        debt.AddInterest(2000);

        Assert.Equal((100000, 2000), (debt.PrincipalCopper, debt.InterestCopper));
        Assert.Equal(2000, debt.InterestAt(0.02));
        Assert.Throws<ArgumentOutOfRangeException>(() => debt.AddInterest(-1));
    }

    /// <summary>每日结算在副本上跑、写档成功才换上去：副本还了债，原件一个铜都不少。</summary>
    [Fact]
    public void 改副本的债不碰原件()
    {
        var world = World(1000, new Debt(5000, 300));

        var copy = world.Clone();
        Repaying.Repay(copy, Step(500));

        Assert.Equal((5000, 300), DebtOf(world));
        Assert.Equal((4800, 0), DebtOf(copy));
    }

    [Fact]
    public void 还过一笔再写档读回_本金与欠着的利息都对得上()
    {
        var debt = new Debt(5000, 300);
        debt.Repay(500);
        debt.AddInterest(77);

        var back = WorldShards.ReadDebt(WorldShards.WriteDebt(debt));

        Assert.Equal((4800, 77), (back.PrincipalCopper, back.InterestCopper));
    }
}
