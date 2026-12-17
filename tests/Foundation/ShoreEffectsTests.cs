using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>岸边的亮线、崖脚的白浪与倒影画在哪几个像素上。</summary>
/// <remarks>
/// 图块表用一份拼出来的：地面那张整张不透明；岸边那张每一块照四个角画，陆地那四分之一涂草色、水那四分之一透明，
/// 上面是陆地、下面是水的那一半，水里从中线往下挂一段崖面，崖面一行一个颜色，倒影对着哪一行看颜色就知道。
/// 地图是一块 4×2 的陆地，南边一排崖面。显示格往左上错开半格，所以崖面那一行显示格在世界 y 40 到 55：
/// 上半截是陆地，48 到 53 是崖面，54 起是水。
/// </remarks>
public class ShoreEffectsTests
{
    private const int Unit = UIMetrics.BaseUnit;

    /// <summary>崖面挂到一格里第几行为止（含）：中线往下 6 行。</summary>
    private const int FaceFoot = 13;

    private static readonly PixelColor LandColour = new(100, 120, 60);

    private static readonly string[] Map = ["ssssss", "sGGGGs", "sGGGGs", "ssssss", "ssssss"];

    private static PixelColor FaceRow(int row) => new((byte)(10 + row), 60, 40);

    private static SheetImage Ground()
    {
        var (width, height) = (OutdoorSheetLayout.WidthCells * Unit, OutdoorSheetLayout.GroundRows * Unit);
        return new SheetImage(width, height, [.. Enumerable.Repeat<PixelColor?>(LandColour, width * height)]);
    }

    /// <param name="grassFoot">崖脚那一行涂草色：判崖面是按颜色认的。</param>
    private static SheetImage Shore(bool grassFoot = false)
    {
        var (width, height) = (OutdoorSheetLayout.WidthCells * Unit, OutdoorSheetLayout.ShoreRows * Unit);
        var half = Unit / 2;
        var pixels = new PixelColor?[width * height];
        foreach (var piece in OutdoorSheetLayout.ShorePieces)
        {
            for (var j = 0; j < Unit; j++)
            {
                for (var i = 0; i < Unit; i++)
                {
                    var (left, top) = (i < half, j < half);
                    bool Land(bool l, bool t) => ((piece.Corners >> ((t ? 2 : 0) + (l ? 1 : 0))) & 1) == 1;
                    PixelColor? colour = Land(left, top) ? LandColour
                        : !top && Land(left, true) && j <= FaceFoot ? (grassFoot && j == FaceFoot ? LandColour : FaceRow(j))
                        : null;
                    var (x, y) = ((piece.Cell.Column * Unit) + i, (piece.Cell.Row * Unit) + j);
                    pixels[(y * width) + x] = colour;
                }
            }
        }

        return new SheetImage(width, height, pixels);
    }

    private static TerrainPaint Paint()
    {
        var cells = new Dictionary<(int X, int Y), OutdoorTerrain?>();
        for (var y = 0; y < Map.Length; y++)
        {
            for (var x = 0; x < Map[y].Length; x++)
            {
                cells[(x, y)] = Map[y][x] == 'G' ? OutdoorTerrain.Grass : OutdoorTerrain.Shallow;
            }
        }

        return new TerrainPaint(0, 0, Map[0].Length, Map.Length, cells);
    }

    private static ShoreMask Mask(bool grassFoot = false)
    {
        var paint = Paint();
        return ShoreEffects.Compute(paint, OutdoorLayers.Plan(paint), Ground(), Shore(grassFoot));
    }

    /// <summary>世界像素 (x, y)：离数据层原点几像素。</summary>
    private static ShorePixel At(ShoreMask mask, int x, int y) => mask.At(x - mask.Left, y - mask.Top);

    /// <summary>崖面那一行显示格从世界 y 几起。</summary>
    private const int FaceTop = (3 * Unit) - (Unit / 2);

    /// <summary>崖脚：崖面最下面那一行像素的世界 y。</summary>
    private const int Foot = FaceTop + FaceFoot;

    [Fact]
    public void 范围是数据格上画的那一片()
    {
        var mask = Mask();

        Assert.Equal((-Unit, -Unit), (mask.Left, mask.Top));
        Assert.Equal(((Map[0].Length + 2) * Unit, (Map.Length + 2) * Unit), (mask.Width, mask.Height));
    }

