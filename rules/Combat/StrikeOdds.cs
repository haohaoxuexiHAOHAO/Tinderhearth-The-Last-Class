using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一个技能打一个人之前就算得出的那几个数：命中的几率、命中之后暴击的几率、不暴击打多少、暴击打多少。</summary>
/// <remarks>
/// 照工作区根 desc/各类公式计算.md 的「命中」「伤害」「暴击」算。瞄准时写的与真打时用的是同一份：真打时先掷命中、比的是
/// <see cref="HitPercent"/>，命中了再掷暴击，打多少就取这里的一个数，所以写出来的数与打出来的对得上。
///
/// 守方的暴击避免全部来自宝物、宝石、天赋与状态（同一份 desc 的「属性换算成面板」），现在都还没有，所以是 0；地形修正也还没有。
/// </remarks>
/// <param name="HitChance">命中的几率，1 就是 100%。常规情况下限制在上下限之间，必定命中的是 1。</param>
/// <param name="CriticalChance">命中之后暴击的几率，限制在 0 到 1 之间；不暴击的伤害是 0。</param>
/// <param name="Damage">命中、不暴击时打多少，至少 1。瞄准时写的就是它。</param>
/// <param name="CriticalDamage">命中、暴击时打多少，至少 1。</param>
public sealed record StrikeOdds(double HitChance, double CriticalChance, int Damage, int CriticalDamage)
{
    /// <summary>一成几率写成百分比要乘的数。</summary>
    internal const int PercentScale = 100;

    /// <summary>命中几率写成整数百分比，四舍五入：瞄准时头顶写的、真打时比的、日志里记的都是这一个数。</summary>
    /// <remarks>
    /// 真打时掷一个 1 到 100 的整数，不大于它就命中（工作区根 desc/各类公式计算.md 的「命中」），所以几率与掷出的数一比就知道中没中。
    /// 必定命中的是 100，掷出几都中。不照旧掷 [0, 1) 的小数去比几率：日志里两样都写一位小数时，边界上会写出
    /// 「几率 70.5%、掷出 70.5、没中」这种两个数打架的一条。
    /// </remarks>
    public int HitPercent => PercentOf(HitChance);

    /// <summary>一个几率写成整数百分比，四舍五入：0.8 是 80，0.955 是 96，0.145 是 15（浮点的尾巴先抹掉，<see cref="CombatRounding"/>）。</summary>
    public static int PercentOf(double chance) => CombatRounding.Round(chance * PercentScale);

    /// <summary>算一次。</summary>
    /// <param name="attacker">出手的人的面板。</param>
    /// <param name="attackerAttributes">出手的人此刻的属性，技能的式子代它。</param>
    /// <param name="defender">挨打的人的面板。</param>
    /// <param name="defenderAttributes">挨打的人此刻的属性，式子里写「目标的」那几项代它。</param>
    /// <param name="defenderBlocking">挨打的人挂没挂着「格挡」。</param>
    /// <param name="skill">施放的那个技能，要造成伤害。</param>
    /// <param name="distance">两人隔几格，照走路的数法，至少 1。</param>
    /// <param name="config">战斗那一份配置。</param>
    public static StrikeOdds Compute(
        CombatPanel attacker,
        CharacterAttributes attackerAttributes,
        CombatPanel defender,
        CharacterAttributes defenderAttributes,
        bool defenderBlocking,
        SkillDefinition skill,
        int distance,
        CombatConfig config)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(attackerAttributes);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(defenderAttributes);
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(config);
        if (skill.Damage is not { } damage)
        {
            throw new ArgumentException($"技能 {skill.Id} 不打人，算不出打多少", nameof(skill));
        }

        var dodgeMultiplier = config.Hit.DodgeMultiplierAt(distance);
        var amount = damage.Amount(attackerAttributes, defenderAttributes);
        if (damage.Kind == DamageKind.True)
        {
            // 必定命中，写多少扣多少：不乘攻击、不算防御、不暴击，「格挡」与其他增减也不管它。
            var exact = AtLeastOne(amount);
            return new(HitChance: 1, CriticalChance: 0, Damage: exact, CriticalDamage: exact);
        }

        var physical = damage.Kind.IsPhysical();
        var hitChance = Math.Clamp(
            attacker.HitRate - (defender.DodgeRate * dodgeMultiplier), config.Hit.MinChance, config.Hit.MaxChance);
        var criticalChance = Math.Clamp(physical ? attacker.PhysicalCritChance : attacker.MagicCritChance, 0, 1);

        // 先后照「伤害」那一节：这个技能的伤害 → 攻击 → 防御减免 → 暴击 → 其他增减，算完才取整。
        var reduction = damage.Kind.ReducedByDefense()
            ? DefenseReduction(physical ? defender.PhysicalDefense : defender.MagicDefense, damage, config.Damage)
            : 0;
        var beforeCritical = amount * (physical ? attacker.PhysicalAttack : attacker.MagicAttack) * (1 - reduction);
        var critical = physical ? attacker.PhysicalCritMultiplier : attacker.MagicCritMultiplier;
        var others = defenderBlocking ? 1 - config.Damage.BlockReduction : 1;
        return new(
            HitChance: hitChance,
            CriticalChance: criticalChance,
            Damage: AtLeastOne(beforeCritical * others),
            CriticalDamage: AtLeastOne(beforeCritical * critical * others));
    }

    /// <summary>
    /// 防御减免 = 有效防御 ÷ (有效防御 + K)。角色信息面板上防御旁边写的那个百分数也照它算，那时有效防御就是面板上的防御。
    /// </summary>
    /// <param name="effectiveDefense">有效防御，不为负。</param>
    /// <param name="config">K 在它里面。</param>
    public static double ReductionAt(double effectiveDefense, DamageConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfNegative(effectiveDefense);
        return effectiveDefense / (effectiveDefense + config.DefenseK);
    }

    /// <summary>
    /// 有效防御 = 对方的防御 × (1 − 无视的比例) − 穿透，最少 0，再照 <see cref="ReductionAt"/> 算减免。
    /// 无视的比例只在这里少算防御，攻击、暴击与别的增减都不碰。
    /// </summary>
    private static double DefenseReduction(int defense, SkillDamage damage, DamageConfig config) =>
        ReductionAt(Math.Max(0, (defense * (1 - damage.DefenseIgnored)) - damage.Penetration), config);

    private static int AtLeastOne(double damage) => Math.Max(1, CombatRounding.Floor(damage));
}
