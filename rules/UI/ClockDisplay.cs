using System.Globalization;
using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.UI;

/// <summary>屏上的时刻怎么写：十分钟一跳，过了午夜从 0:00 写起。抬头显示、上床那一问与到点那两句提示都照它写。</summary>
/// <remarks>
/// 规则层的时刻过了午夜照样往上数（<see cref="ClockTime"/>），25:30 是那张作息表上的记法；屏上照钟面写，写成 1:30。
/// 十分钟一跳是表现上的取舍：时刻一秒走一分钟，个位一直在跳，看着晃眼，几点几分也不用准到一分钟。
/// </remarks>
public static class ClockDisplay
{
    /// <summary>屏上的时刻几分钟一跳。</summary>
    public const int StepMinutes = 10;

    /// <summary>这一刻在屏上写成什么：往下取到十分钟，点数按钟面写，例如 14:27 写成「14:20」，25:30 写成「1:30」。</summary>
    public static string Of(ClockTime time)
    {
        var shown = time.Minutes - (time.Minutes % StepMinutes);
        var hour = shown / ClockTime.MinutesPerHour % 24;
        var minute = shown % ClockTime.MinutesPerHour;
        return string.Create(CultureInfo.InvariantCulture, $"{hour}:{minute:00}");
    }
}
