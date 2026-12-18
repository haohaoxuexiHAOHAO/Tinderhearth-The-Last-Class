using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>整片显示层上每个像素是不是深水、离浅水那一侧多远，范围同显示格上画的那一片（刷过的范围加外面一圈，再往左上错开半格）。</summary>
public sealed class DeepMask
{
    private readonly double[] _distance;

    internal DeepMask(int left, int top, int width, int height, double[] distance) =>
        (Left, Top, Width, Height, _distance) = (left, top, width, height, distance);

    /// <summary>左上角离数据层原点几像素（向右为正）。</summary>
    public int Left { get; }

    /// <summary>左上角离数据层原点几像素（向下为正）。</summary>
    public int Top { get; }

    /// <summary>几像素宽。</summary>
    public int Width { get; }

    /// <summary>几像素高。</summary>
    public int Height { get; }

    /// <summary>
    /// (x, y) 那个像素（从左上角数起）离浅水那一侧几个像素，已经加上毛边的抖动，所以挨着交界的可能不到 1，也可能小于 0。
    /// 不是深水、或者在范围外，是 <c>null</c>；离得比 <see cref="DeepEdges.Reach"/> 还远是正无穷，那里是深水的底色。
    /// </summary>
    public double? DistanceAt(int x, int y) =>
        x >= 0 && x < Width && y >= 0 && y < Height && !double.IsNaN(_distance[(y * Width) + x]) ? _distance[(y * Width) + x] : null;

    /// <summary>写成交给着色器的那张图：每像素 4 字节（红、绿、蓝、透明度）。</summary>
    /// <remarks>
    /// 不是深水的透明度是 0，深水是 255。红、绿两字节拼成离浅水那一侧几个像素，以 1/4096 像素为一档（红是高位），小于 0 的记 0；
    /// 两字节都是 255 是离得比 <see cref="DeepEdges.Reach"/> 还远。着色器 src/World/Terrain/outdoor_deep.gdshader 照同一个拆法读。
    /// 一档分得这么细，是因为着色器拿它跟过渡带的宽比大小：分粗了，离那条宽不到半档的像素会落到另一档。
    /// </remarks>
    public byte[] Encode()
    {
        var bytes = new byte[_distance.Length * 4];
        for (var i = 0; i < _distance.Length; i++)
        {
            var d = _distance[i];
            if (double.IsNaN(d))
            {
                continue;
            }

            var code = double.IsPositiveInfinity(d) ? Far : (int)Math.Min(Math.Round(Math.Max(d, 0) * Steps), Far - 1);
            bytes[i * 4] = (byte)(code >> 8);
            bytes[(i * 4) + 1] = (byte)(code & 0xFF);
            bytes[(i * 4) + 3] = 0xFF;
        }

        return bytes;
    }

    /// <summary>一个像素分成几档：最远量得到的（看的范围的对角再加上抖动）乘上它也放得进两个字节。</summary>
    internal const int Steps = 4096;

    /// <summary>离得比看的范围还远：红、绿两字节都满。</summary>
    internal const int Far = 0xFFFF;
}

/// <summary>深水与浅水的交界：照数据层算，不用图块。</summary>
/// <remarks>
/// 交界的位置跟双网格那一套一样：数据格的中心上深水记 1、别的记 0，每个像素照四个最近的格中心双线性插值，0.5 那条线就是交界。
/// 照着那条线画会是一道直边，每 16 像素重复一次，所以再加两层不动的值噪声把它推弯，加一点每一列、每一行各掷一个数的毛边。
/// 交界里头离浅水那一侧近的几个像素画过渡色，几档多宽、什么颜色在深水的材质里；离多远由这里量，也加上同样的毛边与一层细噪声，
/// 过渡带才跟着交界长短不齐。照 Francisco Cidade 的 Pixel Water 那份离岸几档颜色的做法，离岸的距离改成离浅水的距离。
///
/// 交界怎么弯、毛边多碎是这里的几个常数，不在材质里：它们定的是交界的形状，不是颜色、宽窄或快慢。
/// 交界不随时间变，所以在这里照数据层算一次，重画显示层时跟着重算；着色器只照算好的距离上色、加浪尖。
/// </remarks>
public static class DeepEdges
{
    /// <summary>离浅水那一侧最多量几个像素：再远就是深水的底色。过渡带三档最宽加起来、再加上抖动也到不了这么远。</summary>
    public const int Reach = 8;

