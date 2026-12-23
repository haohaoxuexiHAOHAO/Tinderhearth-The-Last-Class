using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一次击杀：我方谁打死了哪一个敌人，打死那一刻算出来的击杀经验。</summary>
/// <param name="KillerId">打死他的人的角色标识。</param>
/// <param name="VictimId">被打死的敌人的角色标识；同一种敌人打死两个就是两条。</param>
/// <param name="Experience">这一次的击杀经验，已经乘过等级差修正（<see cref="ExpeditionExperience.OfKill"/>）。</param>
public sealed record Kill(string KillerId, string VictimId, int Experience);

/// <summary>一趟出征结算时一个人拿了多少经验、从几级升到几级。</summary>
/// <param name="CharacterId">是谁。</param>
/// <param name="Points">这一趟一共拿了几点：委托经验、击杀经验与主角平分过来的都算在里面；没出战的学生是补的那一份。</param>
/// <param name="LevelBefore">结算之前几级。</param>
/// <param name="LevelAfter">结算之后几级。</param>
public sealed record GainedExperience(string CharacterId, int Points, int LevelBefore, int LevelAfter)
{
    /// <summary>这一趟升了级没有。</summary>
    public bool LeveledUp => LevelAfter > LevelBefore;
}

/// <summary>一趟出征每个人该拿几点经验，还没加到谁身上。</summary>
/// <param name="Party">这一趟去了的人，照准备页上的先后，主角在第一个。</param>
/// <param name="Home">名册里没出战的学生，照名册的先后。</param>
public sealed record ExperienceShares(
    IReadOnlyList<(string CharacterId, int Points)> Party,
    IReadOnlyList<(string CharacterId, int Points)> Home);

/// <summary>
/// 出征的经验怎么算、怎么分。规则在工作区根 desc/各类公式计算.md 的「经验」与 desc/战斗规则.md 的「经验与关系」：
/// 委托经验完成委托才有，这一趟去了的人平分，倒下被带出来的也算；击杀经验谁打死谁拿，撤出或失败照样留着；
/// 主角打死的那几个，经验平分给在队的学生（desc/天赋.md「薪火相传」的「倾囊相授」）；
/// 没出战的学生照这一趟去了的人平均拿的补一份（desc/经营规则.md 的「没出战」）。
/// </summary>
/// <remarks>
/// 除不尽的向下取整，余下的不给谁。状态与天赋对击杀经验的修正（学生身上的「薪火相传」、「训练充分」）跟着状态那一侧落地，
/// 加在打死那一刻（<see cref="OfKill"/> 的调用方），这里不管。
/// 倾囊相授是主角身上「薪火相传」的一条，那个状态在开启真实形态时解除；真实形态还没有，所以现在主角一直平分出去。
/// </remarks>
public static class ExpeditionExperience
{
    /// <summary>一次击杀给几点：敌人的基础经验乘等级差修正（<see cref="GrowthConfig.KillModifierAt"/>），向下取整，最少 0。</summary>
    /// <param name="killerLevel">打死他的人此刻几级。</param>
    /// <param name="victimLevel">被打死的敌人几级。</param>
    /// <param name="baseExperience">那个敌人的基础经验（<see cref="CharacterDefinition.BaseExperience"/>）。</param>
    /// <param name="config">升级那一份配置：等级差修正在它里面。</param>
    public static int OfKill(int killerLevel, int victimLevel, int baseExperience, GrowthConfig config)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(baseExperience);
        ArgumentNullException.ThrowIfNull(config);
        return Math.Max(0, CombatRounding.Floor(baseExperience * config.KillModifierAt(killerLevel - victimLevel)));
    }

    /// <summary>这一趟每个人该拿几点。打死敌人的人不在这一趟里就是调用方的错，当场抛。</summary>
    /// <param name="completed">委托完成了没有：撤出关卡与失败没有委托经验。</param>
    /// <param name="commissionExperience">这一条那一档难度给的委托经验（<see cref="CommissionDifficulty.Experience"/>）。</param>
    /// <param name="party">这一趟去了的人，照准备页上的先后，至少一个。</param>
    /// <param name="kills">这一场里我方打死的敌人（<see cref="Battle.Kills"/>）。</param>
    /// <param name="students">名册里的学生：不在这一趟里的补一份。</param>
    /// <param name="config">升级那一份配置：没出战的补几成在它里面。</param>
    public static ExperienceShares Split(
        bool completed,
        int commissionExperience,
        IReadOnlyList<CharacterDefinition> party,
        IReadOnlyList<Kill> kills,
        IReadOnlyList<CharacterDefinition> students,
        GrowthConfig config)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(commissionExperience);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(kills);
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(config);
        if (party.Count == 0)
        {
            throw new ArgumentException("这一趟一个人都没去，分不了经验", nameof(party));
        }

        var points = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var member in party)
        {
            if (!points.TryAdd(member.Id, completed ? commissionExperience / party.Count : 0))
            {
                throw new ArgumentException($"「{member.Id}」在这一趟里排了两遍", nameof(party));
            }
        }

        var passedOn = 0;
        foreach (var kill in kills)
        {
            if (!points.TryGetValue(kill.KillerId, out var sum))
            {
                throw new InvalidOperationException($"打死「{kill.VictimId}」的「{kill.KillerId}」不在这一趟里");
            }

            if (kill.KillerId == CharacterDefinition.ProtagonistId)
            {
                passedOn = checked(passedOn + kill.Experience);
            }
            else
            {
                points[kill.KillerId] = checked(sum + kill.Experience);
            }
        }

        var heirs = party.Where(member => member.Id != CharacterDefinition.ProtagonistId).Select(member => member.Id).ToList();
        foreach (var heir in heirs)
        {
            points[heir] = checked(points[heir] + (passedOn / heirs.Count));
        }

        var average = points.Values.Average();
        var stayHome = CombatRounding.Floor(average * config.StayHomeShare);
        return new ExperienceShares(
            [.. party.Select(member => (member.Id, points[member.Id]))],
            [.. students.Where(student => !points.ContainsKey(student.Id)).Select(student => (student.Id, stayHome))]);
    }
}
