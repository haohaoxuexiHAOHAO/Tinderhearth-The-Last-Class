using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>每个人练到了哪那个分片：存进去读出来一样，读不出来的一次全报、点名第几行。</summary>
/// <remarks>
/// 这几样读进来都不会当场出错，只会悄悄算错：等级比最高一级还高、攒的经验够升级却没升，下一笔经验从哪算就乱了；
/// 分进去的点超过上限，面板上的数比规则许的还大。所以读的时候就拒。
/// 讨伐内容用 <see cref="TestCommissions.Combat"/>：主角与学生 a、b、c、d 四项属性 1、1、5、1，升级最高 5 级、每一级 100 经验、每项最多 20 点。
/// </remarks>
public class GrowthShardTests
{
    private static readonly CombatContent Combat = TestCommissions.Combat;

    private static CharacterGrowth Row(int level, int experience = 0, int unspent = 0, int strength = 0, int talents = 0) => new()
    {
        Level = level,
        Experience = experience,
        UnspentAttributePoints = unspent,
        Allocated = CharacterAttributes.Zero with { Strength = strength },
        UnspentCombatTalentPoints = talents,
    };

    [Fact]
    public void 存进去读出来一样_照角色标识排()
    {
        var growth = PartyGrowth.Restore(
            [("b", Row(3, experience: 40, unspent: 1, strength: 3, talents: 1)), (CharacterDefinition.ProtagonistId, Row(2, 10, 2)), ("a", Row(1, 99))]);

        var shard = GrowthShard.Write(growth);
        var back = GrowthShard.Read(shard, Combat);

        Assert.Equal(growth.Recorded, back.Recorded);
        Assert.Equal(back.Recorded.Select(r => r.CharacterId).Order(StringComparer.Ordinal), back.Recorded.Select(r => r.CharacterId));
        Assert.Equal(GrowthShard.Keys.Order(), shard.Select(p => p.Key).Order());
    }

    [Fact]
    public void 谁都没记时写出来每一串都是空的()
    {
        var shard = GrowthShard.Write(new PartyGrowth());

        Assert.All(GrowthShard.Keys, key => Assert.Empty(shard[key]!.AsArray()));
        Assert.Empty(GrowthShard.Read(shard, Combat).Recorded);
    }

    /// <summary>
    /// 第 1 行不在册；第 3 行又记了 a；第 4 行 6 级；第 5 行 1 级攒了 100，够升了；第 6 行力量分了 20，加上开局 1 点超过 20；
    /// 第 7 行最高一级还记着经验。第 2 行是对的。
    /// </summary>
    [Fact]
    public void 不在册_记了两遍_越级_经验没升_超过上限一次全报_点名第几行()
    {
        var protagonist = CharacterDefinition.ProtagonistId;
        var shard = Shard(
            ("nobody", 1, 0, 0),
            ("a", 1, 0, 0),
            ("a", 1, 0, 0),
            ("b", 6, 0, 0),
            ("c", 1, 100, 0),
            ("d", 1, 0, 20),
            (protagonist, 5, 10, 0));

        var e = Assert.Throws<InvalidDataException>(() => GrowthShard.Read(shard, Combat));

        Assert.Contains("6 处", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 1 行的角色「nobody」不在册", e.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("第 2 行", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 3 行又记了一遍「a」", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 4 行（「b」）是 6 级，最高只有 5 级", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 5 行（「c」）在 1 级攒了 100 点经验", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 6 行（「d」）分进「strength」的点加上开局那一份超过上限 20", e.Message, StringComparison.Ordinal);
        Assert.Contains($"第 7 行（「{protagonist}」）在 5 级攒了 10 点经验", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 等级低于1或者点数为负_点名那一行那几项()
    {
        var shard = Shard(("a", 0, -3, 0));

        var e = Assert.Throws<InvalidDataException>(() => GrowthShard.Read(shard, Combat));

        Assert.Contains("第 1 行（「a」）的「level」是 0、「experience」是 -3", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 哪一串和角色那一串不一样长就读不出来()
    {
        var shard = Shard(("a", 1, 0, 0), ("b", 1, 0, 0));
        shard["experience"]!.AsArray().RemoveAt(1);

        var e = Assert.Throws<InvalidDataException>(() => GrowthShard.Read(shard, Combat));

        Assert.Contains("「experience」要正好 2 项，实际 1 项", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 一格不是整数_点名那一行那一格()
    {
        var shard = Shard(("a", 1, 0, 0));
        shard["level"]!.AsArray()[0] = "一";

        var e = Assert.Throws<InvalidDataException>(() => GrowthShard.Read(shard, Combat));

        Assert.Contains("第 1 行（「a」）的「level」要是一个整数", e.Message, StringComparison.Ordinal);
    }

    /// <summary>照给的那几行拼一块：每行是谁、几级、这一级攒了多少经验、力量分了几点，别的都是 0。</summary>
    private static JsonObject Shard(params (string Id, int Level, int Experience, int Strength)[] rows)
    {
        var shard = GrowthShard.Keys.ToDictionary(key => key, _ => (JsonNode?)new JsonArray());
        var result = new JsonObject(shard);
        foreach (var row in rows)
        {
            Append(result, row);
        }

        return result;
    }

    private static void Append(JsonObject shard, (string Id, int Level, int Experience, int Strength) row)
    {
        foreach (var key in GrowthShard.Keys)
        {
            shard[key]!.AsArray().Add(key switch
            {
                "characterId" => JsonValue.Create(row.Id),
                "level" => JsonValue.Create(row.Level),
                "experience" => JsonValue.Create(row.Experience),
                "strength" => JsonValue.Create(row.Strength),
                _ => JsonValue.Create(0),
            });
        }
    }
}
