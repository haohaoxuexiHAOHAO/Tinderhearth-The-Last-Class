using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 走到作息时刻时屏上说什么：22:00 与 25:00 各是即时提示那一行的一句，25:30 是主角头顶气泡里自语的一句，从几句里随机挑
/// （工作区根 desc/经营规则.md 的「作息与熬夜」与「气泡与正式对话」）；还有上床时问的那一句。
/// </summary>
/// <remarks>
/// 字在代码仓 data/text/ 下的文本表里，这里只有键；有一条测试核工程里那一份一条不缺。两句提示里的几点由代码填，
/// 照屏上的写法（<see cref="ClockDisplay"/>），所以 25:00 那一句写的是 1:00。
/// 自语那一句随季节、疲劳与当天的事变化（desc 同一节）还没有，现在只从这几句里挑。
/// </remarks>
public static class DayNotices
{
    /// <summary>22:00 那一句，填几点。</summary>
    public const string LateNightKey = "ui.notice.late_night";

    /// <summary>25:00 那一句，填几点。</summary>
    public const string HalfHourLeftKey = "ui.notice.half_hour_left";

    /// <summary>25:30 主角自语的那几句，挑一句。</summary>
    public static readonly IReadOnlyList<string> ForcedEndLineKeys =
        ["bubble.forced_end.1", "bubble.forced_end.2", "bubble.forced_end.3"];

    /// <summary>上床那一问，填现在几点。</summary>
    public const string BedQuestionKey = "ui.bed.ask";

    /// <summary>上床那一问的确认按钮：睡下去。</summary>
    public const string BedYesKey = "ui.bed.yes";

    /// <summary>上床那一问的取消按钮：接着玩。</summary>
    public const string BedNoKey = "ui.bed.no";

    /// <summary>上面那几条键，给核文本表用。</summary>
    public static IReadOnlyList<string> TextKeys =>
        [LateNightKey, HalfHourLeftKey, .. ForcedEndLineKeys, BedQuestionKey, BedYesKey, BedNoKey];

    /// <summary>上床那一问：「现在是 14:20，需要休息吗？」，几点照屏上的写法（设计仓 design/界面系统.md 的「二次确认」一节）。</summary>
    public static string BedQuestion(ClockTime now, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Format(text, BedQuestionKey, ClockDisplay.Of(now));
    }

    /// <summary>走到这一刻时即时提示那一行写什么；25:30 那一刻不出提示（主角自语那一句另由 <see cref="ForcedEndLine"/> 给），是 <c>null</c>。</summary>
    public static string? NoticeFor(DayMoment moment, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var key = moment switch
        {
            DayMoment.LateNight => LateNightKey,
            DayMoment.HalfHourLeft => HalfHourLeftKey,
            DayMoment.ForcedEnd => null,
            _ => throw new ArgumentOutOfRangeException(nameof(moment), moment, "作息时刻多了一个，这里没有给它一句"),
        };
        return key is null ? null : Format(text, key, ClockDisplay.Of(DayClock.At(moment)));
    }

    /// <summary>25:30 主角自语的那一句：挑第几句由调用方掷（在 0 到句数之间，不含句数）。</summary>
    public static string ForcedEndLine(TextCatalog text, int pick)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(pick);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pick, ForcedEndLineKeys.Count);
        return text[ForcedEndLineKeys[pick]];
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
