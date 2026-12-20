namespace Tinderhearth.Rules.Progression;

/// <summary>一个技能打多疼：伤害的种类，加上它的式子「常数 + 若干项属性 × 系数」（工作区根 desc/技能.md 的「写法」）。</summary>
/// <remarks>
/// 式子算出来的是工作区根 desc/各类公式计算.md「伤害」那一节里的「这个技能的伤害」；之后乘攻击、减防御、乘暴击在
/// <see cref="Combat.StrikeOdds"/>。常数与系数是内容，加一个技能、调一个技能只改数据；四项属性与取谁的属性是规则，加一种要写代码。
/// 系数写小数，0.6 就是 60%。
/// </remarks>
public sealed record SkillDamage
{
    /// <summary>伤害的种类：乘哪一份攻击、减哪一份防御、算不算暴击都看它。</summary>
    public required DamageKind Kind { get; init; }

    /// <summary>式子里的常数，例如「5 + 力量 × x%」里的 5；不得为负，只看属性的写 0。</summary>
    public required double Base
    {
        get;
        init => field = double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Base), $"技能伤害的 {nameof(Base)} 要是不小于 0 的数，实际 {value}");
    }

    /// <summary>式子里加上的那几项，照 desc 写的先后。只有常数的写空表。</summary>
    public required IReadOnlyList<DamageTerm> Terms
    {
        get;
        init => field = TermsWithoutNulls(value, "技能伤害");
    }

    /// <summary>
    /// 无视目标多少防御，写比例，0.3 就是「无视目标 30% 物理防御」。算防御减免时先按这个比例少算对方本来的防御，
    /// 再减 <see cref="Penetration"/>，最少减到 0：比例照的是对方本来的防御，所以排在穿透前面。不无视的写 0；
    /// 穿透伤害与真实伤害不算防御，也写 0。
    /// </summary>
    public required double DefenseIgnored
    {
        get;
        init => field = double.IsFinite(value) && value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(DefenseIgnored), $"技能伤害的 {nameof(DefenseIgnored)} 是 0 到 1 之间的比例，实际 {value}");
    }

    /// <summary>穿透：算防御减免之前，先从对方的防御里减掉多少，最少减到 0。穿透伤害与真实伤害不算防御，写 0。</summary>
    public required int Penetration
    {
        get;
        init => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Penetration), $"技能伤害的 {nameof(Penetration)} 不得为负，实际 {value}");
    }

    /// <summary>
    /// 打几下：每下各掷命中与暴击、各算一次伤害，打到几个人的每人各打这么多下；人倒下了，打他剩下的那几下不再打
    /// （工作区根 desc/技能.md 匕首刺击的「连刺三下」）。至少 1。
    /// </summary>
    public required int Hits
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Hits), $"技能伤害的 {nameof(Hits)} 至少为 1，实际 {value}");
    }

    /// <summary>这个技能的伤害：把施放者与被命中的人此刻的属性代进式子。差是负的照算，最少 1 点在最后才管。</summary>
    public double Amount(CharacterAttributes caster, CharacterAttributes target)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        return Base + Terms.Sum(term => term.ValueFor(caster, target));
    }

    /// <summary>几格之间对不上的地方，一处一句；对得上就一句都没有。</summary>
    internal IEnumerable<string> Mismatches()
    {
        if (Base == 0 && Terms.Count == 0)
        {
            yield return "伤害的式子是空的：常数是 0，也没有一项属性";
        }

        if (!Kind.ReducedByDefense() && Penetration != 0)
        {
            yield return $"{Kind} 不算对方的防御，穿透写 0，实际 {Penetration}";
        }

        if (!Kind.ReducedByDefense() && DefenseIgnored != 0)
        {
            yield return $"{Kind} 不算对方的防御，无视防御的比例写 0，实际 {DefenseIgnored}";
        }
    }

    /// <summary>式子那几项照抄一份；有 null 的当场抛，报出是哪一份式子的第几项。屏障的式子也走这里（<see cref="SkillBarrier"/>）。</summary>
    /// <param name="terms">数据里写的那几项。</param>
    /// <param name="owner">哪一份式子，写进报错，例如「技能伤害」。</param>
    internal static IReadOnlyList<DamageTerm> TermsWithoutNulls(IReadOnlyList<DamageTerm> terms, string owner)
    {
        ArgumentNullException.ThrowIfNull(terms, nameof(Terms));
        var empty = terms.Select((term, index) => (term, index)).Where(t => t.term is null).Select(t => t.index).ToList();
        return empty.Count == 0
            ? [.. terms]
            : throw new ArgumentException($"{owner}的 {nameof(Terms)} 第 {string.Join("、", empty)} 项（从 0 数起）是 null", nameof(Terms));
    }
}

