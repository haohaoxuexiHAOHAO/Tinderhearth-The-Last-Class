using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>每个人练到了哪：没记过的人照角色定义上开局那一份，拿了经验、分了点才记下；复制出来的与原件互不影响。</summary>
/// <remarks>升级那一份配置用讨伐测试那一份（<see cref="TestBattles.Growth"/>）：最高 5 级、每一级 100 经验。</remarks>
public class PartyGrowthTests
{
    private static readonly GrowthConfig Config = TestBattles.Growth;

    private static readonly CharacterDefinition A = TestCharacters.Definition("a", constitution: 5);

    /// <summary>开局就是 3 级的一个。</summary>
    private static readonly CharacterDefinition B = TestCharacters.Definition("b", constitution: 5) with { Level = 3 };

    [Fact]
    public void 没记过的人照角色定义上开局那一份()
    {
        var growth = new PartyGrowth();

        Assert.Equal(CharacterGrowth.Start(B), growth.Of(B));
        Assert.Equal(3, growth.Of(B).Level);
        Assert.Empty(growth.Recorded);
    }

    [Fact]
    public void 拿了经验就记下_照标识排()
    {
        var growth = new PartyGrowth();

        var gainOfB = growth.Gain(B, 150, Config);
        growth.Gain(A, 30, Config);

        Assert.Equal(1, gainOfB.LevelsGained);
        Assert.Equal(gainOfB.After, growth.Of(B));
        Assert.Equal((1, 30), (growth.Of(A).Level, growth.Of(A).Experience));
        Assert.Equal(["a", "b"], growth.Recorded.Select(row => row.CharacterId));
    }

    [Fact]
    public void 分的点记在那个人身上()
    {
        var growth = new PartyGrowth();
        growth.Gain(A, 100, Config);

        growth.Allocate(A, AttributeKind.Constitution, 2, Config);

        Assert.Equal(0, growth.Of(A).UnspentAttributePoints);
        Assert.Equal(7, growth.Of(A).AttributesOn(A).Constitution);
    }

    [Fact]
    public void 分不进去当场抛_什么都不记()
    {
        var growth = new PartyGrowth();

        Assert.Throws<InvalidOperationException>(() => growth.Allocate(A, AttributeKind.Strength, 1, Config));
        Assert.Empty(growth.Recorded);
    }

    [Fact]
    public void 复制出来的与原件互不影响()
    {
        var growth = new PartyGrowth();
        growth.Gain(A, 50, Config);

        var copy = growth.Clone();
        copy.Gain(A, 50, Config);
        copy.Gain(B, 10, Config);

        Assert.Equal((1, 50), (growth.Of(A).Level, growth.Of(A).Experience));
        Assert.Single(growth.Recorded);
        Assert.Equal(2, copy.Of(A).Level);
    }

    [Fact]
    public void 同一个人记了两行当场抛()
    {
        var row = CharacterGrowth.Start(A);

        Assert.Throws<ArgumentException>(() => PartyGrowth.Restore([("a", row), ("a", row)]));
    }
}
