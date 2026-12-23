using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>
/// 属性子页上还没确认的那几点：一次加一点，加的总数不超过还没分的点，加完那一项不超过上限；确认时一次全分进去，分不进去一点都不记。
/// </summary>
/// <remarks>升级那一份配置用讨伐测试那一份（<see cref="TestBattles.Growth"/>）：每项最多 20 点。学生四项都是 5 点。</remarks>
public class AllocationDraftTests
{
    private static readonly GrowthConfig Config = TestBattles.Growth;

    private static readonly CharacterDefinition Student = TestCharacters.Definition("a", constitution: 5) with
    {
        Attributes = new CharacterAttributes { Strength = 5, Agility = 5, Constitution = 5, Intellect = 5 },
    };

    /// <summary>还剩 <paramref name="unspent"/> 点没分的那个学生。</summary>
    private static CharacterGrowth WithPoints(int unspent) => CharacterGrowth.Start(Student) with { UnspentAttributePoints = unspent };

    [Fact]
    public void 一次加一点_照四项属性的先后记下加了哪几项()
    {
        var draft = new AllocationDraft();
        var growth = WithPoints(3);

        Assert.True(draft.TryAdd(AttributeKind.Constitution, growth, Student, Config));
        Assert.True(draft.TryAdd(AttributeKind.Strength, growth, Student, Config));
        Assert.True(draft.TryAdd(AttributeKind.Constitution, growth, Student, Config));

        Assert.Equal(3, draft.Total);
        Assert.Equal([(AttributeKind.Strength, 1), (AttributeKind.Constitution, 2)], draft.Parts);
        Assert.Equal(2, draft.Of(AttributeKind.Constitution));
    }

    [Fact]
    public void 加的总数到了还没分的点数就加不了_那一下什么都不动()
    {
        var draft = new AllocationDraft();
        var growth = WithPoints(2);
        draft.TryAdd(AttributeKind.Strength, growth, Student, Config);
        draft.TryAdd(AttributeKind.Agility, growth, Student, Config);

        Assert.Equal(AllocationRefusal.NotEnoughPoints, draft.RefusalToAdd(AttributeKind.Intellect, growth, Student, Config));
        Assert.False(draft.TryAdd(AttributeKind.Intellect, growth, Student, Config));
        Assert.Equal(2, draft.Total);
    }

    /// <summary>开局 5 点、每项最多 20：加到 20 那一点还行，再加一点就到不了；别的项照旧加得了。</summary>
    [Fact]
    public void 那一项加到上限就加不了_别的项照旧加得了()
    {
        var draft = new AllocationDraft();
        var growth = WithPoints(30);
        for (var i = 0; i < 15; i++)
        {
            Assert.True(draft.TryAdd(AttributeKind.Agility, growth, Student, Config));
        }

        Assert.Equal(AllocationRefusal.OverMax, draft.RefusalToAdd(AttributeKind.Agility, growth, Student, Config));
        Assert.Null(draft.RefusalToAdd(AttributeKind.Intellect, growth, Student, Config));
    }

    [Fact]
    public void 一点没分的点都没有时什么都加不了()
    {
        Assert.Equal(
            AllocationRefusal.NotEnoughPoints,
            new AllocationDraft().RefusalToAdd(AttributeKind.Strength, CharacterGrowth.Start(Student), Student, Config));
    }

    [Fact]
    public void 清掉之后一点都没加()
    {
        var draft = new AllocationDraft();
        draft.TryAdd(AttributeKind.Strength, WithPoints(1), Student, Config);

        draft.Clear();

        Assert.True(draft.IsEmpty);
        Assert.Empty(draft.Parts);
    }

    /// <summary>确认那一下一次全分进去：点数从没分的里扣，两项各加上去。</summary>
    [Fact]
    public void 确认时一次全分进去()
    {
        var party = new PartyGrowth();
        party.Gain(Student, 100, Config);

        party.Allocate(Student, [(AttributeKind.Strength, 1), (AttributeKind.Constitution, 1)], Config);

        var after = party.Of(Student);
        Assert.Equal(0, after.UnspentAttributePoints);
        Assert.Equal((6, 6), (after.AttributesOn(Student).Strength, after.AttributesOn(Student).Constitution));
    }

    /// <summary>第二项分不进去（点不够）：当场抛，第一项也不记，还是确认之前的样子。</summary>
    [Fact]
    public void 确认时哪一项分不进去就一点都不记()
    {
        var party = new PartyGrowth();
        party.Gain(Student, 100, Config);
        var before = party.Of(Student);

        Assert.Throws<InvalidOperationException>(
            () => party.Allocate(Student, [(AttributeKind.Strength, 1), (AttributeKind.Agility, 2)], Config));

        Assert.Equal(before, party.Of(Student));
    }
}
