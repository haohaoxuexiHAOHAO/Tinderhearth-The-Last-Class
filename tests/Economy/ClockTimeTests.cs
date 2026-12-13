using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>一天里的几点：醒来是 6:30，只往后推，过了午夜照样往上数（工作区根 desc/经营规则.md 的「作息与熬夜」）。</summary>
public class ClockTimeTests
{
    [Fact]
    public void 醒来是六点半()
    {
        Assert.Equal((6, 30), (ClockTime.Wake.Hour, ClockTime.Wake.Minute));
        Assert.Equal("6:30", ClockTime.Wake.ToString());
    }

    [Theory]
    [InlineData(0, "6:30")]
    [InlineData(5, "11:30")]
    [InlineData(19, "25:30")]
    public void 往后推几小时_过了午夜照样往上数(int hours, string expected)
    {
        Assert.Equal(expected, ClockTime.Wake.PlusHours(hours).ToString());
    }

    [Theory]
    [InlineData(0, "6:30")]
    [InlineData(90, "8:00")]
    [InlineData(1140, "25:30")]
    public void 往后推几分钟_过了午夜照样往上数(int minutes, string expected)
    {
        Assert.Equal(expected, ClockTime.Wake.PlusMinutes(minutes).ToString());
    }

    [Fact]
    public void 时刻只往后推()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClockTime.Wake.PlusHours(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ClockTime.Wake.PlusMinutes(-1));
    }

    [Theory]
    [InlineData(6, 60)]
    [InlineData(6, -1)]
    [InlineData(-1, 0)]
    public void 几点几分写错了被拒(int hour, int minute)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClockTime.At(hour, minute));
    }

    [Fact]
    public void 分钟数不得为负()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClockTime(-1));
    }
}
