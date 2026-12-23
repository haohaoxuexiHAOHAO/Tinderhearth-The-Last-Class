using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Combat;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 测试用的世界：只关心地块、日期与背包的测试从这里拿一份，委托那几格照测试用的那一份委托内容填，钱包与债照测试用的那一份经济配置填。
/// </summary>
internal static class TestWorlds
{
    /// <summary>给定那一天、那片地与那个背包；委托板是空的，冒险评级在开局那一档，种子是测试用的那一个，钱包与债是开新档时那样。</summary>
    public static WorldState On(GameDate date, PlotGrid plots, Bag bag) =>
        new(date, plots, bag, commissions: new CommissionBoard(), rating: AdventureRating.Start, seed: TestCommissions.Seed,
            wallet: TestEconomy.NewWallet(), debt: TestEconomy.NewDebt());

    /// <summary>开新档：委托板照测试用的那一份委托内容补满，钱包与债照测试用的那一份经济配置。</summary>
    public static WorldState NewGame(PlotGrid plots, Bag bag) =>
        WorldState.NewGame(plots, bag, TestCommissions.Content, TestEconomy.Config, TestCommissions.Seed, TestCommissions.Students);
}
