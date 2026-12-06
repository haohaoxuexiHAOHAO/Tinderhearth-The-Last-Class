using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.UI;

/// <summary>瞄准时头顶写的那一行：命中几率与不暴击时一下的伤害，例如「80% 30」；打几下的再写下数，例如「80% 12×3」。</summary>
/// <remarks>
/// 写的是瞄准时算出来的那一份（<see cref="StrikeOdds"/>），真打时用的也是它，所以写出来的数与打出来的对得上。
/// 伤害写不暴击时一下的那个数（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。几率写成整数百分比，四舍五入。
/// 下数前面那个乘号像素字体里有；字体里没有的字形（比如 U+2212 那个负号）不许出现在这里。
/// </remarks>
public static class AimText
{
    /// <summary>下数前面那个乘号。</summary>
    public const string TimesMark = "×";

    private const int PercentScale = 100;

    /// <summary>这一份写成一行：打一下的只写几率与伤害，打几下的后面跟乘号与下数。</summary>
    /// <param name="odds">一下的那一份。</param>
    /// <param name="hits">打几下，至少 1。</param>
    public static string For(StrikeOdds odds, int hits)
    {
        ArgumentNullException.ThrowIfNull(odds);
        ArgumentOutOfRangeException.ThrowIfLessThan(hits, 1);
        var line = $"{Percent(odds.HitChance)}% {odds.Damage}";
        return hits == 1 ? line : $"{line}{TimesMark}{hits}";
    }

    /// <summary>
    /// 瞄准这个技能时，谁头顶写什么：打得着的每个人各写一行。范围不只一个人的技能，鼠标指着一个打得着的人时，
    /// 只写点下去会被打到的那几个，会被打到的人就靠这几行认出来。不造成伤害的技能谁都不写。
    /// </summary>
    /// <param name="battle">那一场：轮到的那个人放这个技能。</param>
    /// <param name="skill">瞄准的那个技能，要是轮到的那个人会的。</param>
    /// <param name="hovered">鼠标指着哪一格；没指着格子是 <c>null</c>。</param>
    public static IReadOnlyList<(Combatant Target, string Text)> Lines(Battle battle, SkillDefinition skill, GridCell? hovered)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(skill);
        if (skill.Damage is not { } damage)
        {
            return [];
        }

        List<Combatant> aimable = [.. battle.Combatants.Where(c => c.OccupiesCell && battle.RefusalFor(skill, c) is null)];
        IReadOnlyList<Combatant> shown = skill.Area != SkillArea.Single && aimable.FirstOrDefault(c => c.Cell == hovered) is { } pointed
            ? battle.StruckBy(skill, pointed)
            : aimable;
        return
        [
            .. shown
                .Select(target => (Target: target, Odds: battle.Preview(skill, target)))
                .Where(line => line.Odds is not null)
                .Select(line => (line.Target, For(line.Odds!, damage.Hits))),
        ];
    }

    /// <summary>几率写成整数百分比：0.8 是 80，0.955 是 96。</summary>
    public static int Percent(double chance) => (int)Math.Round(chance * PercentScale, MidpointRounding.AwayFromZero);
}
