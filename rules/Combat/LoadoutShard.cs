using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Save;

namespace Tinderhearth.Rules.Combat;

/// <summary>每个人上一趟带的技能那个分片：谁、带的是哪一个兵器攻击，怎么写进存档、怎么读回来。</summary>
/// <remarks>
/// 进正式存档：跨过一次睡眠还成立，下一趟准备页上默认的还是它（设计仓 design/任务系统.md 的「存在哪」一节）。
/// 按人记，一人一行，与板上那几条同一个形状，每一项一串：以后给一个人多记一项，旧存档缺的正是那一串。
/// 行照角色标识排，同一份世界每次写出来一样。从没出过征的人不记。
/// </remarks>
public static class LoadoutShard
{
    /// <summary>这个分片的标识。</summary>
    public const string Id = "loadouts";

    /// <summary>持有它的系统：准备页上挑的，归任务系统。</summary>
    public const string Owner = "任务系统";

    private const string CharacterIdKey = "characterId";
    private const string BasicAttackIdKey = "basicAttackId";

    /// <summary>一个人那一行的每一项各一串：谁、上一趟带的兵器攻击。</summary>
    public static readonly IReadOnlyList<string> Keys = [CharacterIdKey, BasicAttackIdKey];

    /// <summary>每个人上一趟带的兵器攻击写成一块。</summary>
    /// <param name="lastBasicAttacks">按角色标识给技能标识。</param>
    public static JsonObject Write(IReadOnlyDictionary<string, string> lastBasicAttacks)
    {
        ArgumentNullException.ThrowIfNull(lastBasicAttacks);

        var rows = lastBasicAttacks.OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
        return new JsonObject
        {
            [CharacterIdKey] = new JsonArray([.. rows.Select(r => JsonValue.Create(r.Key))]),
            [BasicAttackIdKey] = new JsonArray([.. rows.Select(r => JsonValue.Create(r.Value))]),
        };
    }

    /// <summary>
    /// 读回每个人上一趟带的兵器攻击。哪一行读不出来、人或技能不在册、记的不是普通攻击、同一个人记了两行，全部问题一次列出来，
    /// 点名第几行。
    /// </summary>
    /// <param name="shard">这个分片那一块。</param>
    /// <param name="combat">讨伐要读的角色与技能：每一行的人与技能都要在册，技能要是普通攻击。</param>
    public static IReadOnlyDictionary<string, string> Read(JsonObject shard, CombatContent combat)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(combat);

        const string where = $"分片「{Id}」";
        var characterIds = ShardFields.Array(ShardFields.Required(shard, CharacterIdKey, where), $"{where}的「{CharacterIdKey}」");
        var basicAttackIds = ShardFields.Array(
            ShardFields.Required(shard, BasicAttackIdKey, where), characterIds.Count, $"{where}的「{BasicAttackIdKey}」");

        var problems = new List<string>();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < characterIds.Count; i++)
        {
            var at = $"{where}第 {i + 1} 行";
            try
            {
                var characterId = ShardFields.StringOrNull(characterIds[i], $"{at}的「{CharacterIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有角色标识");
                var skillId = ShardFields.StringOrNull(basicAttackIds[i], $"{at}的「{BasicAttackIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有技能标识");
                if (!combat.Characters.ContainsKey(characterId))
                {
                    problems.Add($"{at}的角色「{characterId}」不在册");
                }
                else if (!combat.Skills.TryGetValue(skillId, out var skill))
                {
                    problems.Add($"{at}（「{characterId}」）带的技能「{skillId}」不在册");
                }
                else if (!skill.IsBasicAttack)
                {
                    problems.Add($"{at}（「{characterId}」）带的「{skillId}」不是普通攻击");
                }
                else if (!result.TryAdd(characterId, skillId))
                {
                    problems.Add($"{at}又记了一遍「{characterId}」：一个人只记一行");
                }
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return problems.Count == 0
            ? result
            : throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
    }
}
