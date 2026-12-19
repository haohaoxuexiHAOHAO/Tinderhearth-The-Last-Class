using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>资源条的填充怎么动：回复时整像素地追、不越过数值；扣减时当场落到新的长度，不留一截。</summary>
/// <remarks>
/// 这几样坏了都不报错：越过数值只表现为条头抖一下，扣减时慢慢落下去只表现为这一下掉了多少读不出来。
/// 速度是当场编的，取二的幂好让每一帧走几像素算得准：每秒 64 像素、一帧 1/64 秒，一帧正好走一像素。
/// </remarks>
public class GaugeChaseTests
{
    private const double Speed = 64;
    private const double Frame = 1.0 / 64;

    private static GaugeChase At(int length) => new(new GaugeChaseSettings(Speed), length);

    private static void Run(GaugeChase chase, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            chase.Advance(Frame);
        }
    }

    [Fact]
    public void 开始时停在给的长度上()
    {
        var chase = At(10);

        Assert.Equal(10, chase.Fill);
        Assert.True(chase.Settled);
    }

    [Fact]
    public void 回复时每帧走一像素走到数值就停()
    {
        var chase = At(10);
        chase.Retarget(40);

        Run(chase, 1);
        Assert.Equal(11, chase.Fill);
        Run(chase, 28);
        Assert.Equal(39, chase.Fill);
        Run(chase, 1);
        Assert.Equal(40, chase.Fill);
        Assert.True(chase.Settled);

        // 数值不变之后它停在数值上。
        Run(chase, 10);
        Assert.Equal(40, chase.Fill);
    }

    [Fact]
    public void 一帧隔得很久也不越过数值()
    {
        var chase = At(10);
        chase.Retarget(40);

        chase.Advance(10);

        Assert.Equal(40, chase.Fill);
        Assert.True(chase.Settled);
    }

    [Fact]
    public void 慢的时候攒够一像素才走()
    {
        // 每秒 32 像素，一帧半像素：第一帧不动，第二帧走一像素。
        var chase = new GaugeChase(new GaugeChaseSettings(Speed / 2), 10);
        chase.Retarget(20);

        Run(chase, 1);
        Assert.Equal(10, chase.Fill);
        Run(chase, 1);
        Assert.Equal(11, chase.Fill);
    }

    [Fact]
    public void 扣减时当场落到新的长度不留一截()
    {
        var chase = At(40);
        chase.Retarget(25);

        Assert.Equal(25, chase.Fill);
        Assert.True(chase.Settled);

        Run(chase, 10);
        Assert.Equal(25, chase.Fill);
    }

    [Fact]
    public void 追的途中挨一下落到新的长度_再回复从那里追()
    {
        var chase = At(10);
        chase.Retarget(40);
        Run(chase, 10);
        Assert.Equal(20, chase.Fill);

        // 比现在画的短：当场落下去，原来要追到的 40 不再追。
        chase.Retarget(15);
        Assert.Equal(15, chase.Fill);
        Assert.True(chase.Settled);

        // 比现在画的长、比原来要追的短：从现在的位置接着追，不跳。
        chase.Retarget(30);
        Run(chase, 1);
        Assert.Equal(16, chase.Fill);
        Run(chase, 14);
        Assert.Equal(30, chase.Fill);
        Assert.True(chase.Settled);
    }

    [Fact]
    public void 追的途中数值降到画的长度之上_照旧追到新的数值()
    {
        var chase = At(10);
        chase.Retarget(40);
        Run(chase, 10);

        chase.Retarget(25);

        Assert.Equal(20, chase.Fill);
        Run(chase, 5);
        Assert.Equal(25, chase.Fill);
        Assert.True(chase.Settled);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void 速度不大于零就抛(double speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GaugeChaseSettings(speed));
    }

    [Fact]
    public void 负长度与负时间都抛()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => At(-1));

        var chase = At(10);
        Assert.Throws<ArgumentOutOfRangeException>(() => chase.Retarget(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => chase.Advance(-Frame));
    }
}
