using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>战斗里走一格跳一下、站着一起一伏：抬多高按整像素算，落地回到 0，起伏只在两档之间换。</summary>
/// <remarks>
/// 这几样坏了都不报错：落地回不到 0，走完一格人就浮在半空；抬到一半的像素数会把像素格画歪；
/// 起伏的节拍不对，看着像抖。值本身是起步值，这里不判多少合适，只判形状。
/// </remarks>
public class BattleFeelTests
{
    [Fact]
    public void 起步与落地都贴地()
    {
        Assert.Equal(0, BattleFeel.HopRise(0));
        Assert.Equal(0, BattleFeel.HopRise(1));
    }

    [Fact]
    public void 正中跳得最高()
    {
        Assert.Equal(BattleFeel.HopPixels, BattleFeel.HopRise(0.5));
    }

    [Fact]
    public void 前一半往上后一半往下且不出这一段()
    {
        var rises = Enumerable.Range(0, 101).Select(i => BattleFeel.HopRise(i / 100.0)).ToArray();

        Assert.All(rises, rise => Assert.InRange(rise, 0, BattleFeel.HopPixels));
        for (var i = 1; i <= 50; i++)
        {
            Assert.True(rises[i] >= rises[i - 1], $"走到 {i}% 时比前一刻矮了");
        }

        for (var i = 51; i <= 100; i++)
        {
            Assert.True(rises[i] <= rises[i - 1], $"走到 {i}% 时比前一刻高了");
        }
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    public void 超出这一格的按两头算(double progress)
    {
        Assert.Equal(0, BattleFeel.HopRise(progress));
    }

    [Fact]
    public void 站着先贴着再抬起来()
    {
        Assert.Equal(0, BattleFeel.StandRise(0));
        Assert.Equal(0, BattleFeel.StandRise(BattleFeel.StandCycleSeconds * 0.25));
        Assert.Equal(BattleFeel.StandRisePixels, BattleFeel.StandRise(BattleFeel.StandCycleSeconds * 0.75));
    }

    [Fact]
    public void 起伏一回之后从头再来()
    {
        Assert.Equal(0, BattleFeel.StandRise(BattleFeel.StandCycleSeconds * 1.25));
        Assert.Equal(BattleFeel.StandRisePixels, BattleFeel.StandRise(BattleFeel.StandCycleSeconds * 3.75));
    }

    [Fact]
    public void 站着只在两档之间换()
    {
        var rises = Enumerable.Range(0, 240).Select(i => BattleFeel.StandRise(i / 60.0)).Distinct().Order();

        Assert.Equal(new[] { 0, BattleFeel.StandRisePixels }, rises);
    }

    [Fact]
    public void 负的时间抛()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BattleFeel.StandRise(-0.01));
    }
}
