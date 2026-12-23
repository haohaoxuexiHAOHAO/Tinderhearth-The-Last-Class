using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>
/// 一个人拿经验、升级、分属性点，规则在工作区根 desc/角色面板.md 的「等级与点数」与「四项属性」：每升 1 级给属性点、
/// 升到整数倍那一级给战斗天赋点，一笔经验够升几级就升几级，到最高一级不再记经验；分点不能超过手上有的，也不能让一项超过上限。
/// </summary>
/// <remarks>升级那一份配置是测试用值：最高 5 级，每一级要的经验各不一样，看得出一笔够升几级。</remarks>
public class CharacterGrowthTests
{
    private static readonly GrowthConfig Config = new()
    {
        MaxLevel = 5,
        ExperienceToNext = [100, 200, 300, 400],
        AttributePointsPerLevel = 2,
        CombatTalentPointEveryLevels = 2,
        AttributeMax = 20,
        KillExperienceByLevelsAbove = [1],
        StayHomeShare = 0.5,
    };

    /// <summary>四项都是 5 点的一个学生，开局 1 级。</summary>
    private static readonly CharacterDefinition Student = TestCharacters.Definition("a", constitution: 5) with
    {
        Attributes = new CharacterAttributes { Strength = 5, Agility = 5, Constitution = 5, Intellect = 5 },
    };

    private static CharacterGrowth Fresh => CharacterGrowth.Start(Student);

    [Fact]
    public void 开局是角色定义上写的那一级_经验与点数都从0起()
    {
        var start = CharacterGrowth.Start(Student with { Level = 3 });

        Assert.Equal((3, 0, 0, 0), (start.Level, start.Experience, start.UnspentAttributePoints, start.UnspentCombatTalentPoints));
        Assert.Equal(CharacterAttributes.Zero, start.Allocated);
        Assert.Equal(Student.Attributes, start.AttributesOn(Student));
    }

    [Fact]
    public void 不够升级的经验攒着()
    {
        var gain = Fresh.Gain(99, Config);

        Assert.Equal((1, 99, 0, 0), (gain.After.Level, gain.After.Experience, gain.LevelsGained, gain.After.UnspentAttributePoints));
        Assert.Equal(1, gain.After.ExperienceToNextLevel(Config));
    }

    [Fact]
    public void 够了就升一级给属性点_升到整数倍那一级再给战斗天赋点_多出来的接着攒()
    {
        var gain = Fresh.Gain(130, Config);

        Assert.Equal((2, 30), (gain.After.Level, gain.After.Experience));
        Assert.Equal((1, 2, 1), (gain.LevelsGained, gain.AttributePointsGained, gain.CombatTalentPointsGained));
        Assert.Equal((2, 1), (gain.After.UnspentAttributePoints, gain.After.UnspentCombatTalentPoints));
        Assert.Equal(170, gain.After.ExperienceToNextLevel(Config));
    }

    /// <summary>650 点：100 升到 2 级、200 升到 3 级、300 升到 4 级，剩 50 不够 400，停在 4 级；2 级与 4 级各给 1 点战斗天赋点。</summary>
    [Fact]
    public void 一笔经验够升好几级就照升了几级算()
    {
        var gain = Fresh.Gain(650, Config);

        Assert.Equal((4, 50), (gain.After.Level, gain.After.Experience));
        Assert.Equal((3, 6, 2), (gain.LevelsGained, gain.AttributePointsGained, gain.CombatTalentPointsGained));
    }

    [Fact]
    public void 点数攒着_没分的接着往上加()
    {
        var twice = Fresh.Gain(100, Config).After.Gain(200, Config).After;

        Assert.Equal((3, 4, 1), (twice.Level, twice.UnspentAttributePoints, twice.UnspentCombatTalentPoints));
    }

    [Fact]
    public void 到最高一级经验不再记_再拿也不变()
    {
        var top = Fresh.Gain(10_000, Config);
        var again = top.After.Gain(500, Config);

        Assert.Equal((5, 0), (top.After.Level, top.After.Experience));
        Assert.Equal((4, 8, 2), (top.LevelsGained, top.AttributePointsGained, top.CombatTalentPointsGained));
        Assert.Null(top.After.ExperienceToNextLevel(Config));
        Assert.Equal(top.After, again.After);
        Assert.Equal((0, 0, 0), (again.LevelsGained, again.AttributePointsGained, again.CombatTalentPointsGained));
    }

    [Fact]
    public void 拿负数经验当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Fresh.Gain(-1, Config));
    }

    [Fact]
    public void 分点从没分的里扣_加在那一项上()
    {
        var leveled = Fresh.Gain(100, Config).After;

        var after = leveled.Allocate(AttributeKind.Constitution, 2, Student, Config);

        Assert.Equal(0, after.UnspentAttributePoints);
        Assert.Equal(CharacterAttributes.Zero with { Constitution = 2 }, after.Allocated);
        Assert.Equal(7, after.AttributesOn(Student).Constitution);
        Assert.Equal(5, after.AttributesOn(Student).Strength);
    }

    [Theory]
    [InlineData(0, AllocationRefusal.NotPositive)]
    [InlineData(-1, AllocationRefusal.NotPositive)]
    [InlineData(3, AllocationRefusal.NotEnoughPoints)]
    public void 分零点_负数或者比手上的多_分不进去(int points, AllocationRefusal expected)
    {
        var leveled = Fresh.Gain(100, Config).After;

        Assert.Equal(expected, leveled.RefusalToAllocate(AttributeKind.Strength, points, Student, Config));
        Assert.Throws<InvalidOperationException>(() => leveled.Allocate(AttributeKind.Strength, points, Student, Config));
    }

    /// <summary>上限算的是角色定义上开局那 5 点加上分进去的：分到正好 20 行，再多 1 点不行。</summary>
    [Fact]
    public void 分进去之后超过上限的分不进去_正好到上限的行()
    {
        var rich = Fresh with { UnspentAttributePoints = 16 };

        Assert.Null(rich.RefusalToAllocate(AttributeKind.Agility, 15, Student, Config));
        Assert.Equal(AllocationRefusal.OverMax, rich.RefusalToAllocate(AttributeKind.Agility, 16, Student, Config));
        var full = rich.Allocate(AttributeKind.Agility, 15, Student, Config);
        Assert.Equal(20, full.AttributesOn(Student).Agility);
        Assert.Equal(AllocationRefusal.OverMax, full.RefusalToAllocate(AttributeKind.Agility, 1, Student, Config));
        Assert.Null(full.RefusalToAllocate(AttributeKind.Intellect, 1, Student, Config));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, -1, 0, 0)]
    [InlineData(1, 0, -1, 0)]
    [InlineData(1, 0, 0, -1)]
    public void 等级低于1或者经验与点数为负_建不出来(int level, int experience, int attributePoints, int talentPoints)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CharacterGrowth
        {
            Level = level,
            Experience = experience,
            UnspentAttributePoints = attributePoints,
            Allocated = CharacterAttributes.Zero,
            UnspentCombatTalentPoints = talentPoints,
        });
    }
}
