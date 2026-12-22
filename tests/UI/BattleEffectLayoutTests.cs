using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>特效摆在哪：横着居中在脚底上、竖着居中在身子正中，落在整像素上；身后的排在同一行的人之前，身前的排在他之后、下一行之前。</summary>
public class BattleEffectLayoutTests
{
    private const int HeadHeight = 32;

    [Fact]
    public void 屏障的中间那一段正好是他那一格_下边落在脚底()
    {
        var (x, y) = BattleEffectLayout.TopLeft(new PixelSize(48, 32), HeadHeight);
        Assert.Equal((-24, -32), (x, y));

        // 画布第 16 到 31 列是空的：落在 -8 到 7，就是脚底那一格（一格 16 像素，脚底在下边正中）。
        var tile = UIMetrics.BaseUnit;
        Assert.Equal(-(tile / 2), x + 16);
        Assert.Equal((tile / 2) - 1, x + 31);
    }

    [Fact]
    public void 防御那面盾居中在身子正中_奇数往上取整()
    {
        var (x, y) = BattleEffectLayout.TopLeft(new PixelSize(20, 21), HeadHeight);
        Assert.Equal((-10, -26), (x, y));
        Assert.Equal(-HeadHeight / 2, y + (21 / 2));
    }

    [Fact]
    public void 身后排在同一行之前_身前排在之后_都不挪到别的行()
    {
        Assert.Equal(-1, BattleEffectLayout.SortBias(EffectLayer.Behind));
        Assert.Equal(1, BattleEffectLayout.SortBias(EffectLayer.Front));
        Assert.True(Math.Abs(BattleEffectLayout.SortBias(EffectLayer.Front)) < UIMetrics.BaseUnit);
        Assert.Throws<ArgumentOutOfRangeException>(() => BattleEffectLayout.SortBias(EffectLayer.NotSet));
    }
}