    /// <summary>崖脚下面是水：第 d 个像素记隔了 d，倒影对着崖脚往上第 d 行。</summary>
    [Fact]
    public void 崖脚下面记隔了几个像素_倒影以崖脚为镜()
    {
        var mask = Mask();

        Assert.Equal(new ShorePixel(Line: false, BelowFace: 1, Mirror: FaceRow(FaceFoot)), At(mask, 40, Foot + 1));
        Assert.Equal(new ShorePixel(Line: false, BelowFace: 3, Mirror: FaceRow(FaceFoot - 2)), At(mask, 40, Foot + 3));
        Assert.Equal(new ShorePixel(Line: false, BelowFace: 6, Mirror: FaceRow(FaceFoot - 5)), At(mask, 40, Foot + 6));
    }

    /// <summary>倒影对到崖面上面那一截陆地就没有颜色了；隔得比一格远就什么都不记。</summary>
    [Fact]
    public void 镜里对着的不是崖面就没有倒影_太远就不算()
    {
        var mask = Mask();

        Assert.Equal(new ShorePixel(Line: false, BelowFace: 7, Mirror: null), At(mask, 40, Foot + 7));
        Assert.Equal(new ShorePixel(Line: false, BelowFace: ShoreEffects.Reach, Mirror: null), At(mask, 40, Foot + ShoreEffects.Reach));
        Assert.Equal(default, At(mask, 40, Foot + ShoreEffects.Reach + 1));
    }

    /// <summary>崖面按颜色认：崖脚那一行涂成草边的颜色，那一行就不是崖面，它底下的水不记白浪。</summary>
    [Fact]
    public void 崖面上用了草边颜色的像素不算崖面()
    {
        Assert.Equal(1, At(Mask(), 40, Foot + 1).BelowFace);
        Assert.Equal(default, At(Mask(grassFoot: true), 40, Foot + 1));
    }

    /// <summary>北岸、西岸草边外面那一个像素记亮线，再往外一个不记；崖面左端上面那截陆地的西边也记，崖面旁边不记。</summary>
    [Fact]
    public void 亮线紧贴北岸西岸的草边外面_崖面旁边不记()
    {
        var mask = Mask();

        Assert.True(At(mask, 40, Unit - 1).Line);
        Assert.False(At(mask, 40, Unit - 2).Line);
        Assert.True(At(mask, Unit - 1, 30).Line);
        Assert.False(At(mask, Unit - 2, 30).Line);
        Assert.True(At(mask, Unit - 1, FaceTop + 4).Line);
        Assert.False(At(mask, Unit - 1, FaceTop + 10).Line);
    }

    /// <summary>陆地像素上什么都不记：效果只画在露出来的水上。</summary>
    [Fact]
    public void 陆地像素上什么都不记()
    {
        var mask = Mask();

        Assert.Equal(default, At(mask, 40, 30));
        Assert.Equal(default, At(mask, 40, FaceTop + 4));
        Assert.Equal(default, At(mask, 40, FaceTop + 10));
    }

    /// <summary>交给着色器的那张图：红绿蓝是倒影的颜色，透明度低 5 位是隔了几个像素，32 亮线、64 上面有崖面、128 有倒影。</summary>
    [Fact]
    public void 写成着色器读的那张图()
    {
        var mask = Mask();
        var bytes = mask.Encode();

        byte[] Pixel(int x, int y)
        {
            var index = (((y - mask.Top) * mask.Width) + (x - mask.Left)) * 4;
            return bytes[index..(index + 4)];
        }

        var mirror = FaceRow(FaceFoot - 2);
        Assert.Equal(mask.Width * mask.Height * 4, bytes.Length);
        Assert.Equal([mirror.R, mirror.G, mirror.B, 64 | 128 | 3], Pixel(40, Foot + 3));
        Assert.Equal([0, 0, 0, 32], Pixel(40, Unit - 1));
        Assert.Equal([0, 0, 0, 64 | ShoreEffects.Reach], Pixel(40, Foot + ShoreEffects.Reach));
        Assert.Equal([0, 0, 0, 0], Pixel(40, 30));
    }
}
