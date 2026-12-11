using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 主角的钱包与他欠的债：进钱、付钱，钱不够时一个铜都不扣、说得出差多少；开新档时钱包里是起始资金，债是本金。
/// </summary>
/// <remarks>规则在工作区根 desc/经营规则.md 的「开局」与「货币、钱包与债务」。钱数都是测试用值。</remarks>
public class WalletTests
{
    private static WorldState NewGame() =>
        TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

    [Fact]
    public void 进钱就多_付得起就少()
    {
        var wallet = new Wallet(100);

        wallet.Add(50);

        Assert.True(wallet.TrySpend(120));
        Assert.Equal(30, wallet.Copper);
    }

    [Fact]
    public void 钱不够时一个铜都不扣_说得出差多少()
    {
        var wallet = new Wallet(100);

        Assert.Equal(20, wallet.ShortfallOf(120));
        Assert.False(wallet.TrySpend(120));
        Assert.Equal(100, wallet.Copper);
    }

    [Fact]
    public void 正好付得起时差零_付完是零()
    {
        var wallet = new Wallet(100);

        Assert.Equal(0, wallet.ShortfallOf(100));
        Assert.True(wallet.TrySpend(100));
        Assert.Equal(0, wallet.Copper);
    }

    [Fact]
    public void 负的钱数被拒_钱包不变()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Wallet(-1));
        var wallet = new Wallet(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Add(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(-1));
        Assert.Equal(10, wallet.Copper);
    }

    [Fact]
    public void 进钱进到装不下时当场抛_不悄悄变成负的()
    {
        var wallet = new Wallet(int.MaxValue);

        Assert.Throws<OverflowException>(() => wallet.Add(1));
        Assert.Equal(int.MaxValue, wallet.Copper);
    }

    [Fact]
    public void 债的本金与利息都不为负_两样都是零才算还清()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Debt(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Debt(0, -1));

        Assert.Equal(15, new Debt(10, 5).TotalCopper);
        Assert.False(new Debt(0, 5).IsPaidOff);
        Assert.False(new Debt(5, 0).IsPaidOff);
        Assert.True(new Debt(0, 0).IsPaidOff);
    }

    [Fact]
    public void 开新档时钱包里是起始资金_债是本金还没有利息()
    {
        var world = NewGame();

        Assert.Equal(TestEconomy.Config.StartCopper, world.Wallet.Copper);
        Assert.Equal((TestEconomy.Config.DebtPrincipalCopper, 0), (world.Debt.PrincipalCopper, world.Debt.InterestCopper));
    }

    /// <summary>每日结算在副本上跑、写档成功才换上去：副本花了钱，原件一个铜都不少。</summary>
    [Fact]
    public void 改副本的钱包不碰原件()
    {
        var world = NewGame();

        var copy = world.Clone();
        Assert.True(copy.Wallet.TrySpend(1));

        Assert.Equal(TestEconomy.Config.StartCopper, world.Wallet.Copper);
        Assert.Equal(TestEconomy.Config.StartCopper - 1, copy.Wallet.Copper);
        Assert.NotSame(world.Debt, copy.Debt);
        Assert.Equal(world.Debt.PrincipalCopper, copy.Debt.PrincipalCopper);
    }
}
