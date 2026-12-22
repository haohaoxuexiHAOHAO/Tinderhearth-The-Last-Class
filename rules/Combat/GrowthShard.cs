using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>每个人练到了哪那个分片：怎么写进存档、怎么读回来。</summary>
/// <remarks>
/// 进正式存档。只记练过的人（<see cref="PartyGrowth"/>），一人一行，每一项一串，与见过哪一种敌人放过哪个技能那个分片同一个形状
/// （<see cref="SightingShard"/>）。行照角色标识排，同一份世界每次写出来一样。没有这个分片的旧存档补成一行都没有：谁都还在开局那一级。
/// </remarks>
public static class GrowthShard
{
    /// <summary>这个分片的标识。</summary>
    public const string Id = "growth";

    /// <summary>持有它的系统。</summary>
    public const string Owner = "成长";

    private const string CharacterIdKey = "characterId";
    private const string LevelKey = "level";
    private const string ExperienceKey = "experience";
    private const string UnspentAttributePointsKey = "unspentAttributePoints";
    private const string StrengthKey = "strength";
    private const string AgilityKey = "agility";
    private const string ConstitutionKey = "constitution";
    private const string IntellectKey = "intellect";
    private const string UnspentCombatTalentPointsKey = "unspentCombatTalentPoints";

    /// <summary>一个人那一行的每一项各一串。四项属性那几串记的是分进去的点，不含角色定义上开局写的。</summary>
    public static readonly IReadOnlyList<string> Keys =
    [
        CharacterIdKey, LevelKey, ExperienceKey, UnspentAttributePointsKey,
        StrengthKey, AgilityKey, ConstitutionKey, IntellectKey, UnspentCombatTalentPointsKey,
    ];

    /// <summary>记下来的那几个人写成一块。</summary>
    public static JsonObject Write(PartyGrowth growth)
    {
        ArgumentNullException.ThrowIfNull(growth);
        var rows = growth.Recorded;
        JsonArray Column(Func<(string CharacterId, CharacterGrowth Growth), JsonNode?> pick) => new([.. rows.Select(pick)]);
        return new JsonObject
        {
            [CharacterIdKey] = Column(r => JsonValue.Create(r.CharacterId)),
            [LevelKey] = Column(r => JsonValue.Create(r.Growth.Level)),
            [ExperienceKey] = Column(r => JsonValue.Create(r.Growth.Experience)),
            [UnspentAttributePointsKey] = Column(r => JsonValue.Create(r.Growth.UnspentAttributePoints)),
            [StrengthKey] = Column(r => JsonValue.Create(r.Growth.Allocated.Strength)),
            [AgilityKey] = Column(r => JsonValue.Create(r.Growth.Allocated.Agility)),
            [ConstitutionKey] = Column(r => JsonValue.Create(r.Growth.Allocated.Constitution)),
            [IntellectKey] = Column(r => JsonValue.Create(r.Growth.Allocated.Intellect)),
            [UnspentCombatTalentPointsKey] = Column(r => JsonValue.Create(r.Growth.UnspentCombatTalentPoints)),
        };
    }