    /// <summary>交界弯多大：大的那一层噪声推多少（按插值的量计，0.5 是一整格的一半）。</summary>
    private const double BendLarge = 0.28;

    /// <summary>交界弯多大：细的那一层噪声推多少。</summary>
    private const double BendSmall = 0.12;

    /// <summary>毛边推交界推多少。</summary>
    private const double TeethOnEdge = 0.07;

    /// <summary>毛边把离多远推多少个像素。</summary>
    private const double TeethOnDistance = 1.2;

    /// <summary>细噪声把离多远推多少个像素。</summary>
    private const double GrainOnDistance = 0.5;

    /// <summary>照数据层算整片深水。</summary>
    public static DeepMask Compute(TerrainPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);

        var unit = UIMetrics.BaseUnit;
        var half = unit / 2;
        var (left, top) = (((paint.Left - 1) * unit) - half, ((paint.Top - 1) * unit) - half);
        var (width, height) = ((paint.Width + 3) * unit, (paint.Height + 3) * unit);

        // 先判每个像素是不是深水，往外多判 Reach 个像素：范围边上的像素也要量得到外面那一圈。
        var (fieldWidth, fieldHeight) = (width + (2 * Reach), height + (2 * Reach));
        var cells = new DeepCells(paint, left - Reach, top - Reach, fieldWidth, fieldHeight);
        var deep = new bool[fieldWidth * fieldHeight];
        for (var y = 0; y < fieldHeight; y++)
        {
            for (var x = 0; x < fieldWidth; x++)
            {
                deep[(y * fieldWidth) + x] = IsDeep(cells, left - Reach + x, top - Reach + y);
            }
        }

        // 不是深水的像素一张累加表：一块方框里有没有不是深水的像素，查四个数就知道，离浅水远的那一大片不用一个一个量。
        var shallow = new int[(fieldWidth + 1) * (fieldHeight + 1)];
        for (var y = 0; y < fieldHeight; y++)
        {
            for (var x = 0; x < fieldWidth; x++)
            {
                shallow[((y + 1) * (fieldWidth + 1)) + x + 1] = (deep[(y * fieldWidth) + x] ? 0 : 1)
                    + shallow[(y * (fieldWidth + 1)) + x + 1] + shallow[((y + 1) * (fieldWidth + 1)) + x] - shallow[(y * (fieldWidth + 1)) + x];
            }
        }

        int ShallowIn(int x0, int y0, int x1, int y1) =>
            shallow[(y1 * (fieldWidth + 1)) + x1] - shallow[(y0 * (fieldWidth + 1)) + x1]
            - shallow[(y1 * (fieldWidth + 1)) + x0] + shallow[(y0 * (fieldWidth + 1)) + x0];