/// <summary>式子里的一项：一项属性乘一个系数。属性取施放者的、被命中的那个人的，或两人之差。</summary>
public sealed record DamageTerm
{
    /// <summary>哪一项属性。</summary>
    public required AttributeKind Attribute { get; init; }

    /// <summary>取谁的。</summary>
    public required AttributeOf Of { get; init; }

    /// <summary>乘多少，写小数，0.6 就是 60%。</summary>
    public required double Coefficient
    {
        get;
        init => field = double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Coefficient), $"式子那一项的 {nameof(Coefficient)} 要是一个数，实际 {value}");
    }

    /// <summary>这一项代进去是多少。</summary>
    public double ValueFor(CharacterAttributes caster, CharacterAttributes target) => Coefficient * (Of switch
    {
        AttributeOf.Caster => caster.Of(Attribute),
        AttributeOf.Target => target.Of(Attribute),
        AttributeOf.CasterMinusTarget => caster.Of(Attribute) - target.Of(Attribute),
        _ => throw new ArgumentOutOfRangeException(nameof(Of), Of, "没有这种取法"),
    });
}

/// <summary>式子里那一项属性取谁的（工作区根 desc/技能.md 的「写法」）。</summary>
public enum AttributeOf
{
    /// <summary>施放者自己的：desc 里不带前缀的那种，例如「力量」。</summary>
    Caster,

    /// <summary>被命中的那个人的：desc 里写「目标的力量」。</summary>
    Target,

    /// <summary>施放者的减去被命中的那个人的：desc 里写「(力量 − 目标的力量)」。</summary>
    CasterMinusTarget,
}

/// <summary>伤害的种类（工作区根 desc/各类公式计算.md 的「伤害」）。</summary>
public enum DamageKind
{
    /// <summary>物理伤害：乘物理攻击，减对方的物理防御，照物理那一边暴击。</summary>
    Physical,

    /// <summary>魔法伤害：乘魔法攻击，减对方的魔法防御，照魔法那一边暴击。</summary>
    Magic,

    /// <summary>物理穿透伤害：对方的防御整个不算，攻击与暴击照物理那一边。</summary>
    PhysicalPenetrating,

    /// <summary>魔法穿透伤害：对方的防御整个不算，攻击与暴击照魔法那一边。</summary>
    MagicPenetrating,

    /// <summary>真实伤害：必定命中，写多少扣多少，不乘攻击、不算防御、不暴击，「格挡」与其他增减也不管它。</summary>
    True,
}

/// <summary>每种伤害各走哪一边：攻击与暴击读物理还是魔法、算不算对方的防御。</summary>
public static class DamageKindRules
{
    /// <summary>攻击、暴击与防御读物理那一套；魔法那两种是 <c>false</c>。真实伤害不读任何一套，问它是错。</summary>
    public static bool IsPhysical(this DamageKind kind) => kind switch
    {
        DamageKind.Physical or DamageKind.PhysicalPenetrating => true,
        DamageKind.Magic or DamageKind.MagicPenetrating => false,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "真实伤害不乘攻击、不暴击，没有物理与魔法之分"),
    };

    /// <summary>要不要算对方的防御减免：只有物理伤害与魔法伤害算。</summary>
    public static bool ReducedByDefense(this DamageKind kind) => kind is DamageKind.Physical or DamageKind.Magic;
}
