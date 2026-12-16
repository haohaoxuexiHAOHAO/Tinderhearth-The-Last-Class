using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>岸边的亮线、崖脚的白浪与倒影画在哪几个像素上。</summary>
/// <remarks>
/// 图块表用一份拼出来的：地面那张整张不透明；岸边那张每一块只在朝水的那一侧留几行几列透明，
/// 崖面一行一个颜色，倒影对着哪一行看颜色就知道。地图是一块 4×2 的陆地，南边一排崖面。
/// </remarks>
public class ShoreEffectsTests
{
    private const int Unit = UIMetrics.BaseUnit;

    /// <summary>朝水那一侧留几行几列透明：北岸上边 3 行，西岸左边 3 列，崖面下边 6 行、两端那一侧 2 列。</summary>
    private const int EdgeCut = 3;

    private const int FaceFoot = 6;

    private const int FaceSideCut = 2;

    private static readonly PixelColor LandColour = new(100, 120, 60);

    private static readonly string[] Map = ["ssssss", "sGGGGs", "sGGGGs", "ssssss", "ssssss"];

    private static PixelColor FaceRow(int row) => new((byte)(10 + row), 60, 40);

    private static bool IsFace(ShorePart part) => part is ShorePart.FaceLeft or ShorePart.Face or ShorePart.ArchLeft
        or ShorePart.ArchRight or ShorePart.FaceRight or ShorePart.StepFaceLandWest or ShorePart.StepFaceLandEast;

    private static (int Top, int Left, int Right, int Bottom) Cut(ShorePart part) => part switch
    {
        ShorePart.North => (EdgeCut, 0, 0, 0),
        ShorePart.NorthWest => (EdgeCut, EdgeCut, 0, 0),
        ShorePart.NorthEast => (EdgeCut, 0, EdgeCut, 0),
        ShorePart.West => (0, EdgeCut, 0, 0),
        ShorePart.East => (0, 0, EdgeCut, 0),
        ShorePart.FaceLeft or ShorePart.StepFaceLandEast => (0, FaceSideCut, 0, FaceFoot),
        ShorePart.FaceRight or ShorePart.StepFaceLandWest => (0, 0, FaceSideCut, FaceFoot),
        _ when IsFace(part) => (0, 0, 0, FaceFoot),
        _ => (0, 0, 0, 0),
    };

    private static SheetImage Ground()
    {
        var (width, height) = (OutdoorSheetLayout.WidthCells * Unit, OutdoorSheetLayout.GroundRows * Unit);
        return new SheetImage(width, height, [.. Enumerable.Repeat<PixelColor?>(LandColour, width * height)]);
    }

