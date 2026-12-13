namespace Tinderhearth.Rules.Economy;

/// <summary>一天里要报给玩家的那几个作息时刻（工作区根 desc/经营规则.md 的「作息与熬夜」）。各在几点见 <see cref="DayClock.At"/>。</summary>
public enum DayMoment
{
    /// <summary>22:00：从现在起算熬夜，轻提示一次。</summary>
    LateNight,

    /// <summary>25:00：再提示一次，还有半小时。</summary>
    HalfHourLeft,

    /// <summary>25:30：当天强制结束，进入第二天。</summary>
    ForcedEnd,
}

/// <summary>日内时钟：照现实过去的秒数推世界的时刻，走到作息时刻时报一次。</summary>
/// <remarks>
/// 游戏里 1 小时是现实 1 分钟；22:00、25:00 各提示一次，25:30 当天强制结束（工作区根 desc/经营规则.md 的「时间」与「作息与熬夜」）。
/// 这几个都是 desc 写死的规则，不是要调的数，所以照 <see cref="ClockTime.Wake"/> 与锈月酒馆几点关门
/// （<see cref="Combat.CommissionAcceptance.TavernCloses"/>）的做法写成规则常量，不进配置。
///
/// 这里只管推多少、报什么。什么时候不推归调用方：世界暂停时、睡下到醒来那一段、过门暗下去那一段、战斗区域里，都不交秒数进来。
///
/// 不满一分钟的那几秒攒在这一份时钟里；今天报过哪几个记在世界里（<see cref="WorldState.ReportedMoments"/>），
/// 所以换一份时钟、走出基地再回来，报过的不再报；睡一觉醒来从头算。
/// </remarks>
public sealed class DayClock
{
    /// <summary>现实几秒是游戏里一分钟：游戏里 1 小时是现实 1 分钟。</summary>
    public const double RealSecondsPerMinute = 1.0;

    /// <summary>那几个作息时刻，按先后。</summary>
    /// <remarks>先后写成一张表，不读 <see cref="DayMoment"/> 的声明顺序，理由同 <see cref="Calendar.SeasonOrder"/>；每一个都要在这里恰好出现一次，有测试盯着。</remarks>
    public static readonly IReadOnlyList<DayMoment> Moments = [DayMoment.LateNight, DayMoment.HalfHourLeft, DayMoment.ForcedEnd];

    private double _carrySeconds;

    /// <summary>这一个作息时刻在几点。过了午夜照样往上数，25:30 就是第二天 1:30。</summary>
    public static ClockTime At(DayMoment moment) => moment switch
    {
        DayMoment.LateNight => ClockTime.At(22, 0),
        DayMoment.HalfHourLeft => ClockTime.At(25, 0),
        DayMoment.ForcedEnd => ClockTime.At(25, 30),
        _ => throw new ArgumentOutOfRangeException(nameof(moment), moment, "作息时刻多了一个，这里没有给它几点"),
    };

    /// <summary>
    /// 这一天这样结束算不算熬夜：22:00 起（含 22:00）睡下算，之前睡不算；被强制结束一律算。不分轻重
    /// （工作区根 desc/各类公式计算.md 的「精力」）。
    /// </summary>
    /// <param name="source">这一天是怎么结束的。</param>
    /// <param name="endedAt">结束那一刻是几点。</param>
    public static bool CountsAsLateNight(DayEndSource source, ClockTime endedAt) =>
        source == DayEndSource.ForcedEnd || endedAt.Minutes >= At(DayMoment.LateNight).Minutes;

    /// <summary>
    /// 现实又过了这么多秒：推世界的时刻，推到 25:30 为止；再返回到了点、今天还没报过的作息时刻，按先后，报出去的同时记进世界。
    /// </summary>
    /// <remarks>
    /// 看的是现在几点、今天报过没有，不看这一下跨没跨过：一趟出征结算把时刻推过了 22:00，回来交进来的第一下照样报。
    /// 交 0 秒就是只看不推。
    /// </remarks>
    /// <param name="world">现在算数的那一份世界。</param>
    /// <param name="realSeconds">现实又过了几秒，不得为负。</param>
    public IReadOnlyList<DayMoment> Advance(WorldState world, double realSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!double.IsFinite(realSeconds) || realSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(realSeconds), $"现实过去的秒数不得为负、要是个数，实际 {realSeconds}");
        }

        Push(world, realSeconds);

        List<DayMoment> reached = [];
        foreach (var moment in Moments)
        {
            if (world.Time.Minutes >= At(moment).Minutes && !world.ReportedMoments.Contains(moment))
            {
                world.MarkReported(moment);
                reached.Add(moment);
            }
        }

        return reached;
    }

    /// <summary>攒上这几秒，凑满几分钟就推几分钟；到了 25:30 停住，攒着的也清掉。</summary>
    private void Push(WorldState world, double realSeconds)
    {
        var minutesLeft = At(DayMoment.ForcedEnd).Minutes - world.Time.Minutes;
        if (minutesLeft <= 0)
        {
            _carrySeconds = 0;
            return;
        }

        _carrySeconds += realSeconds;
        var whole = Math.Floor(_carrySeconds / RealSecondsPerMinute);
        if (whole >= minutesLeft)
        {
            world.AdvanceMinutes(minutesLeft);
            _carrySeconds = 0;
            return;
        }

        world.AdvanceMinutes((int)whole);
        _carrySeconds -= whole * RealSecondsPerMinute;
    }
}
