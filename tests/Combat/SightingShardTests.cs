using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>见过哪一种敌人放过哪个技能：记一次就一直在，存进去读出来一样，读不出来的一次全报、点名第几行。</summary>
/// <remarks>
/// 这几样错了都不报错：同一种敌人换一场又画回未知那一张，玩家以为见过的白见了；照不在册的标识读回来，面板上要写的名字找不到。
/// </remarks>
public class SightingShardTests
{
    private static readonly string Bow = TestCommissions.Bow.Id;
    private static readonly string Basic = TestBattles.BasicAttack.Id;

    [Fact]
    public void 头一回见才算新的_见过的照旧在()
    {
        var seen = new SkillSightings();

        Assert.True(seen.Saw("a", Bow));
        Assert.False(seen.Saw("a", Bow));
        Assert.True(seen.HasSeen("a", Bow));
        Assert.False(seen.HasSeen("b", Bow));
        Assert.False(seen.HasSeen("a", Basic));
    }

    [Fact]
    public void 复制出来的与原件互不影响()
    {
        var seen = SkillSightings.Restore([("a", Bow)]);
        var copy = seen.Clone();

        copy.Saw("b", Basic);

        Assert.False(seen.HasSeen("b", Basic));
        Assert.True(copy.HasSeen("a", Bow));
    }

    [Fact]
    public void 存进去读出来一样_照角色再照技能排()
    {
        var seen = SkillSightings.Restore([("b", Bow), ("a", Bow), ("a", Basic)]);

        var back = SightingShard.Read(SightingShard.Write(seen), TestCommissions.Combat);

        Assert.Equal(seen.Pairs, back.Pairs);
        Assert.Equal(3, back.Pairs.Count);
        Assert.Equal(
            back.Pairs.OrderBy(p => p.CharacterId, StringComparer.Ordinal).ThenBy(p => p.SkillId, StringComparer.Ordinal),
            back.Pairs);
        Assert.Equal(SightingShard.Keys.Order(), SightingShard.Write(seen).Select(p => p.Key).Order());
    }

    [Fact]
    public void 什么都没见过时写出来是两串空的()
    {
        var shard = SightingShard.Write(new SkillSightings());

        Assert.Empty(SightingShard.Read(shard, TestCommissions.Combat).Pairs);
    }

    [Fact]
    public void 不在册的人与技能和记了两遍的一次全报_点名第几行()
    {
        var shard = new JsonObject
        {
            ["characterId"] = new JsonArray("nobody", "a", "a", "a"),
            ["skillId"] = new JsonArray(Bow, "no_such_skill", Bow, Bow),
        };

        var e = Assert.Throws<InvalidDataException>(() => SightingShard.Read(shard, TestCommissions.Combat));

        Assert.Contains("3 处", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 1 行的角色「nobody」不在册", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 2 行", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 4 行又记了一遍", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 两串不一样长就读不出来()
    {
        var shard = new JsonObject
        {
            ["characterId"] = new JsonArray("a", "b"),
            ["skillId"] = new JsonArray(Bow),
        };

        Assert.Throws<InvalidDataException>(() => SightingShard.Read(shard, TestCommissions.Combat));
    }

    [Fact]
    public void 主角也是在册的人()
    {
        var seen = SkillSightings.Restore([(CharacterDefinition.ProtagonistId, Basic)]);

        Assert.Single(SightingShard.Read(SightingShard.Write(seen), TestCommissions.Combat).Pairs);
    }
}
