using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>屏上的时刻：走着的那几处十分钟一跳、往下取，停着的页写到分钟；过了午夜都照钟面从 0:00 写起，25:30 写成 1:30。</summary>
public class ClockDisplayTests
{
    [Theory]
    [InlineData(6, 30, "6:30")]
    [InlineData(14, 27, "14:20")]
    [InlineData(22, 0, "22:00")]
    [InlineData(23, 59, "23:50")]
    [InlineData(24, 5, "0:00")]
    [InlineData(25, 0, "1:00")]
    [InlineData(25, 30, "1:30")]
    public void 十分钟一跳_过了午夜照钟面写(int hour, int minute, string expected)
    {
        Assert.Equal(expected, ClockDisplay.Of(ClockTime.At(hour, minute)));
    }

    [Theory]
    [InlineData(6, 30, "6:30")]
    [InlineData(14, 27, "14:27")]
    [InlineData(22, 5, "22:05")]
    [InlineData(24, 0, "0:00")]
    [InlineData(25, 7, "1:07")]
    [InlineData(27, 30, "3:30")]
    public void 停着的页写到分钟_过了午夜照钟面写(int hour, int minute, string expected)
    {
        Assert.Equal(expected, ClockDisplay.Exact(ClockTime.At(hour, minute)));
    }
}
