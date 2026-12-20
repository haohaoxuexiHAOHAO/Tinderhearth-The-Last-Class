namespace Tinderhearth.Rules.Progression;

/// <summary>
/// 一个技能给点的那个人挂多少「屏障」：抵挡量的式子「常数 + 若干项施放者的属性 × 系数」，写法同伤害（<see cref="SkillDamage"/>）。
/// </summary>
/// <remarks>
/// 式子算出来的是这个技能的抵挡量，之后乘施放者的魔法攻击、会魔法暴击（工作区根 desc/各类公式计算.md 的「伤害」与「暴击」），
/// 算在 <see cref="Combat.AidOdds"/>。挂上之后怎么挡、再挂一次取哪个在 <see cref="Combat.Combatant.Barrier"/>。
/// 式子只看施放者的属性：desc 里屏障的式子都是施放者的，看目标属性的等用到它的技能再加。系数写小数，9 就是 900%。
/// </remarks>
public sealed record SkillBarrier
{
    /// <summary>式子里的常数；不得为负，只看属性的写 0。</summary>
    public required double Base
    {
        get;
        init => field = double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Base), $"技能屏障的 {nameof(Base)} 要是不小于 0 的数，实际 {value}");
    }

    /// <summary>式子里加上的那几项，每一项都取施放者的属性。只有常数的写空表。</summary>
    public required IReadOnlyList<DamageTerm> Terms
    {
        get;
        init => field = SkillDamage.TermsWithoutNulls(value, "技能屏障");
    }

    /// <summary>这个技能的抵挡量：把施放者此刻的属性代进式子，还没乘魔法攻击。</summary>
    public double Amount(CharacterAttributes caster)
    {
        ArgumentNullException.ThrowIfNull(caster);

        // 每一项都取施放者的，载入时核过，所以目标那一格也给施放者。
        return Base + Terms.Sum(term => term.ValueFor(caster, caster));
    }

    /// <summary>几格之间对不上的地方，一处一句；对得上就一句都没有。</summary>
    internal IEnumerable<string> Mismatches()
    {
        if (Base == 0 && Terms.Count == 0)
        {
            yield return "屏障的式子是空的：常数是 0，也没有一项属性";
        }

        foreach (var term in Terms.Where(t => t.Of != AttributeOf.Caster))
        {
            yield return $"屏障的式子只取施放者的属性，{term.Attribute} 那一项写了 {term.Of}";
        }
    }
}
