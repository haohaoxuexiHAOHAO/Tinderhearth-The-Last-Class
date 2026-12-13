using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 日内时钟：游戏里 1 小时是现实 1 分钟，过了午夜接着走；22:00、25:00 各报一次，25:30 报到点、停在那一刻；
/// 一天各报一次，睡一觉从头算（工作区根 desc/经营规则.md 的「时间」与「作息与熬夜」）。
/// </summary>
public class DayClockTests
{
    /// <summary>一份醒来那一刻的世界。</summary>
    private static WorldState Morning() =>
        TestWorlds.On(new GameDate(1, Season.Spring, 3), PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

    /// <summary>一份停在这一刻的世界：从醒来那一刻往后推过来，路上一个作息时刻都没报。</summary>
    private static WorldState At(int hour, int minute)
    {
        var world = Morning();
        world.AdvanceMinutes(ClockTime.At(hour, minute).Minutes - ClockTime.Wake.Minutes);
        return world;
    }

    [Fact]
    public void 走现实六十秒是一小时()
    {
        var world = Morning();

        new DayClock().Advance(world, 60);

        Assert.Equal(ClockTime.At(7, 30), world.Time);
    }

    /// <summary>一帧交一点：不满一分钟的攒着，攒够六十秒照样是一小时。步长都是二进制里写得准的数，免得加出来差一丝。</summary>
    [Theory]
    [InlineData(1.0, 60)]
    [InlineData(0.5, 120)]
    [InlineData(0.25, 240)]
    public void 一帧一帧走_攒够六十秒也是一小时(double step, int frames)
    {
        var world = Morning();
        var clock = new DayClock();

        for (var i = 0; i < frames; i++)
        {
            clock.Advance(world, step);
        }

        Assert.Equal(ClockTime.At(7, 30), world.Time);
    }

    [Fact]
    public void 不满一分钟的几秒攒着_凑满一分钟才推()
    {
        var world = Morning();
        var clock = new DayClock();

        clock.Advance(world, 0.75);
        var before = world.Time;
        clock.Advance(world, 0.25);

        Assert.Equal(ClockTime.Wake, before);
        Assert.Equal(ClockTime.At(6, 31), world.Time);
    }

    [Fact]
    public void 过了午夜接着走_不归零()
    {
        var world = At(23, 30);

        new DayClock().Advance(world, 90);

        Assert.Equal((25, 0), (world.Time.Hour, world.Time.Minute));
        Assert.Equal("25:00", world.Time.ToString());
    }

    /// <summary>21:59 还不报；走到 22:00 报一次，往后不再报；走到 25:00 再报一次。</summary>
    [Fact]
    public void 二十二点与二十五点各报一次()
    {
        var world = At(21, 59);
        var clock = new DayClock();

        var at2159 = clock.Advance(world, 0);
        var at2200 = clock.Advance(world, 1);
        var at2300 = clock.Advance(world, 60);
        var at2500 = clock.Advance(world, 120);
        var at2510 = clock.Advance(world, 10);

        Assert.Empty(at2159);
        Assert.Equal([DayMoment.LateNight], at2200);
        Assert.Empty(at2300);
        Assert.Equal([DayMoment.HalfHourLeft], at2500);
        Assert.Empty(at2510);
        Assert.Equal(ClockTime.At(25, 10), world.Time);
    }

    /// <summary>走到 25:30 报到点；再往后交多少秒都停在 25:30，也不再报。</summary>
    [Fact]
    public void 到二十五点半报到点_之后停住不再报()
    {
        var world = At(25, 20);
        var clock = new DayClock();
        clock.Advance(world, 0);

        var reached = clock.Advance(world, 600);
        var after = clock.Advance(world, 60);

        Assert.Equal([DayMoment.ForcedEnd], reached);
        Assert.Empty(after);
        Assert.Equal(DayClock.At(DayMoment.ForcedEnd), world.Time);
    }

    /// <summary>一下交了好几个小时：停在 25:30，路上走到的几个按先后都报。</summary>
    [Fact]
    public void 一下走过好几个时刻_按先后都报_停在二十五点半()
    {
        var world = At(21, 0);

        var reached = new DayClock().Advance(world, 300);

        Assert.Equal([DayMoment.LateNight, DayMoment.HalfHourLeft, DayMoment.ForcedEnd], reached);
        Assert.Equal(DayClock.At(DayMoment.ForcedEnd), world.Time);
    }

    /// <summary>一趟出征结算把时刻推到了 22:30：回来交进来的第一下照样报 22:00 那一句，交 0 秒不推时刻。</summary>
    [Fact]
    public void 出征把时刻推过二十二点_回来第一下照样报()
    {
        var world = Morning();
        world.AdvanceHours(16);

        var reached = new DayClock().Advance(world, 0);

        Assert.Equal([DayMoment.LateNight], reached);
        Assert.Equal(ClockTime.At(22, 30), world.Time);
    }

    /// <summary>今天报过哪几个记在世界里：换一份时钟（走出基地再回来就是这样），报过的不再报。</summary>
    [Fact]
    public void 换一份时钟_今天报过的不再报()
    {
        var world = At(21, 59);
        new DayClock().Advance(world, 1);

        var again = new DayClock().Advance(world, 0);

        Assert.Empty(again);
        Assert.Contains(DayMoment.LateNight, world.ReportedMoments);
    }

    /// <summary>醒来那一下清空今天报过的：第二天走到 22:00 又报一次。</summary>
    [Fact]
    public void 睡一觉醒来从头算()
    {
        var world = At(21, 59);
        var clock = new DayClock();
        clock.Advance(world, 1);

        world.WakeUp();
        var morning = world.ReportedMoments.ToList();
        world.AdvanceMinutes(ClockTime.At(21, 59).Minutes - ClockTime.Wake.Minutes);
        var reached = clock.Advance(world, 1);

        Assert.Empty(morning);
        Assert.Equal([DayMoment.LateNight], reached);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void 现实秒数为负或不是个数被拒_时刻不动(double seconds)
    {
        var world = Morning();

        Assert.Throws<ArgumentOutOfRangeException>(() => new DayClock().Advance(world, seconds));
        Assert.Equal(ClockTime.Wake, world.Time);
    }

    /// <summary>作息时刻在 desc 那张表上写的那几点。</summary>
    [Theory]
    [InlineData(DayMoment.LateNight, "22:00")]
    [InlineData(DayMoment.HalfHourLeft, "25:00")]
    [InlineData(DayMoment.ForcedEnd, "25:30")]
    public void 作息时刻在那几点(DayMoment moment, string expected)
    {
        Assert.Equal(expected, DayClock.At(moment).ToString());
    }

    /// <summary>先后那张表里每一个作息时刻恰好出现一次，几点一个比一个晚，都在醒来之后。</summary>
    [Fact]
    public void 作息时刻按先后_每一个恰好出现一次()
    {
        var minutes = DayClock.Moments.Select(m => DayClock.At(m).Minutes).ToList();

        Assert.Equal(Enum.GetValues<DayMoment>().Order(), DayClock.Moments.Order());
        Assert.Equal(minutes.Order(), minutes);
        Assert.Equal(minutes.Count, minutes.Distinct().Count());
        Assert.All(minutes, m => Assert.True(m > ClockTime.Wake.Minutes, $"有一个作息时刻（{m} 分）不在醒来之后"));
    }
}
