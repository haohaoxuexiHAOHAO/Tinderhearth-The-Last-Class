using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>一张图哪几个像素画了东西：画了的像素落在同一处才算叠上，画布挨着、交着都不算；几帧叠成一张，哪一帧画了都算。</summary>
public class PixelMaskTests
{
    /// <summary>照字符画做一张：一行一个字符串，「#」是画了，别的是没画。</summary>
    internal static PixelMask Mask(params string[] rows) =>
        new(rows[0].Length, rows.Length, [.. rows.SelectMany(row => row.Select(pixel => pixel == '#'))]);

    [Fact]
    public void 画了的像素落在同一处才算叠上()
    {
        var corner = Mask("#.", "..");
        var other = Mask("..", ".#");
        // 两张画布交着一半，画了的那一个像素不在同一处。
        Assert.False(corner.Overlaps(new PixelPoint(0, 0), other, new PixelPoint(0, 0)));
        // 挪一格，那两个像素落到同一处。
        Assert.True(corner.Overlaps(new PixelPoint(1, 1), other, new PixelPoint(0, 0)));
    }

    [Fact]
    public void 画布挨着不算叠上()
    {
        var full = Mask("##", "##");
        Assert.False(full.Overlaps(new PixelPoint(0, 0), full, new PixelPoint(2, 0)));
        Assert.True(full.Overlaps(new PixelPoint(0, 0), full, new PixelPoint(1, 0)));
    }

    [Fact]
    public void 一个像素都没画的跟谁都叠不上()
    {
        var empty = Mask("...", "...");
        var full = Mask("###", "###");
        Assert.False(empty.Overlaps(new PixelPoint(0, 0), full, new PixelPoint(0, 0)));
        Assert.False(full.Overlaps(new PixelPoint(0, 0), empty, new PixelPoint(0, 0)));
    }

    [Fact]
    public void 出了图的像素算没画()
    {
        var mask = Mask("#.", ".#");
        Assert.True(mask.Drawn(0, 0));
        Assert.False(mask.Drawn(1, 0));
        Assert.False(mask.Drawn(-1, 0));
        Assert.False(mask.Drawn(2, 1));
    }

    [Fact]
    public void 几帧叠成一张_哪一帧画了都算画了()
    {
        var union = PixelMask.Union([Mask("#..", "..."), Mask("..#", "..."), Mask("...", ".#.")]);
        Assert.Equal(
            [true, false, true, false, true, false],
            Enumerable.Range(0, 6).Select(i => union.Drawn(i % 3, i / 3)));
    }

    [Fact]
    public void 大小不一样的叠不成一张_像素数对不上宽乘高也不收()
    {
        Assert.Throws<ArgumentException>(() => PixelMask.Union([Mask("##"), Mask("#")]));
        Assert.Throws<ArgumentException>(() => PixelMask.Union([]));
        Assert.Throws<ArgumentException>(() => new PixelMask(2, 2, [true, false, true]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PixelMask(0, 1, []));
    }
}
