using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Save;

namespace Tinderhearth.Rules.Combat;

/// <summary>见过哪一种敌人放过哪个技能那个分片：怎么写进存档、怎么读回来。</summary>
/// <remarks>
/// 进正式存档：见过一次就一直记着，换一场遇到同一种敌人照样写出来（<see cref="SkillSightings"/>）。
/// 一对一行，与每个人上一趟带的技能那个分片同一个形状，每一项一串：以后给一行多记一项，旧存档缺的正是那一串。
/// 行照角色标识、再照技能标识排，同一份世界每次写出来一样。
/// </remarks>
public static class SightingShard
{
    /// <summary>这个分片的标识。</summary>
    public const string Id = "seenSkills";

    /// <summary>持有它的系统：见过的才收录，归图鉴（工作区根 desc/经营规则.md 的「图鉴」）。</summary>
    public const string Owner = "图鉴";

    private const string CharacterIdKey = "characterId";
    private const string SkillIdKey = "skillId";

    /// <summary>一对那一行的每一项各一串：哪一种人、放过的哪个技能。</summary>
    public static readonly IReadOnlyList<string> Keys = [CharacterIdKey, SkillIdKey];

    /// <summary>见过的写成一块。</summary>
    public static JsonObject Write(SkillSightings sightings)
    {
        ArgumentNullException.ThrowIfNull(sightings);

        var rows = sightings.Pairs;
        return new JsonObject
        {
            [CharacterIdKey] = new JsonArray([.. rows.Select(r => JsonValue.Create(r.CharacterId))]),
            [SkillIdKey] = new JsonArray([.. rows.Select(r => JsonValue.Create(r.SkillId))]),
        };
    }

    /// <summary>读回见过的。哪一行读不出来、人或技能不在册、同一对记了两行，全部问题一次列出来，点名第几行。</summary>
    /// <param name="shard">这个分片那一块。</param>
    /// <param name="combat">讨伐要读的角色与技能：每一行的人与技能都要在册。</param>
    public static SkillSightings Read(JsonObject shard, CombatContent combat)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(combat);

        const string where = $"分片「{Id}」";
        var characterIds = ShardFields.Array(ShardFields.Required(shard, CharacterIdKey, where), $"{where}的「{CharacterIdKey}」");
        var skillIds = ShardFields.Array(
            ShardFields.Required(shard, SkillIdKey, where), characterIds.Count, $"{where}的「{SkillIdKey}」");

        var problems = new List<string>();
        var result = new SkillSightings();
        for (var i = 0; i < characterIds.Count; i++)
        {
            var at = $"{where}第 {i + 1} 行";
            try
            {
                var characterId = ShardFields.StringOrNull(characterIds[i], $"{at}的「{CharacterIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有角色标识");
                var skillId = ShardFields.StringOrNull(skillIds[i], $"{at}的「{SkillIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有技能标识");
                if (!combat.Characters.ContainsKey(characterId))
                {
                    problems.Add($"{at}的角色「{characterId}」不在册");
                }
                else if (!combat.Skills.ContainsKey(skillId))
                {
                    problems.Add($"{at}（「{characterId}」）放过的技能「{skillId}」不在册");
                }
                else if (!result.Saw(characterId, skillId))
                {
                    problems.Add($"{at}又记了一遍「{characterId}」放过「{skillId}」：一对只记一行");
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
