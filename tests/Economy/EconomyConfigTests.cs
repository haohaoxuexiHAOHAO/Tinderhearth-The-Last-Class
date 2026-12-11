using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>经济那一份配置：工程里那一份读得进来，缺一格、钱数为负、利率为负、调试键给的钱不到 1 铜都被拒。</summary>
/// <remarks>工程里那一份只核读不读得进来、开局有没有钱与债，不核具体是多少：那几个数的家在设计仓 design/数值模型.md。</remarks>
public class EconomyConfigTests
{
    private static string ShippedText() =>
        File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "economy.json"));

    /// <summary>起始资金只够买第一批种子、债务本金已经记在账上（工作区根 desc/经营规则.md 的「开局」）：两样都不是零。</summary>
    [Fact]
    public void 工程里那一份配置读得进来_开局有钱也有债()
    {
        var config = EconomyConfig.Parse(ShippedText());

        Assert.True(config.StartCopper > 0);
        Assert.True(config.DebtPrincipalCopper > 0);
    }

    [Theory]
    [InlineData("startCopper")]
    [InlineData("debtPrincipalCopper")]
    [InlineData("debtQuarterlyRate")]
    [InlineData("debtFirstSeasonFree")]
    [InlineData("debugGrantCopper")]
    public void 配置缺一格载入被拒并点名那一格(string key)
    {
        var json = JsonNode.Parse(ShippedText())!.AsObject();
        Assert.True(json.Remove(key));

        var e = Assert.Throws<JsonException>(() => EconomyConfig.Parse(json.ToJsonString()));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 钱数为负与利率不是一个不为负的数都被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEconomy.Config with { StartCopper = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEconomy.Config with { DebtPrincipalCopper = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEconomy.Config with { DebtQuarterlyRate = -0.01 });
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEconomy.Config with { DebtQuarterlyRate = double.NaN });
    }

    /// <summary>调试键按一下总得多出一点钱：给 0 的话按下去看不出变化，而那不报错。</summary>
    [Fact]
    public void 调试键给的钱至少1铜()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEconomy.Config with { DebugGrantCopper = 0 });
        Assert.True(EconomyConfig.Parse(ShippedText()).DebugGrantCopper >= 1);
    }
}
