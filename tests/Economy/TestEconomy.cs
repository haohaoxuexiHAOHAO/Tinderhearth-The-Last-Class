using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>测试用的经济配置，与开新档时那个钱包、那份债。</summary>
/// <remarks>起始资金、本金与利率都是随手挑的数，不是数值：工程里那一份配置改了，不该让任何一条用例失败。</remarks>
internal static class TestEconomy
{
    public static readonly EconomyConfig Config = new()
    {
        StartCopper = 4321,
        DebtPrincipalCopper = 987654,
        DebtQuarterlyRate = 0.02,
        DebtFirstSeasonFree = true,
        RepayStepsCopper = [500, 20000],
        DebugGrantCopper = 5000,
    };

    /// <summary>开新档时那个钱包：装着起始资金。</summary>
    public static Wallet NewWallet() => new(Config.StartCopper);

    /// <summary>开新档时那份债：本金，还没有利息。</summary>
    public static Debt NewDebt() => new(Config.DebtPrincipalCopper, interestCopper: 0);
}
