namespace Tinderhearth.Rules.Progression;

/// <summary>
/// 属性子页上一个人还没确认的那几点：往哪一项加了几点。确认了才分进去（<see cref="PartyGrowth.Allocate(CharacterDefinition, IEnumerable{ValueTuple{AttributeKind, int}}, GrowthConfig)"/>），
/// 不确认就当没加过。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/角色面板.md 的「等级与点数」与「四项属性」：每项最多 999，分进去的点只能拿洗属性的物品退
/// （设计仓 decisions/ADR-0029-加点之后只能靠稀有物品重置.md），所以确认之前那一道是唯一能反悔的地方。
/// 一次加一点：加的总数不超过还没分的点，加完那一项不超过上限。只记点数，不碰世界；换人、离开这一页就清掉。
/// </remarks>
public sealed class AllocationDraft
{
    private readonly Dictionary<AttributeKind, int> _points = [];

    /// <summary>往这一项加了几点，没加是 0。</summary>
    public int Of(AttributeKind kind) => _points.GetValueOrDefault(kind);

    /// <summary>一共加了几点。</summary>
    public int Total => _points.Values.Sum();

    /// <summary>一点都没加。</summary>
    public bool IsEmpty => Total == 0;

    /// <summary>加了点的那几项与各加几点，照四项属性的先后。</summary>
    public IReadOnlyList<(AttributeKind Kind, int Points)> Parts =>
        [.. Enum.GetValues<AttributeKind>().Where(kind => Of(kind) > 0).Select(kind => (kind, Of(kind)))];

    /// <summary>往 <paramref name="kind"/> 再加一点为什么不行：还没分的点都加出去了，或者那一项到了上限；加得了是 <c>null</c>。</summary>
    /// <param name="kind">加哪一项。</param>
    /// <param name="growth">这个人现在练到了哪：还剩几点、分进去了多少。</param>
    /// <param name="definition">这个人的角色定义：开局那一份属性也算进上限。</param>
    /// <param name="config">上限在这里。</param>
    public AllocationRefusal? RefusalToAdd(AttributeKind kind, CharacterGrowth growth, CharacterDefinition definition, GrowthConfig config)
    {
        ArgumentNullException.ThrowIfNull(growth);
        if (Total + 1 > growth.UnspentAttributePoints)
        {
            return AllocationRefusal.NotEnoughPoints;
        }

        return growth.RefusalToAllocate(kind, Of(kind) + 1, definition, config);
    }

    /// <summary>往 <paramref name="kind"/> 加一点；加不了什么都不动，交回 <c>false</c>。</summary>
    public bool TryAdd(AttributeKind kind, CharacterGrowth growth, CharacterDefinition definition, GrowthConfig config)
    {
        if (RefusalToAdd(kind, growth, definition, config) is not null)
        {
            return false;
        }

        _points[kind] = Of(kind) + 1;
        return true;
    }

    /// <summary>加的都不要了。</summary>
    public void Clear() => _points.Clear();
}
