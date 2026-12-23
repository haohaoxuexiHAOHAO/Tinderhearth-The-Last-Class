using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 掉血那几种生效那一下：按层数分四档，前两档轻、后两档重；拉近时一个游戏像素在屏幕上多占一个（轻）或两个（重）；
/// 触发图都是 32×32，勾了暂无就四张都空着。
/// </summary>
public class StatusTriggerTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(10, 2)]
    [InlineData(11, 3)]
    [InlineData(15, 3)]
    [InlineData(16, 4)]
    [InlineData(999, 4)]
    public void 层数分四档(int layers, int tier)
    {
        Assert.Equal(tier, StatusTrigger.TierOf(layers));
    }

    [Fact]
    public void 前两档轻_后两档重()
    {
        Assert.Equal([false, false, true, true], Enumerable.Range(1, StatusTrigger.Tiers).Select(StatusTrigger.IsHeavy));
    }

    /// <summary>1280×720 的窗口里一个游戏像素平时占 2 个：轻的 1.5 倍、重的 2 倍；1920×1080 里平时占 3 个。</summary>
    [Theory]
    [InlineData(2, false, 1.5)]
    [InlineData(2, true, 2.0)]
    [InlineData(3, false, 4.0 / 3)]
    [InlineData(1, true, 3.0)]
    public void 拉近时一个游戏像素多占一个或两个屏幕像素(int stretchScale, bool heavy, double zoom)
    {
        var factor = StatusTrigger.ZoomFor(stretchScale, heavy);

        Assert.Equal(zoom, factor, 9);
        Assert.Equal(Math.Round(stretchScale * factor), stretchScale * factor, 9);
    }

    [Fact]
    public void 触发图配对了没有一处不对()
    {
        var size = new PixelSize(32, 32);

        Assert.Empty(StatusTrigger.PictureProblems("灼烧", notDrawnYet: true, [null, null, null, null]));
        Assert.Empty(StatusTrigger.PictureProblems("灼烧", notDrawnYet: false, [size, size, size, size]));
    }

    [Fact]
    public void 触发图缺一张_尺寸不对_勾了暂无又配了图_都报出来()
    {
        var size = new PixelSize(32, 32);

        var problems = StatusTrigger.PictureProblems("灼烧", notDrawnYet: false, [size, null, new PixelSize(48, 48), size]);
        var both = StatusTrigger.PictureProblems("灼烧", notDrawnYet: true, [size, null, null, null]);

        Assert.Equal(
            ["灼烧第 2 档没配图 —— 还没画就勾上 Not Drawn Yet（暂无）", "灼烧第 3 档那张图是 48×48，要正好 32×32"],
            problems);
        Assert.Single(both);
    }
}
