using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 特效摆在哪：横着居中在脚底上、竖着居中在身子正中，落在整像素上；身后的排在同一行的人之前，身前的排在他之后、下一行之前。
/// 叠上别人时整段变淡，画了的像素落在同一处才算叠上。
/// </summary>
public class BattleEffectLayoutTests
{
    private const int HeadHeight = 32;
    private const double Faded = 0.5;
    private static readonly int Tile = UIMetrics.BaseUnit;

    /// <summary>照屏障那一张的样子：48×32，左右两道弧各 16 列，中间空着的 16 列正好是他那一格。</summary>
    private static readonly PixelMask Barrier = PixelMaskTests.Mask(
        [.. Enumerable.Repeat(new string('#', 16) + new string('.', 16) + new string('#', 16), 32)]);

    /// <summary>屏障摆在脚底在 (0,0) 的那个人身上。</summary>
    private static readonly PixelPoint BarrierAt = At(BattleEffectLayout.TopLeft(new PixelSize(48, 32), HeadHeight));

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

    [Fact]
    public void 左边或右边一格站着人_屏障整段变淡()
    {
        Assert.Equal(Faded, BattleEffectLayout.Opacity(Barrier, BarrierAt, [Person(-Tile, 0)], Faded));
        Assert.Equal(Faded, BattleEffectLayout.Opacity(Barrier, BarrierAt, [Person(Tile, 0)], Faded));
    }

    [Fact]
    public void 正上方一格的人落在屏障中间空着的那一段_不变淡()
    {
        Assert.Equal(1, BattleEffectLayout.Opacity(Barrier, BarrierAt, [Person(0, -Tile)], Faded));
    }

    [Fact]
    public void 隔一格站着的人画布交着但没叠上_不变淡()
    {
        // 小人画布 32 宽，比他那一格宽，隔一格的人画布伸到弧上；画了的那几列够不着。
        Assert.Equal(1, BattleEffectLayout.Opacity(Barrier, BarrierAt, [Person(-2 * Tile, 0)], Faded));
    }

    [Fact]
    public void 没有别人不变淡_几个人里叠上一个就变淡()
    {
        Assert.Equal(1, BattleEffectLayout.Opacity(Barrier, BarrierAt, [], Faded));
        Assert.Equal(
            Faded,
            BattleEffectLayout.Opacity(Barrier, BarrierAt, [Person(0, -Tile), Person(-2 * Tile, 0), Person(Tile, 0)], Faded));
    }

    /// <summary>一个人：画布 32×32，脚底在画布下边正中（场景里 Sprite2D 的偏移是 (-16,-32)），画了的是中间那 10 列。</summary>
    private static (PixelMask Picture, PixelPoint At) Person(int feetX, int feetY) =>
        (PixelMaskTests.Mask([.. Enumerable.Repeat(new string('.', 11) + new string('#', 10) + new string('.', 11), 32)]),
            new PixelPoint(feetX - 16, feetY - 32));

    private static PixelPoint At((int X, int Y) offset) => new(offset.X, offset.Y);
}