    /// <summary>
    /// 读回每个人练到了哪。哪一行读不出来、人不在册、同一个人记了两行、等级低于 1 或点数为负、等级超过最高一级、
    /// 这一级攒的经验够升级了却没升、分进去的点加上开局那一份超过上限，全部问题一次列出来，点名第几行。
    /// </summary>
    /// <param name="shard">这个分片那一块。</param>
    /// <param name="combat">讨伐要读的角色与升级那一份配置：每一行的人要在册。</param>
    public static PartyGrowth Read(JsonObject shard, CombatContent combat)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(combat);
        const string where = $"分片「{Id}」";
        var characterIds = ShardFields.Array(ShardFields.Required(shard, CharacterIdKey, where), $"{where}的「{CharacterIdKey}」");
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), characterIds.Count, $"{where}的「{key}」");
        var columns = Keys.Skip(1).ToDictionary(key => key, Column, StringComparer.Ordinal);
        var config = combat.Config.Growth;
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var rows = new List<(string CharacterId, CharacterGrowth Growth)>();
        for (var i = 0; i < characterIds.Count; i++)
        {
            var at = $"{where}第 {i + 1} 行";
            try
            {
                var characterId = ShardFields.StringOrNull(characterIds[i], $"{at}的「{CharacterIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有角色标识");
                var values = columns.ToDictionary(
                    column => column.Key,
                    column => ShardFields.Int(column.Value[i], $"{at}（「{characterId}」）的「{column.Key}」"),
                    StringComparer.Ordinal);
                if (!combat.Characters.TryGetValue(characterId, out var definition))
                {
                    problems.Add($"{at}的角色「{characterId}」不在册");
                }
                else if (!seen.Add(characterId))
                {
                    problems.Add($"{at}又记了一遍「{characterId}」：一个人只记一行");
                }
                else if ((RangeProblemOf(values) ?? ProblemOf(GrowthOf(values), definition, config)) is { } problem)
                {
                    problems.Add($"{at}（「{characterId}」）{problem}");
                }
                else
                {
                    rows.Add((characterId, GrowthOf(values)));
                }
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return problems.Count == 0
            ? PartyGrowth.Restore(rows)
            : throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
    }

    /// <summary>等级低于 1、别的哪一项为负，点名那几项；都在范围里是 <c>null</c>。</summary>
    private static string? RangeProblemOf(IReadOnlyDictionary<string, int> values)
    {
        var wrong = values
            .Where(entry => entry.Value < (entry.Key == LevelKey ? 1 : 0))
            .Select(entry => $"「{entry.Key}」是 {entry.Value}")
            .ToList();
        return wrong.Count == 0 ? null : $"的{string.Join("、", wrong)}：等级至少是 1，别的都不能是负数";
    }

    /// <summary>那几项已经核过在范围里，拼成一个人练到了哪。</summary>
    private static CharacterGrowth GrowthOf(IReadOnlyDictionary<string, int> values) => new()
    {
        Level = values[LevelKey],
        Experience = values[ExperienceKey],
        UnspentAttributePoints = values[UnspentAttributePointsKey],
        Allocated = new CharacterAttributes
        {
            Strength = values[StrengthKey],
            Agility = values[AgilityKey],
            Constitution = values[ConstitutionKey],
            Intellect = values[IntellectKey],
        },
        UnspentCombatTalentPoints = values[UnspentCombatTalentPointsKey],
    };

    private static string? ProblemOf(CharacterGrowth growth, CharacterDefinition definition, GrowthConfig config)
    {
        if (growth.Level > config.MaxLevel)
        {
            return $"是 {growth.Level} 级，最高只有 {config.MaxLevel} 级";
        }

        if (config.ExperienceToNextFrom(growth.Level) is { } needed ? growth.Experience >= needed : growth.Experience != 0)
        {
            return $"在 {growth.Level} 级攒了 {growth.Experience} 点经验：够升级了却没升，或者最高一级还记着经验";
        }

        var attributes = growth.AttributesOn(definition);
        var over = Enum.GetValues<AttributeKind>()
            .Where(kind => attributes.Of(kind) > config.AttributeMax)
            .Select(kind => $"「{AttributeKeyOf(kind)}」")
            .ToList();
        return over.Count == 0
            ? null
            : $"分进{string.Join("、", over)}的点加上开局那一份超过上限 {config.AttributeMax}";
    }

    private static string AttributeKeyOf(AttributeKind kind) => kind switch
    {
        AttributeKind.Strength => StrengthKey,
        AttributeKind.Agility => AgilityKey,
        AttributeKind.Constitution => ConstitutionKey,
        AttributeKind.Intellect => IntellectKey,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "没有这一项属性"),
    };
}
