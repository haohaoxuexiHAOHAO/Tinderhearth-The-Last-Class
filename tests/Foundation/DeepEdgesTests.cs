using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>深水与浅水的交界：照数据层算出的范围、交界落在哪一带、离浅水多远，与写给着色器的那张图。</summary>
/// <remarks>
/// 地图用字符画，同 <see cref="OutdoorLayersTests"/>：G 草、s 浅水、W 深水。噪声把交界推开多远有上限
/// （几层噪声的量加起来不到四分之一格多一点），所以用例判的是「一定是浅水」「一定是深水」那两边，不抄哪一个像素是什么。
/// </remarks>
public class DeepEdgesTests
{
    private const int Unit = UIMetrics.BaseUnit;

    /// <summary>左边两列浅水、右边两列深水：交界照双网格那条线在数据格第 2 列的左边线上，离原点 32 像素。</summary>
    private static readonly string[] Split = ["ssWW", "ssWW", "ssWW", "ssWW"];

    /// <summary>那条线离原点几像素。</summary>
    private const int Line = 2 * Unit;

    private static TerrainPaint Paint(params string[] rows)
    {
        var cells = new Dictionary<(int X, int Y), OutdoorTerrain?>();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                cells[(x, y)] = rows[y][x] switch
                {
                    'G' => OutdoorTerrain.Grass,
                    's' => OutdoorTerrain.Shallow,
                    'W' => OutdoorTerrain.Deep,
                    _ => null,
                };
            }
        }

        return new TerrainPaint(0, 0, rows.Max(r => r.Length), rows.Length, cells);
    }

    private static IEnumerable<(int X, int Y)> Pixels(DeepMask mask) =>
        Enumerable.Range(0, mask.Height).SelectMany(y => Enumerable.Range(0, mask.Width).Select(x => (x, y)));

    /// <summary>写给着色器的那张图上一个像素的四个字节。</summary>
    private static byte[] PixelOf(byte[] bytes, DeepMask mask, (int X, int Y) p)
    {
        var i = ((p.Y * mask.Width) + p.X) * 4;
        return bytes[i..(i + 4)];
    }

    /// <summary>每一行最左那个深水像素在第几列。</summary>
    private static int EdgeOf(DeepMask mask, int y) => Enumerable.Range(0, mask.Width).First(x => mask.DistanceAt(x, y) is not null);

    /// <summary>范围同显示格上那几层：刷过的范围加外面一圈，往左上错开半格，再多一行一列。</summary>
    [Fact]
    public void 范围同显示格上画的那一片()
    {
        var mask = DeepEdges.Compute(new TerrainPaint(2, -3, 4, 3, new Dictionary<(int X, int Y), OutdoorTerrain?>()));

        Assert.Equal((Unit / 2, (-4 * Unit) - (Unit / 2), 7 * Unit, 6 * Unit), (mask.Left, mask.Top, mask.Width, mask.Height));
    }

    [Fact]
    public void 没有深水就一个像素都不是深水()
    {
        var mask = DeepEdges.Compute(Paint("ssss", "sGGs", "ssss"));

        Assert.All(Pixels(mask), p => Assert.Null(mask.DistanceAt(p.X, p.Y)));
        Assert.All(mask.Encode(), b => Assert.Equal(0, b));
    }

    /// <summary>整片都是深水：没有一处挨着浅水，外面那一圈按边上的格算也是深水，所以整片是底色。</summary>
    [Fact]
    public void 整片都是深水就整片是底色()
    {
        var mask = DeepEdges.Compute(Paint("WWW", "WWW"));

        Assert.All(Pixels(mask), p => Assert.Equal(double.PositiveInfinity, mask.DistanceAt(p.X, p.Y)));
    }

    /// <summary>
    /// 交界照双网格那条线推弯：离那条线五个像素以外，左边一定是浅水，四个像素以外右边一定是深水；
    /// 各行的交界不在同一列，不是一道直边。
    /// </summary>
    [Fact]
    public void 交界在那条线左右几个像素里弯来弯去()
    {
        var mask = DeepEdges.Compute(Paint(Split));

        Assert.All(Pixels(mask), p =>
        {
            var x = p.X + mask.Left;
            if (x <= Line - 5)
            {
                Assert.Null(mask.DistanceAt(p.X, p.Y));
            }
            else if (x >= Line + 4)
            {
                Assert.NotNull(mask.DistanceAt(p.X, p.Y));
            }
        });
        var edges = Enumerable.Range(0, mask.Height).Select(y => EdgeOf(mask, y)).Distinct().Count();
        Assert.True(edges >= 4, $"交界只落在 {edges} 列上，弯得太少");
    }

    /// <summary>
    /// 挨着交界的那个深水像素离浅水一个像素，加上毛边与细噪声的抖动，抖下来的可以小于 0，照样是深水（写成图时记 0）；
    /// 离交界比看的范围还远的是底色。
    /// </summary>
    [Fact]
    public void 挨着交界的量得出离多远_远的是底色()
    {
        var mask = DeepEdges.Compute(Paint(Split));
        var bytes = mask.Encode();

        for (var y = 0; y < mask.Height; y++)
        {
            Assert.InRange(mask.DistanceAt(EdgeOf(mask, y), y)!.Value, -0.5, 2.5);
        }

        var below = Pixels(mask).Where(p => mask.DistanceAt(p.X, p.Y) < 0).ToList();
        Assert.NotEmpty(below);
        Assert.All(below, p => Assert.Equal(new byte[] { 0, 0, 0, 255 }, PixelOf(bytes, mask, p)));
        Assert.All(Pixels(mask).Where(p => p.X + mask.Left >= Line + 4 + DeepEdges.Reach),
            p => Assert.Equal(double.PositiveInfinity, mask.DistanceAt(p.X, p.Y)));
    }

    /// <summary>写给着色器的那张图：不是深水的四个字节都是 0；深水透明度满，红绿两字节是离多远（1/4096 像素一档），远的两字节都满。</summary>
    [Fact]
    public void 写成交给着色器的那张图()
    {
        var mask = DeepEdges.Compute(Paint(Split));
        var bytes = mask.Encode();

        Assert.Equal(mask.Width * mask.Height * 4, bytes.Length);
        Assert.All(Pixels(mask), p =>
        {
            var pixel = PixelOf(bytes, mask, p);
            switch (mask.DistanceAt(p.X, p.Y))
            {
                case null:
                    Assert.Equal(new byte[] { 0, 0, 0, 0 }, pixel);
                    break;
                case double.PositiveInfinity:
                    Assert.Equal(new byte[] { 255, 255, 0, 255 }, pixel);
                    break;
                case { } d:
                    Assert.Equal(255, pixel[3]);
                    Assert.Equal((int)Math.Round(Math.Max(d, 0) * 4096), (pixel[0] * 256) + pixel[1]);
                    break;
            }
        });
    }
}