    private static SheetImage Shore()
    {
        var (width, height) = (OutdoorSheetLayout.WidthCells * Unit, OutdoorSheetLayout.ShoreRows * Unit);
        var pixels = new PixelColor?[width * height];
        foreach (var piece in OutdoorSheetLayout.ShorePieces)
        {
            var (top, left, right, bottom) = Cut(piece.Part);
            for (var j = top; j < Unit - bottom; j++)
            {
                for (var i = left; i < Unit - right; i++)
                {
                    var (x, y) = ((piece.Cell.Column * Unit) + i, (piece.Cell.Row * Unit) + j);
                    pixels[(y * width) + x] = IsFace(piece.Part) ? FaceRow(j) : LandColour;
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

    private static ShoreMask Mask()
    {
        var paint = Paint();
        return ShoreEffects.Compute(paint, OutdoorLayers.Plan(paint), Ground(), Shore());
    }

    /// <summary>世界像素 (x, y)：离数据层原点几像素。</summary>
    private static ShorePixel At(ShoreMask mask, int x, int y) => mask.At(x - mask.Left, y - mask.Top);

    [Fact]
    public void 范围是数据格上画的那一片()
    {
        var mask = Mask();

        Assert.Equal((-Unit, -Unit), (mask.Left, mask.Top));
        Assert.Equal(((Map[0].Length + 2) * Unit, (Map.Length + 2) * Unit), (mask.Width, mask.Height));
    }

    /// <summary>崖面 (2, 3) 那一格画到第 10 行（世界 y 57），下面是水：第 d 个像素记隔了 d，倒影对着崖脚往上第 d 行。</summary>
    [Fact]
    public void 崖脚下面记隔了几个像素_倒影以崖脚为镜()
    {
        var mask = Mask();
        var foot = (3 * Unit) + Unit - FaceFoot - 1;

        Assert.Equal(new ShorePixel(Line: false, BelowFace: 1, Mirror: FaceRow(Unit - FaceFoot - 1)), At(mask, 40, foot + 1));
        Assert.Equal(new ShorePixel(Line: false, BelowFace: 3, Mirror: FaceRow(Unit - FaceFoot - 3)), At(mask, 40, foot + 3));
        Assert.Equal(new ShorePixel(Line: false, BelowFace: 9, Mirror: FaceRow(Unit - FaceFoot - 9)), At(mask, 40, foot + 9));
    }

    /// <summary>倒影对到崖面上面那一格（陆地整块）就没有颜色了；隔得比一格远就什么都不记。</summary>
    [Fact]
    public void 镜里对着的不是崖面就没有倒影_太远就不算()
    {
        var mask = Mask();
        var foot = (3 * Unit) + Unit - FaceFoot - 1;

        Assert.Equal(new ShorePixel(Line: false, BelowFace: ShoreEffects.Reach, Mirror: null), At(mask, 40, foot + ShoreEffects.Reach));
        Assert.Equal(default, At(mask, 40, foot + ShoreEffects.Reach + 1));
    }

    /// <summary>北岸草边外面那一个像素记亮线，再往上一个不记；西岸、崖面左端的外面同样。</summary>
    [Fact]
    public void 亮线紧贴北岸西岸与崖面一端的外面()
    {
        var mask = Mask();

        Assert.True(At(mask, 40, Unit + EdgeCut - 1).Line);
        Assert.False(At(mask, 40, Unit + EdgeCut - 2).Line);
        Assert.True(At(mask, Unit + EdgeCut - 1, 40).Line);
        Assert.False(At(mask, Unit + EdgeCut - 2, 40).Line);
        Assert.True(At(mask, Unit + FaceSideCut - 1, (3 * Unit) + 2).Line);
    }

    /// <summary>陆地像素上什么都不记：效果只画在露出来的水上。</summary>
    [Fact]
    public void 陆地像素上什么都不记()
    {
        var mask = Mask();

        Assert.Equal(default, At(mask, 40, 40));
        Assert.Equal(default, At(mask, 40, 3 * Unit));
    }

    /// <summary>交给着色器的那张图：红绿蓝是倒影的颜色，透明度低 5 位是隔了几个像素，32 亮线、64 上面有崖面、128 有倒影。</summary>
    [Fact]
    public void 写成着色器读的那张图()
    {
        var mask = Mask();
        var bytes = mask.Encode();
        var foot = (3 * Unit) + Unit - FaceFoot - 1;

        byte[] Pixel(int x, int y)
        {
            var index = (((y - mask.Top) * mask.Width) + (x - mask.Left)) * 4;
            return bytes[index..(index + 4)];
        }

        var mirror = FaceRow(Unit - FaceFoot - 3);
        Assert.Equal(mask.Width * mask.Height * 4, bytes.Length);
        Assert.Equal([mirror.R, mirror.G, mirror.B, 64 | 128 | 3], Pixel(40, foot + 3));
        Assert.Equal([0, 0, 0, 32], Pixel(40, Unit + EdgeCut - 1));
        Assert.Equal([0, 0, 0, 64 | ShoreEffects.Reach], Pixel(40, foot + ShoreEffects.Reach));
        Assert.Equal([0, 0, 0, 0], Pixel(40, 40));
    }
}
