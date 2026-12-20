using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>治疗与挂「屏障」的一下，给一个人之前就算得出的那几个数：暴击的几率，不暴击与暴击时各给多少。</summary>
/// <remarks>
/// 照工作区根 desc/各类公式计算.md 的「伤害」与「暴击」：治疗与「屏障」的量乘施放者的魔法攻击，不算防御；暴击照魔法那一边，
/// 几率是施放者的魔法暴击几率，倍率是他的魔法暴击倍率。守方的暴击避免还没有，所以是 0。不掷命中。
/// 先后照「伤害」那一节：这个技能的量 → 攻击 → 暴击，算完才向下取整。回的量是回之前的数，回到上限为止由
/// <see cref="Combatant"/> 截。瞄准时写的与真放时用的是同一份。
/// </remarks>
/// <param name="CriticalChance">暴击的几率，限制在 0 到 1 之间。</param>
/// <param name="Normal">不暴击时给多少。</param>
/// <param name="Critical">暴击时给多少。</param>
public sealed record AidOdds(double CriticalChance, AidAmounts Normal, AidAmounts Critical)
{
    /// <summary>算一次。</summary>
    /// <param name="caster">施放者此刻的面板：魔法攻击与魔法暴击读它。</param>
    /// <param name="casterAttributes">施放者此刻的属性，屏障的式子代它。</param>
    /// <param name="target">给的那个人此刻的面板：回多少照他的 HP 上限与 MP 上限。</param>
    /// <param name="skill">施放的那个技能，要治疗或者挂屏障。</param>
    public static AidOdds Compute(CombatPanel caster, CharacterAttributes casterAttributes, CombatPanel target, SkillDefinition skill)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(casterAttributes);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(skill);
        if (skill.Heal is null && skill.Barrier is null)
        {
            throw new ArgumentException($"技能 {skill.Id} 不治疗也不挂屏障，算不出给多少", nameof(skill));
        }

        var hp = (skill.Heal?.HpRatio ?? 0) * target.HpMax;
        var mp = (skill.Heal?.MpRatio ?? 0) * target.MpMax;
        var barrier = skill.Barrier?.Amount(casterAttributes) ?? 0;
        AidAmounts Times(double multiplier)
        {
            var scale = caster.MagicAttack * multiplier;
            return new(Whole(hp * scale), Whole(mp * scale), Whole(barrier * scale));
        }

        return new(Math.Clamp(caster.MagicCritChance, 0, 1), Times(1), Times(caster.MagicCritMultiplier));
    }

    private static int Whole(double amount) => Math.Max(0, CombatRounding.Floor(amount));
}

/// <summary>治疗与挂「屏障」的一下给多少：回几点 HP、几点 MP，挂能挡几点的屏障。这个技能没有的那一样是 0。</summary>
/// <param name="Hp">回几点 HP，还没截到上限。</param>
/// <param name="Mp">回几点 MP，还没截到上限。</param>
/// <param name="Barrier">挂的屏障能挡几点。</param>
public readonly record struct AidAmounts(int Hp, int Mp, int Barrier);
