using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>一张图块表的像素，一行一行、从左到右；透明的是 <c>null</c>。由引擎层从图里读出来。</summary>
public sealed class SheetImage
{
    private readonly PixelColor?[] _pixels;

    /// <param name="width">几像素宽，至少 1。</param>
    /// <param name="height">几像素高，至少 1。</param>
    /// <param name="pixels">每一个像素，共 width × height 个。</param>
    public SheetImage(int width, int height, PixelColor?[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (pixels.Length != width * height)
        {
            throw new ArgumentException($"像素有 {pixels.Length} 个，{width}×{height} 的图该有 {width * height} 个", nameof(pixels));
        }

        (Width, Height, _pixels) = (width, height, pixels);
    }

    /// <summary>几像素宽。</summary>
    public int Width { get; }

    /// <summary>几像素高。</summary>
    public int Height { get; }

    /// <summary>(x, y) 那个像素；透明或在图外是 <c>null</c>。</summary>
    public PixelColor? At(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height ? _pixels[(y * Width) + x] : null;
}

/// <summary>水面上一个像素由代码加的岸边效果。上什么颜色、白浪多宽、倒影多长在着色器的材质里。</summary>
/// <param name="Line">岸边亮线：紧贴北岸、西岸、东岸草边外面的那一个像素。</param>
/// <param name="BelowFace">
/// 往上数第几个像素是崖面的底边（1 是紧挨着）：白浪与倒影画在这一段里。
/// 往上最近的那个陆地像素不是崖面、或者隔得比 <see cref="ShoreEffects.Reach"/> 远，是 0。
/// </param>
/// <param name="Mirror">倒影：以崖脚为镜，这个像素对着崖面上哪个像素的颜色；那里不是崖面，或者没有崖面在上面，是 <c>null</c>。</param>
public readonly record struct ShorePixel(bool Line, int BelowFace, PixelColor? Mirror);

/// <summary>整片显示层上每个水面像素的岸边效果，范围同数据格上画的那一片（刷过的范围加外面一圈）。</summary>
public sealed class ShoreMask
{
    private readonly ShorePixel[] _pixels;

    internal ShoreMask(int left, int top, int width, int height, ShorePixel[] pixels) =>
        (Left, Top, Width, Height, _pixels) = (left, top, width, height, pixels);

    /// <summary>左上角离数据层原点几像素（向右为正）。</summary>
    public int Left { get; }

    /// <summary>左上角离数据层原点几像素（向下为正）。</summary>
    public int Top { get; }

    /// <summary>几像素宽。</summary>
    public int Width { get; }

    /// <summary>几像素高。</summary>
    public int Height { get; }

    /// <summary>(x, y) 那个像素，从左上角数起；在范围外是什么效果都没有。</summary>
    public ShorePixel At(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height ? _pixels[(y * Width) + x] : default;

    /// <summary>写成交给着色器的那张图：每像素 4 字节（红、绿、蓝、透明度）。</summary>
    /// <remarks>
    /// 红绿蓝是倒影对着的那个颜色。透明度那一字节拆成几位：低 5 位是 <see cref="ShorePixel.BelowFace"/>，
    /// 32 是亮线，64 是上面有崖面，128 是有倒影的颜色。着色器 src/World/Terrain/outdoor_shoreline.gdshader 照同一个拆法读。
    /// </remarks>
    public byte[] Encode()
    {
        var bytes = new byte[_pixels.Length * 4];
        for (var i = 0; i < _pixels.Length; i++)
        {
            var pixel = _pixels[i];
            PixelColor mirror = pixel.Mirror ?? default;
            bytes[i * 4] = mirror.R;
            bytes[(i * 4) + 1] = mirror.G;
            bytes[(i * 4) + 2] = mirror.B;
            bytes[(i * 4) + 3] = (byte)((pixel.Line ? LineBit : 0)
                | (pixel.BelowFace > 0 ? FaceBit | pixel.BelowFace : 0)
                | (pixel.Mirror is null ? 0 : MirrorBit));
        }

        return bytes;
    }

    internal const int LineBit = 32;
    internal const int FaceBit = 64;
    internal const int MirrorBit = 128;
}

/// <summary>岸边的亮线、崖脚的白浪与倒影画在哪几个像素上：照显示层拼出来的陆地轮廓算。</summary>
/// <remarks>
/// 先照 <see cref="OutdoorPlan"/> 把陆地那几层（陆地里头、草与土交界、岸边）的像素叠一遍，记下每个不透明像素是哪一种四角的岸边块、
/// 是不是崖面，再看每个透明像素（底下露出来的是水）：往上找最近的陆地像素，是崖面就记下隔了几个像素与以崖脚为镜对着的颜色；
/// 紧挨着北岸、西岸、东岸的草边外面、另一侧又是水的，记一道亮线。叠的是作者画的图块，所以作者改了岸边块的形状，效果跟着走。
///
/// 崖面按颜色认：带崖面的那几块（陆地底下是水的四角）里，北、西、东三面那几块没用过的颜色算崖面。
/// 作者的崖面用土色、草边用草色画，所以垂在崖顶的草不倒影，侧面草边伸出去的草叶底下的水也不记白浪。
/// 一种四角里哪几种带崖面、哪几种朝哪边有草边，照四个角推（<see cref="HasFace"/> 那几个）。
/// </remarks>
public static class ShoreEffects
{
    /// <summary>白浪与倒影往崖脚下最多伸几个像素：一格。再长就伸进下一行格子，那一行可能又是陆地。</summary>
    public const int Reach = UIMetrics.BaseUnit;

    private static readonly OutdoorLayer[] LandLayers =
        [OutdoorLayer.Land, OutdoorLayer.DirtUnder, OutdoorLayer.Grass, OutdoorLayer.Shore];

    /// <summary>照显示层算整片的岸边效果。</summary>
    /// <param name="paint">数据层。</param>
    /// <param name="plan">照它算出来的显示层。</param>
    /// <param name="ground">地面那张图块表。</param>
    /// <param name="shore">岸边那张图块表。</param>
    public static ShoreMask Compute(TerrainPaint paint, OutdoorPlan plan, SheetImage ground, SheetImage shore)
    {
        ArgumentNullException.ThrowIfNull(paint);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(shore);

        var unit = UIMetrics.BaseUnit;
        var (left, top) = ((paint.Left - 1) * unit, (paint.Top - 1) * unit);
        var (width, height) = ((paint.Width + 2) * unit, (paint.Height + 2) * unit);
        var rim = RimColours(shore);
        var land = new Land(width, height);
        foreach (var layer in LandLayers)
        {
            var sheet = layer == OutdoorLayer.Shore ? shore : ground;
            var offset = OutdoorLayers.OnDisplayGrid(layer) ? -unit / 2 : 0;
            foreach (var tile in plan.TilesOf(layer))
            {
                land.Stamp(sheet, tile, (tile.X * unit) + offset - left, (tile.Y * unit) + offset - top, rim);
            }
        }

        var pixels = new ShorePixel[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!land.Opaque(x, y))
                {
                    pixels[(y * width) + x] = PixelAt(land, x, y);
                }
            }
        }

        return new ShoreMask(left, top, width, height, pixels);
    }

    private static ShorePixel PixelAt(Land land, int x, int y)
    {
        var below = 0;
        for (var k = 1; k <= Reach && y - k >= 0; k++)
        {
            if (land.Opaque(x, y - k))
            {
                below = land.Face(x, y - k) ? k : 0;
                break;
            }
        }

        // 崖脚那一排像素与它下面那一排之间是水面，第 d 个像素对着崖脚往上第 d 个。
        var mirrorY = y - (2 * below) + 1;
        PixelColor? mirror = below > 0 && land.Face(x, mirrorY) ? land.ColourAt(x, mirrorY) : null;
        var line = (land.Rim(x, y + 1, HasNorthRim) && !land.Opaque(x, y - 1))
            || (land.Rim(x + 1, y, WaterToWest) && !land.Opaque(x - 1, y))
            || (land.Rim(x - 1, y, WaterToEast) && !land.Opaque(x + 1, y));
        return new ShorePixel(line, below, mirror);
    }

    /// <summary>不带崖面的那几块岸边块用到的颜色，也就是草边的颜色：带崖面的块里不在这里面的颜色才算崖面。</summary>
    private static HashSet<PixelColor> RimColours(SheetImage shore)
    {
        var unit = UIMetrics.BaseUnit;
        var colours = new HashSet<PixelColor>();
        foreach (var piece in OutdoorSheetLayout.ShorePieces.Where(p => !HasFace(p.Corners)))
        {
            for (var j = 0; j < unit; j++)
            {
                for (var i = 0; i < unit; i++)
                {
                    if (shore.At((piece.Cell.Column * unit) + i, (piece.Cell.Row * unit) + j) is { } colour)
                    {
                        colours.Add(colour);
                    }
                }
            }
        }

        return colours;
    }

    /// <summary>四角里某一个角是不是陆地：左上、右上、左下、右下依次是第 3、2、1、0 位。</summary>
    private static bool Bit(int corners, int bit) => ((corners >> bit) & 1) == 1;

    /// <summary>带崖面：左边或右边那一半上面是陆地、下面是水，陆地底下垂着崖面。</summary>
    private static bool HasFace(int corners) => (Bit(corners, 3) && !Bit(corners, 1)) || (Bit(corners, 2) && !Bit(corners, 0));

    /// <summary>北边有草边：左边或右边那一半上面是水、下面是陆地。</summary>
    private static bool HasNorthRim(int corners) => (!Bit(corners, 3) && Bit(corners, 1)) || (!Bit(corners, 2) && Bit(corners, 0));

    /// <summary>西边是水：上面或下面那一半左边是水、右边是陆地。</summary>
    private static bool WaterToWest(int corners) => (!Bit(corners, 3) && Bit(corners, 2)) || (!Bit(corners, 1) && Bit(corners, 0));

    /// <summary>东边是水：上面或下面那一半左边是陆地、右边是水。</summary>
    private static bool WaterToEast(int corners) => (Bit(corners, 3) && !Bit(corners, 2)) || (Bit(corners, 1) && !Bit(corners, 0));

    /// <summary>陆地那几层叠出来的样子：每个像素不透明没有、最上面那一块是哪一种四角的岸边块、是不是崖面、什么颜色。</summary>
    private sealed class Land(int width, int height)
    {
        private readonly bool[] _opaque = new bool[width * height];
        private readonly int?[] _corners = new int?[width * height];
        private readonly bool[] _face = new bool[width * height];
        private readonly PixelColor[] _colours = new PixelColor[width * height];

        /// <param name="rim">草边的颜色（<see cref="RimColours"/>）：带崖面的块里别的颜色算崖面。</param>
        public void Stamp(SheetImage sheet, PlacedTile tile, int atX, int atY, HashSet<PixelColor> rim)
        {
            var unit = UIMetrics.BaseUnit;
            var faced = tile.Corners is { } corners && HasFace(corners);
            for (var j = 0; j < unit; j++)
            {
                for (var i = 0; i < unit; i++)
                {
                    var (x, y) = (atX + i, atY + j);
                    if (x < 0 || x >= width || y < 0 || y >= height
                        || sheet.At((tile.Cell.Column * unit) + i, (tile.Cell.Row * unit) + j) is not { } colour)
                    {
                        continue;
                    }

                    var index = (y * width) + x;
                    (_opaque[index], _corners[index], _face[index], _colours[index]) =
                        (true, tile.Corners, faced && !rim.Contains(colour), colour);
                }
            }
        }

        public bool Opaque(int x, int y) => Inside(x, y) && _opaque[(y * width) + x];

        /// <summary>这个像素是崖面。</summary>
        public bool Face(int x, int y) => Opaque(x, y) && _face[(y * width) + x];

        /// <summary>这个像素是岸边块上的草（不是崖面），那一块的四角合 <paramref name="side"/>。</summary>
        public bool Rim(int x, int y, Func<int, bool> side) =>
            Opaque(x, y) && !_face[(y * width) + x] && _corners[(y * width) + x] is { } corners && side(corners);

        public PixelColor ColourAt(int x, int y) => _colours[(y * width) + x];

        private bool Inside(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;
    }
}
