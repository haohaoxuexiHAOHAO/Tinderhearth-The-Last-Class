using System.Globalization;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.UI;

/// <summary>右上角那一块写的四行，从上到下：季节与第几天、天气、时刻、钱。</summary>
/// <remarks>
/// 临时排的四行字：那一块是作者画的上层件，画好之后照它换（设计仓台账 ART-43），季节与天气的图标跟着设计仓台账 UI-51。
/// 天气还没有，那一行先写暂无。时刻照屏上的写法（<see cref="ClockDisplay"/>），钱照 <see cref="MoneyText"/>。
/// 字在文本表里，这里只挑哪几句、填进哪几个数。
/// </remarks>
/// <param name="Date">季节与第几天，例如「春季 第 3 天」。</param>
/// <param name="Weather">天气。</param>
/// <param name="Time">时刻，十分钟一跳。</param>
/// <param name="Money">主角钱包里有多少。</param>
public sealed record DayPanelLines(string Date, string Weather, string Time, string Money)
{
    /// <summary>一共几行。</summary>
    public const int RowCount = 4;

    /// <summary>季节与第几天那一行，依次填季节名、这一季的第几天。</summary>
    public const string DateKey = "ui.hud.date";

    /// <summary>天气那一行：天气还没有时写这一句。</summary>
    public const string WeatherNoneKey = "ui.hud.weather_none";

    /// <summary>精力那一条的名字：不画在屏上，给视图模型那一格（<see cref="HudGauge.Label"/>）。</summary>
    public const string VigorLabelKey = "ui.hud.vigor";

    /// <summary>从上到下那四行。</summary>
    public IReadOnlyList<string> InOrder => [Date, Weather, Time, Money];

    /// <summary>这几行与精力那一条的名字要在文本表里有的那几条，季节名一季一条，钱的写法跟着 <see cref="MoneyText"/>。</summary>
    public static IReadOnlyList<string> TextKeys =>
        [DateKey, WeatherNoneKey, VigorLabelKey, .. Economy.Calendar.SeasonOrder.Select(WakeReport.SeasonKey), .. MoneyText.TextKeys];

    /// <summary>这一刻的世界在右上角那一块写成什么。</summary>
    public static DayPanelLines Of(WorldState world, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(text);
        var template = text[DateKey];
        string date;
        try
        {
            date = string.Format(CultureInfo.InvariantCulture, template, text[WakeReport.SeasonKey(world.Date.Season)], world.Date.Day);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{DateKey}」那一条的占位写错了（「{template}」，要填 2 个）：{e.Message}", e);
        }

        return new DayPanelLines(date, text[WeatherNoneKey], ClockDisplay.Of(world.Time), MoneyText.Of(world.Wallet.Copper, text));
    }
}
