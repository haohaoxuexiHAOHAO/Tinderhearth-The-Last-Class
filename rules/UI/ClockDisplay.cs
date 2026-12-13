using System.Globalization;
using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.UI;

/// <summary>屏上的时刻怎么写：过了午夜照钟面从 0:00 写起；走着的那几处十分钟一跳，停着的页写到分钟。</summary>
/// <remarks>
/// 规则层的时刻过了午夜照样往上数（<see cref="ClockTime"/>），25:30 是那张作息表上的记法；屏上照钟面写，写成 1:30。
///
/// 抬头显示、上床那一问与到点那两句提示照 <see cref="Of"/> 写，十分钟一跳：时刻一秒走一分钟，个位一直在跳，看着晃眼，
/// 几点几分也不用准到一分钟。上床那一问开着时抬头显示还在，两处要写得一样。
///
/// 委托板、准备页与结算那一屏照 <see cref="Exact"/> 写到分钟：那几页开着时世界停着，个位不跳；回不回得来按分钟判，
/// 往下取到十分钟会写出「回来就 22:00 了，最晚 22:00 回来」这种自相矛盾的话（真回来是 22:05）。
/// 那几页开着时屏上没有抬头显示，两种写法不会同时在屏上。
/// </remarks>
public static class ClockDisplay
{
    /// <summary>走着的那几处几分钟一跳。</summary>
    public const int StepMinutes = 10;

    /// <summary>走着的那几处写成什么：往下取到十分钟，点数按钟面写，例如 14:27 写成「14:20」，25:30 写成「1:30」。</summary>
    public static string Of(ClockTime time) => Face(time.Minutes - (time.Minutes % StepMinutes));

    /// <summary>停着的页上写成什么：写到分钟，点数按钟面写，例如 14:27 写成「14:27」，25:07 写成「1:07」。</summary>
    public static string Exact(ClockTime time) => Face(time.Minutes);

    /// <summary>从这一天零点数起的分钟数照钟面写：过了午夜从 0 点写起。</summary>
    private static string Face(int minutes)
    {
        var hour = minutes / ClockTime.MinutesPerHour % 24;
        var minute = minutes % ClockTime.MinutesPerHour;
        return string.Create(CultureInfo.InvariantCulture, $"{hour}:{minute:00}");
    }
}
