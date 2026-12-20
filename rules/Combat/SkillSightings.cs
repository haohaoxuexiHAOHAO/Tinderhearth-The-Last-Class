namespace Tinderhearth.Rules.Combat;

/// <summary>玩家见过哪一种敌人放过哪一个技能：按角色定义记，见过一次就一直记着。</summary>
/// <remarks>
/// 敌人的角色信息面板上，主动技能要见他放过才写出来，没见过的画未知那一张（工作区根 desc/战斗规则.md 的「右键看说明」）。
/// 按角色定义记、不按上场的那一个人记：换一场遇到同一种敌人，见过的照样写。自己人的技能全写，不查这里。
/// 进正式存档（<see cref="SightingShard"/>），跟别的世界状态一样睡觉时才写；讨伐那一间屋不碰存档，给它的是这一场自己的一份。
/// </remarks>
public sealed class SkillSightings
{
    private readonly HashSet<(string CharacterId, string SkillId)> _seen = [];

    /// <summary>见过的每一对，照角色标识、再照技能标识排，同一份每次是同一个先后。</summary>
    public IReadOnlyList<(string CharacterId, string SkillId)> Pairs =>
        [.. _seen.OrderBy(p => p.CharacterId, StringComparer.Ordinal).ThenBy(p => p.SkillId, StringComparer.Ordinal)];

    /// <summary>照读回来的那几对重建一份。同一对给了两次是读的那一方没核，当场抛。</summary>
    public static SkillSightings Restore(IEnumerable<(string CharacterId, string SkillId)> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        var sightings = new SkillSightings();
        foreach (var (characterId, skillId) in pairs)
        {
            if (!sightings.Saw(characterId, skillId))
            {
                throw new ArgumentException($"「{characterId}」放过「{skillId}」给了两次", nameof(pairs));
            }
        }

        return sightings;
    }

    /// <summary>见过这一种人放这个技能没有。</summary>
    public bool HasSeen(string characterId, string skillId)
    {
        ArgumentNullException.ThrowIfNull(characterId);
        ArgumentNullException.ThrowIfNull(skillId);
        return _seen.Contains((characterId, skillId));
    }

    /// <summary>记下见他放了这个技能。头一回见交回 <c>true</c>，见过的照旧、交回 <c>false</c>。</summary>
    public bool Saw(string characterId, string skillId)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterId);
        ArgumentException.ThrowIfNullOrEmpty(skillId);
        return _seen.Add((characterId, skillId));
    }

    /// <summary>整份复制：副本与原件不共用会变的东西。</summary>
    public SkillSightings Clone() => Restore(_seen);
}