        var distance = new double[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (fx, fy) = (x + Reach, y + Reach);
                if (!deep[(fy * fieldWidth) + fx])
                {
                    distance[(y * width) + x] = double.NaN;
                    continue;
                }

                if (ShallowIn(fx - Reach, fy - Reach, fx + Reach + 1, fy + Reach + 1) == 0)
                {
                    distance[(y * width) + x] = double.PositiveInfinity;
                    continue;
                }

                var nearest = double.PositiveInfinity;
                for (var j = -Reach; j <= Reach; j++)
                {
                    for (var i = -Reach; i <= Reach; i++)
                    {
                        if (!deep[((fy + j) * fieldWidth) + fx + i])
                        {
                            nearest = Math.Min(nearest, Math.Sqrt((i * i) + (j * j)));
                        }
                    }
                }

                var (wx, wy) = (left + x, top + y);
                distance[(y * width) + x] = nearest
                    + ((Teeth(wx, wy) * TeethOnDistance) + ((Noise((wx / 2.3) + 9.0, (wy / 2.3) + 4.0) - 0.5) * GrainOnDistance));
            }
        }

        return new DeepMask(left, top, width, height, distance);
    }

    /// <summary>几层噪声加起来最多把插值推开多少：两层值噪声各推一半的量，毛边推满。</summary>
    private const double MostBend = (BendLarge / 2) + (BendSmall / 2) + TeethOnEdge;

    /// <summary>离数据层原点 (x, y) 的那个像素是不是深水：插值加上几层噪声大过 0.5。</summary>
    /// <remarks>四个最近的格中心都是同一种时，噪声推不过 0.5 那条线（<see cref="MostBend"/> 小于 0.5），不用算噪声。</remarks>
    private static bool IsDeep(DeepCells cells, int x, int y)
    {
        var unit = UIMetrics.BaseUnit;
        var half = unit / 2;
        var u = (x + 0.5 - half) / unit;
        var v = (y + 0.5 - half) / unit;
        var (i0, j0) = ((int)Math.Floor(u), (int)Math.Floor(v));
        var (fx, fy) = (u - i0, v - j0);
        var (a, b) = (cells.At(i0, j0), cells.At(i0 + 1, j0));
        var (c, d) = (cells.At(i0, j0 + 1), cells.At(i0 + 1, j0 + 1));
        if (MostBend < 0.5 && a == b && b == c && c == d)
        {
            return a > 0.5;
        }

        var f = (a + ((b - a) * fx)) + (((c + ((d - c) * fx)) - (a + ((b - a) * fx))) * fy);
        f += BendLarge * (Noise((x / 12.0) + 3.1, (y / 9.0) + 1.7) - 0.5);
        f += BendSmall * (Noise((x / 4.5) + 8.3, (y / 4.5) + 2.9) - 0.5);
        f += TeethOnEdge * Teeth(x, y);
        return f > 0.5;
    }

    /// <summary>毛边：每一列、每一行各掷一个数，横着的边一列一列长短不齐，竖着的边一行一行长短不齐。在 −1 到 1 之间。</summary>
    private static double Teeth(int x, int y) => (Hash(x + 0.37, 5.31) - 0.5) + (Hash(2.71, y + 0.53) - 0.5);

    /// <summary>值噪声：每个整数点掷一个数，中间平滑接起来。在 0 到 1 之间。</summary>
    private static double Noise(double x, double y)
    {
        var (ix, iy) = (Math.Floor(x), Math.Floor(y));
        var (fx, fy) = (x - ix, y - iy);
        var (ux, uy) = (fx * fx * (3 - (2 * fx)), fy * fy * (3 - (2 * fy)));
        var top = Hash(ix, iy) + ((Hash(ix + 1, iy) - Hash(ix, iy)) * ux);
        var bottom = Hash(ix, iy + 1) + ((Hash(ix + 1, iy + 1) - Hash(ix, iy + 1)) * ux);
        return top + ((bottom - top) * uy);
    }

    /// <summary>水面着色器里那一份 hash21，常数一样，用双精度算。</summary>
    private static double Hash(double x, double y)
    {
        var (px, py) = (Fract(x * 123.34), Fract(y * 456.21));
        var d = (px * (px + 45.32)) + (py * (py + 45.32));
        return Fract((px + d) * (py + d));
    }

    private static double Fract(double value) => value - Math.Floor(value);

    /// <summary>一片像素插值时用得到的那几行几列数据格，各是不是深水（1 是、0 不是），先从数据层查一遍存下来。范围外按最近的边缘格算。</summary>
    private sealed class DeepCells
    {
        private readonly double[] _deep;
        private readonly int _left;
        private readonly int _top;
        private readonly int _width;

        /// <param name="paint">数据层。</param>
        /// <param name="x">那一片像素最左一列离数据层原点几像素。</param>
        /// <param name="y">那一片像素最上一行离数据层原点几像素。</param>
        /// <param name="width">那一片几像素宽。</param>
        /// <param name="height">那一片几像素高。</param>
        public DeepCells(TerrainPaint paint, int x, int y, int width, int height)
        {
            var unit = UIMetrics.BaseUnit;
            var half = unit / 2;
            (_left, _top) = (CellOf(x), CellOf(y));
            _width = CellOf(x + width - 1) + 2 - _left;
            var rows = CellOf(y + height - 1) + 2 - _top;
            _deep = new double[_width * rows];
            for (var j = 0; j < rows; j++)
            {
                for (var i = 0; i < _width; i++)
                {
                    _deep[(j * _width) + i] = paint.At(_left + i, _top + j) == OutdoorTerrain.Deep ? 1.0 : 0.0;
                }
            }

            int CellOf(int pixel) => (int)Math.Floor((pixel + 0.5 - half) / unit);
        }

        public double At(int x, int y) => _deep[((y - _top) * _width) + x - _left];
    }
}
