namespace Tinderhearth.Rules.Progression;

/// <summary>一个技能给点的那个人回多少：他 HP 上限与 MP 上限的几成（工作区根 desc/技能.md 紧急治疗那一行的写法）。</summary>
/// <remarks>
/// 回的量之后乘施放者的魔法攻击、会魔法暴击（desc/各类公式计算.md 的「伤害」与「暴击」），回到上限为止，算在
/// <see cref="Combat.AidOdds"/>。比例是内容，调一个技能只改数据。比例写小数，0.25 就是 25%。
/// </remarks>
public sealed record SkillHeal
{
    /// <summary>回他 HP 上限的几成；不回 HP 的写 0。</summary>
    public required double HpRatio
    {
        get;
        init => field = Ratio(value, nameof(HpRatio));
    }

    /// <summary>回他 MP 上限的几成；不回 MP 的写 0。</summary>
    public required double MpRatio
    {
        get;
        init => field = Ratio(value, nameof(MpRatio));
    }

    /// <summary>几格之间对不上的地方，一处一句；对得上就一句都没有。</summary>
    internal IEnumerable<string> Mismatches()
    {
        if (HpRatio == 0 && MpRatio == 0)
        {
            yield return "治疗的两样都是 0：HP 与 MP 都不回";
        }
    }

    private static double Ratio(double value, string field) => double.IsFinite(value) && value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(field, $"技能治疗的 {field} 要是不小于 0 的数，实际 {value}");
}
