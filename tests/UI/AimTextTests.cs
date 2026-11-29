using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>瞄准时写的那一行：命中几率写整数百分比、伤害写不暴击时的数。</summary>
public class AimTextTests
{
    [Fact]
    public void 写命中几率与不暴击时的伤害()
    {
        Assert.Equal("80% 30", AimText.For(new StrikeOdds(HitChance: 0.8, CriticalChance: 0.25, Damage: 30, CriticalDamage: 45)));
    }

    [Theory]
    [InlineData(0.05, 5)]
    [InlineData(0.95, 95)]
    [InlineData(0.955, 96)]
    [InlineData(0.8049, 80)]
    [InlineData(0.7999999999, 80)]
    public void 几率四舍五入成整数百分比(double chance, int expected)
    {
        Assert.Equal(expected, AimText.Percent(chance));
    }
}
