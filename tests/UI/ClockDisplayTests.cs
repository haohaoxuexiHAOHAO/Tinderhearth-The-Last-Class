using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>屏上的时刻：十分钟一跳，往下取；过了午夜照钟面从 0:00 写起，25:30 写成 1:30。</summary>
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
}
