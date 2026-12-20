using System.Globalization;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 瞄准时头顶写的那一行：打人的写命中几率与不暴击时一下的伤害，例如「80% 30」，打几下的再写下数，例如「80% 12×3」；
/// 治疗写回几点 HP 与 MP，例如「HP+45 MP+4」；挂屏障的写放完能挡几点，例如「挡 45」。
/// </summary>
/// <remarks>
/// 写的是瞄准时算出来的那一份（<see cref="StrikeOdds"/>、<see cref="Battle.PreviewAid"/>），真放时用的也是它，所以写出来的数与放出来的对得上。
/// 伤害与治疗都写不暴击时的那个数（工作区根 desc/战斗规则.md 的「画面上一直显示的」、desc/各类公式计算.md 的「暴击」）；
/// 治疗写回到上限为止真回得了的那几点。几率写整数百分比（<see cref="StrikeOdds.HitPercent"/>），真打时与掷出的数比的、日志里记的也是这一个数。
/// 下数前面那个乘号像素字体里有；字体里没有的字形（比如 U+2212 那个负号）不许出现在这里。治疗与屏障那几句在文本表里（<see cref="BattleScreenText"/>）。
/// </remarks>
public static class AimText
{
    /// <summary>下数前面那个乘号。</summary>
    public const string TimesMark = "×";

    /// <summary>这一份写成一行：打一下的只写几率与伤害，打几下的后面跟乘号与下数。</summary>
    /// <param name="odds">一下的那一份。</param>
    /// <param name="hits">打几下，至少 1。</param>
    public static string For(StrikeOdds odds, int hits)
    {
        ArgumentNullException.ThrowIfNull(odds);
        ArgumentOutOfRangeException.ThrowIfLessThan(hits, 1);
        var line = $"{odds.HitPercent}% {odds.Damage}";
        return hits == 1 ? line : $"{line}{TimesMark}{hits}";
    }

    /// <summary>
    /// 瞄准这个技能时，谁头顶写什么：打得着、给得着的每个人各写一行。范围不只一个人的技能，鼠标指着一个打得着的人时，
    /// 只写点下去会被打到的那几个，会被打到的人就靠这几行认出来。不打人、不治疗也不挂屏障的技能谁都不写。
    /// </summary>
    /// <param name="battle">那一场：轮到的那个人放这个技能。</param>
    /// <param name="skill">瞄准的那个技能，要是轮到的那个人会的。</param>
    /// <param name="hovered">鼠标指着哪一格；没指着格子是 <c>null</c>。</param>
    /// <param name="text">文本表：治疗与屏障那几句从它取。</param>
    public static IReadOnlyList<(Combatant Target, string Text)> Lines(
        Battle battle, SkillDefinition skill, GridCell? hovered, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(text);
        List<Combatant> aimable = [.. battle.Combatants.Where(c => c.OccupiesCell && battle.RefusalFor(skill, c) is null)];
        if (skill.Damage is not { } damage)
        {
            return
            [
                .. aimable
                    .Select(target => (Target: target, Preview: battle.PreviewAid(skill, target)))
                    .Where(line => line.Preview is not null)
                    .Select(line => (line.Target, AidText(skill, line.Preview!.Value, text))),
            ];
        }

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

    /// <summary>治疗与挂屏障的那一行：回几点 HP 与 MP（技能本来就不回的那一样不写，回满了的那一样写 0），放完能挡几点；两样都有的空一格连着写。</summary>
    private static string AidText(SkillDefinition skill, AidOn preview, TextCatalog text)
    {
        List<string> parts = [];
        if (skill.Heal is { } heal)
        {
            parts.Add((heal.HpRatio > 0, heal.MpRatio > 0) switch
            {
                (true, true) => Format(text, BattleScreenText.AimHealKey, preview.Hp, preview.Mp),
                (true, false) => Format(text, BattleScreenText.AimHealHpKey, preview.Hp),
                _ => Format(text, BattleScreenText.AimHealMpKey, preview.Mp),
            });
        }

        if (skill.Barrier is not null)
        {
            parts.Add(Format(text, BattleScreenText.BlocksKey, preview.Barrier));
        }

        return string.Join(" ", parts);
    }

    private static string Format(TextCatalog text, string key, params object[] values) =>
        string.Format(CultureInfo.InvariantCulture, text[key], values);
}
