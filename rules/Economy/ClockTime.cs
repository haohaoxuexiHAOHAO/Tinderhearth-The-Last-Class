using System.Globalization;

namespace Tinderhearth.Rules.Economy;

/// <summary>一天里的几点：从这一天零点数起的分钟数。过了午夜照样往上数，25:30 就是第二天 1:30。</summary>
/// <remarks>
/// 一天从醒来那一刻算起，到睡下为止都还是这一天，所以过了午夜不从 0 重数（工作区根 desc/经营规则.md 的「作息与熬夜」）。
/// 醒来那一刻是规则常量，不是要调的数，所以不进配置。
/// </remarks>
public readonly record struct ClockTime
{
    /// <summary>一小时几分钟。</summary>
    public const int MinutesPerHour = 60;

    public ClockTime(int minutes)
    {
        Minutes = minutes >= 0
            ? minutes
            : throw new ArgumentOutOfRangeException(nameof(minutes), $"一天里的几点从零点数起，不得为负，实际 {minutes} 分钟");
    }

    /// <summary>醒来那一刻：6:30，在自己床上醒来（工作区根 desc/经营规则.md 的「作息与熬夜」）。那张表上别的几刻在 <see cref="DayClock"/>。</summary>
    public static ClockTime Wake => At(6, 30);

    /// <summary>从零点数起的分钟数。</summary>
    public int Minutes { get; }

    /// <summary>几点，过了午夜照样往上数（25 就是第二天 1 点）。</summary>
    public int Hour => Minutes / MinutesPerHour;

    /// <summary>几分。</summary>
    public int Minute => Minutes % MinutesPerHour;

    /// <summary>几点几分。分钟要在 0 到 59 之间。</summary>
    public static ClockTime At(int hour, int minute) =>
        hour >= 0 && minute is >= 0 and < MinutesPerHour
            ? new ClockTime((hour * MinutesPerHour) + minute)
            : throw new ArgumentOutOfRangeException(nameof(minute), $"几点几分写成 {hour}:{minute}，点不得为负、分要在 0 到 59 之间");

    /// <summary>往后推几小时。</summary>
    public ClockTime PlusHours(int hours) =>
        hours >= 0
            ? new ClockTime(checked(Minutes + (hours * MinutesPerHour)))
            : throw new ArgumentOutOfRangeException(nameof(hours), $"时刻只往后推，实际要推 {hours} 小时");

    /// <summary>往后推几分钟。</summary>
    public ClockTime PlusMinutes(int minutes) =>
        minutes >= 0
            ? new ClockTime(checked(Minutes + minutes))
            : throw new ArgumentOutOfRangeException(nameof(minutes), $"时刻只往后推，实际要推 {minutes} 分钟");

    /// <summary>写成「6:30」「22:00」这样。</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Hour}:{Minute:00}");
}
