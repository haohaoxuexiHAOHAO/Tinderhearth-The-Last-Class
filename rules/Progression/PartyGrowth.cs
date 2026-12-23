namespace Tinderhearth.Rules.Progression;

/// <summary>
/// 每个人练到了哪，按角色标识记。只记练过的人：没记的照他角色定义上开局那一份算（<see cref="CharacterGrowth.Start"/>），
/// 所以名册里新来一个人不用先往这里登记。跟着存档走（<see cref="GrowthShard"/>）。
/// </summary>
public sealed class PartyGrowth
{
    private readonly Dictionary<string, CharacterGrowth> _recorded = new(StringComparer.Ordinal);

    /// <summary>记下来的那几个人，照标识排。</summary>
    public IReadOnlyList<(string CharacterId, CharacterGrowth Growth)> Recorded =>
        [.. _recorded.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value))];

    /// <summary>照读回来的那几行建一份。同一个人记了两行当场抛。</summary>
    public static PartyGrowth Restore(IEnumerable<(string CharacterId, CharacterGrowth Growth)> recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        var growth = new PartyGrowth();
        foreach (var (characterId, entry) in recorded)
        {
            if (!growth._recorded.TryAdd(characterId, entry))
            {
                throw new ArgumentException($"「{characterId}」记了两行：一个人只记一行", nameof(recorded));
            }
        }

        return growth;
    }

    /// <summary>这个人现在的样子：记过的取记的，没记的照他角色定义上开局那一份。</summary>
    public CharacterGrowth Of(CharacterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return _recorded.TryGetValue(definition.Id, out var growth) ? growth : CharacterGrowth.Start(definition);
    }

    /// <summary>
    /// 这几名学生现在的平均等级：委托板出到哪一档难度照它查（工作区根 desc/战斗规则.md 的「接委托」）。
    /// 一名学生都没有时照 1 级算：板上只出最低那几档。
    /// </summary>
    public double AverageLevelOf(IReadOnlyCollection<CharacterDefinition> students)
    {
        ArgumentNullException.ThrowIfNull(students);
        return students.Count == 0 ? 1 : students.Average(student => Of(student).Level);
    }

    /// <summary>这个人拿到一笔经验：记下拿完之后的样子，返回升了几级、给了几点。</summary>
    public GrowthGain Gain(CharacterDefinition definition, int experience, GrowthConfig config)
    {
        var gain = Of(definition).Gain(experience, config);
        _recorded[definition.Id] = gain.After;
        return gain;
    }

    /// <summary>往这个人的一项属性分点。分不进去当场抛，先问 <see cref="CharacterGrowth.RefusalToAllocate"/>。</summary>
    public void Allocate(CharacterDefinition definition, AttributeKind kind, int points, GrowthConfig config) =>
        _recorded[definition.Id] = Of(definition).Allocate(kind, points, definition, config);

    /// <summary>
    /// 一次分进好几项（属性子页上确认的那一下）：要么全分进去，要么哪一项分不进去就当场抛、一点都不记。
    /// </summary>
    public void Allocate(CharacterDefinition definition, IEnumerable<(AttributeKind Kind, int Points)> parts, GrowthConfig config)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(parts);
        var after = Of(definition);
        foreach (var (kind, points) in parts)
        {
            after = after.Allocate(kind, points, definition, config);
        }

        _recorded[definition.Id] = after;
    }

    /// <summary>复制一份，改这一份不动原来那一份。</summary>
    public PartyGrowth Clone() => Restore(Recorded);
}
