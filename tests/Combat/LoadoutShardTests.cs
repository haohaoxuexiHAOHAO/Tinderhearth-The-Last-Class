using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 每个人上一趟带的技能那个分片：存进去读出来一个不差，人或技能不在册、记的不是普通攻击、一个人记了两行都被拒并点名第几行。
/// </summary>
/// <remarks>
/// 整份世界的往返与旧版本缺这一片在 <c>WorldShardsTests</c>，这里只看这一片。人与技能是 <see cref="TestCommissions.Combat"/> 那一份：
/// 行照角色标识排，所以 b 在第 1 行、主角在第 2 行。
/// </remarks>
public class LoadoutShardTests
{
    private static readonly Dictionary<string, string> Carried = new()
    {
        [CharacterDefinition.ProtagonistId] = TestBattles.BasicAttack.Id,
        ["b"] = TestCommissions.Bow.Id,
    };

    private static JsonObject Written() => LoadoutShard.Write(Carried);

    [Fact]
    public void 每个人上一趟带的存进去读出来一个不差()
    {
        var back = LoadoutShard.Read(Written(), TestCommissions.Combat);

        Assert.Equal(Carried.OrderBy(p => p.Key, StringComparer.Ordinal), back.OrderBy(p => p.Key, StringComparer.Ordinal));
    }

    /// <summary>一人一行、照角色标识排，同一份每次写出来一样。分片里也只有那两串：多存一格，这一条失败。</summary>
    [Fact]
    public void 一人一行照角色标识排_分片里只有那两串()
    {
        var shard = Written();

        Assert.Equal(LoadoutShard.Keys.Order(), shard.Select(p => p.Key).Order());
        Assert.Equal(["b", CharacterDefinition.ProtagonistId], shard["characterId"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public void 谁都没出过征时两串都是空的()
    {
        var shard = LoadoutShard.Write(new Dictionary<string, string>());

        Assert.Empty(shard["characterId"]!.AsArray());
        Assert.Empty(LoadoutShard.Read(shard, TestCommissions.Combat));
    }

    [Theory]
    [InlineData("characterId", 0, "ghost", "第 1 行的角色「ghost」不在册")]
    [InlineData("basicAttackId", 1, "no_such_attack", "第 2 行（「jin」）带的技能「no_such_attack」不在册")]
    [InlineData("basicAttackId", 0, "defend", "第 1 行（「b」）带的「defend」不是普通攻击")]
    public void 人或技能对不上时被拒并点名第几行(string key, int row, string value, string expected)
    {
        var shard = Written();
        shard[key]![row] = value;

        var e = Assert.Throws<InvalidDataException>(() => LoadoutShard.Read(shard, TestCommissions.Combat));

        Assert.Contains(expected, e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 同一个人记了两行被拒()
    {
        var shard = Written();
        shard["characterId"]![0] = CharacterDefinition.ProtagonistId;

        var e = Assert.Throws<InvalidDataException>(() => LoadoutShard.Read(shard, TestCommissions.Combat));

        Assert.Contains($"第 2 行又记了一遍「{CharacterDefinition.ProtagonistId}」", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 一串的项数对不上时被拒并点名那一串()
    {
        var shard = Written();
        shard["basicAttackId"]!.AsArray().RemoveAt(1);

        var e = Assert.Throws<InvalidDataException>(() => LoadoutShard.Read(shard, TestCommissions.Combat));

        Assert.Contains("「basicAttackId」", e.Message, StringComparison.Ordinal);
    }
}
