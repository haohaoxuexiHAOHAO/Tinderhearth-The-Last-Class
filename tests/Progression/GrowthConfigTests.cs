using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>升级那一份配置：每一级要攒多少经验照表取，最高一级没有下一级；哪一格不对，载入时一次全报。</summary>
/// <remarks>工程里那一份照不照 desc 由 <c>CombatConfigTests</c> 核，这里用测试用值。</remarks>
public class GrowthConfigTests
{
    private static readonly GrowthConfig Config = new()
    {
        MaxLevel = 4,
        ExperienceToNext = [100, 200, 300],
        AttributePointsPerLevel = 2,
        CombatTalentPointEveryLevels = 2,
        AttributeMax = 20,
    };

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 200)]
    [InlineData(3, 300)]
    public void 从哪一级升到下一级照表里那一个数(int level, int expected)
    {
        Assert.Equal(expected, Config.ExperienceToNextFrom(level));
    }

    [Fact]
    public void 最高一级没有下一级()
    {
        Assert.Null(Config.ExperienceToNextFrom(Config.MaxLevel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void 问不存在的那一级当场报错(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Config.ExperienceToNextFrom(level));
    }

    [Fact]
    public void 升到整数倍那一级才给战斗天赋点()
    {
        Assert.Equal([false, true, false, true], Enumerable.Range(1, 4).Select(Config.GivesCombatTalentPointAt));
    }

    [Fact]
    public void 写对的原样返回()
    {
        Assert.Same(Config, Config.Checked());
    }

    [Fact]
    public void 哪一格不对一次全报_点名那一格()
    {
        var wrong = Config with
        {
            ExperienceToNext = [100, 0],
            AttributePointsPerLevel = -1,
            CombatTalentPointEveryLevels = 0,
            AttributeMax = 0,
        };

        var e = Assert.Throws<InvalidDataException>(() => wrong.Checked());

        Assert.Contains("5 处", e.Message, StringComparison.Ordinal);
        Assert.Contains("experienceToNext 要写 3 个数", e.Message, StringComparison.Ordinal);
        Assert.Contains("experienceToNext 第 2 个（从 2 级升到 3 级）要大于 0", e.Message, StringComparison.Ordinal);
        Assert.Contains("attributePointsPerLevel 不能是负数", e.Message, StringComparison.Ordinal);
        Assert.Contains("combatTalentPointEveryLevels 至少是 1", e.Message, StringComparison.Ordinal);
        Assert.Contains("attributeMax 至少是 1", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 最高一级低于2被拒()
    {
        var e = Assert.Throws<InvalidDataException>(() => (Config with { MaxLevel = 1, ExperienceToNext = [] }).Checked());

        Assert.Contains("maxLevel 至少是 2", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 配置里的经验表是复制进来的_改原来那一串不动它()
    {
        int[] table = [100, 200, 300];
        var config = Config with { ExperienceToNext = table };

        table[0] = 1;

        Assert.Equal(100, config.ExperienceToNextFrom(1));
    }
}
