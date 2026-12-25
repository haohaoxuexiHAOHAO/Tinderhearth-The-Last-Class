using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Foundation;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>拿到东西那一份配置：拿到手那一刻掷不掷变异、掷中了是哪一种；几率没有默认值，不在范围里载入被拒。</summary>
public class LootConfigTests
{
    private static readonly LootConfig Half = new() { MutationChance = 0.5 };

    [Fact]
    public void 会变异的掷出的数小于几率_拿到的是变异出来的那一种()
    {
        Assert.Equal(TestBags.MutatedTurnip, Half.Gained(TestBags.Turnip, TestBags.Items, TestBattles.Rolls(0.49)));
    }

    [Fact]
    public void 会变异的掷出的数不小于几率_拿到的还是原来那一种()
    {
        Assert.Equal(TestBags.Turnip, Half.Gained(TestBags.Turnip, TestBags.Items, TestBattles.Rolls(0.5)));
    }

    /// <summary>不会变异的不掷：随机源一次都不碰，同一局面、同一串随机数，后面每一掷都对得上。</summary>
    [Fact]
    public void 不会变异的不掷()
    {
        Assert.Equal(TestBags.TurnipSeed, Half.Gained(TestBags.TurnipSeed, TestBags.Items, TestBattles.NoRolls));
        Assert.Equal(TestBags.MutatedTurnip, Half.Gained(TestBags.MutatedTurnip, TestBags.Items, TestBattles.NoRolls));
    }

    [Fact]
    public void 不在册的物品当场抛()
    {
        Assert.Throws<ArgumentException>(() => Half.Gained("no_such_item", TestBags.Items, TestBattles.NoRolls));
    }

    [Fact]
    public void 工程里那一份读得进来()
    {
        var config = LootConfig.Parse(File.ReadAllText(ShippedPath()));

        Assert.InRange(config.MutationChance, double.Epsilon, 1 - double.Epsilon);
    }

    [Fact]
    public void 缺几率那一格载入被拒并点名()
    {
        var json = JsonNode.Parse(File.ReadAllText(ShippedPath()))!.AsObject();
        Assert.True(json.Remove("mutationChance"));

        var e = Assert.Throws<JsonException>(() => LootConfig.Parse(json.ToJsonString()));

        Assert.Contains("mutationChance", e.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>为 0 就是拿到的从不变异，到了 1 就是会变异的一拿到就是变异的那一种：两头都不是「有几率」。</summary>
    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void 几率不在零与一之间被拒(double chance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootConfig { MutationChance = chance });
    }

    private static string ShippedPath() => Path.Combine(RepoFiles.Root(), "data", LootConfig.ContentPath);
}
