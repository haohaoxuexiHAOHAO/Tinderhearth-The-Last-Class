namespace Tinderhearth.Rules.UI;

/// <summary>一张图上哪几个像素画了东西：不透明度大于 0 的算画了，全透明的不算。</summary>
/// <remarks>
/// 讨伐时特效叠没叠上别人照它算（<see cref="Overlaps"/>）：两张图的画布挨着、交着都不算，画了的像素落在同一处才算。
/// 所以屏障中间空着的那一段、小人画布两边透明的那几列，盖着谁都不算叠上。
/// 规则层不认识 Godot 的贴图：引擎层把读到的像素交过来，叠没叠上在这一侧算，测试也在这一侧。
/// </remarks>
public sealed class PixelMask
{
    private readonly bool[] _drawn;

    // 画了的那一块的外框，右、下两边不含；一个像素都没画是 null。先比外框，交不上就不用逐个像素看。
    private readonly (int Left, int Top, int Right, int Bottom)? _bounds;

    /// <param name="width">宽，像素，至少 1。</param>
    /// <param name="height">高，像素，至少 1。</param>
    /// <param name="drawn">每一个像素画没画：从左上角起一行一行排，正好宽乘高那么多个。</param>
    public PixelMask(int width, int height, IReadOnlyList<bool> drawn)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(drawn);
        if (drawn.Count != width * height)
        {
            throw new ArgumentException($"{width}×{height} 的图要 {width * height} 个像素，给了 {drawn.Count} 个", nameof(drawn));
        }

        Width = width;
        Height = height;
        _drawn = [.. drawn];
        var (left, top, right, bottom) = (width, height, -1, -1);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (_drawn[(y * width) + x])
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                }
            }
        }

        _bounds = right < 0 ? null : (left, top, right + 1, bottom + 1);
    }

    /// <summary>宽，像素。</summary>
    public int Width { get; }

    /// <summary>高，像素。</summary>
    public int Height { get; }

    /// <summary>画了的那一块的外框：左、上与宽、高；一个像素都没画是 <c>null</c>。身边冒的小点照它贴着他的轮廓撒。</summary>
    public (int Left, int Top, int Width, int Height)? DrawnBounds =>
        _bounds is { } b ? (b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top) : null;

    /// <summary>一样大的几张叠成一张：哪一张画了那一个像素就算画了。一段帧动画叠成一张，播到哪一帧都照它算。</summary>
    /// <param name="masks">至少一张，每一张一样大。</param>
    public static PixelMask Union(IReadOnlyList<PixelMask> masks)
    {
        ArgumentNullException.ThrowIfNull(masks);
        if (masks.Count == 0)
        {
            throw new ArgumentException("叠成一张至少要一张", nameof(masks));
        }

        var first = masks[0];
        var drawn = new bool[first.Width * first.Height];
        foreach (var mask in masks)
        {
            if (mask.Width != first.Width || mask.Height != first.Height)
            {
                throw new ArgumentException(
                    $"叠成一张的要一样大：有 {first.Width}×{first.Height}，也有 {mask.Width}×{mask.Height}", nameof(masks));
            }

            for (var i = 0; i < drawn.Length; i++)
            {
                drawn[i] |= mask._drawn[i];
            }
        }

        return new PixelMask(first.Width, first.Height, drawn);
    }

    /// <summary>那一个像素画没画；出了图的算没画。</summary>
    public bool Drawn(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && _drawn[(y * Width) + x];

    /// <summary>那一行画了的最左、最右那一格；那一行一个像素都没画，或出了图，是 <c>null</c>。</summary>
    public (int Left, int Right)? RowSpan(int y)
    {
        if (y < 0 || y >= Height)
        {
            return null;
        }

        var left = Enumerable.Range(0, Width).FirstOrDefault(x => _drawn[(y * Width) + x], -1);
        if (left < 0)
        {
            return null;
        }

        return (left, Enumerable.Range(left, Width - left).Last(x => _drawn[(y * Width) + x]));
    }

    /// <summary>这一张的左上角摆在 <paramref name="at"/>、那一张摆在 <paramref name="otherAt"/>，有没有哪一个像素两张都画了。</summary>
    public bool Overlaps(PixelPoint at, PixelMask other, PixelPoint otherAt)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (_bounds is not { } mine || other._bounds is not { } theirs)
        {
            return false;
        }

        var left = Math.Max(at.X + mine.Left, otherAt.X + theirs.Left);
        var right = Math.Min(at.X + mine.Right, otherAt.X + theirs.Right);
        var top = Math.Max(at.Y + mine.Top, otherAt.Y + theirs.Top);
        var bottom = Math.Min(at.Y + mine.Bottom, otherAt.Y + theirs.Bottom);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                if (Drawn(x - at.X, y - at.Y) && other.Drawn(x - otherAt.X, y - otherAt.Y))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
