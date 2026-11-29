using Tinderhearth.Rules.Combat;

namespace Tinderhearth.Rules.UI;

/// <summary>瞄准时目标头顶写的那一行：命中几率与不暴击时的伤害，例如「80% 30」。</summary>
/// <remarks>
/// 写的是瞄准时算出来的那一份（<see cref="StrikeOdds"/>），真打时用的也是它，所以写出来的数与打出来的对得上。
/// 伤害写不暴击时的那个数（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。几率写成整数百分比，四舍五入。
/// </remarks>
public static class AimText
{
    private const int PercentScale = 100;

    /// <summary>这一份写成一行。</summary>
    public static string For(StrikeOdds odds)
    {
        ArgumentNullException.ThrowIfNull(odds);
        return $"{Percent(odds.HitChance)}% {odds.Damage}";
    }

    /// <summary>几率写成整数百分比：0.8 是 80，0.955 是 96。</summary>
    public static int Percent(double chance) => (int)Math.Round(chance * PercentScale, MidpointRounding.AwayFromZero);
}
