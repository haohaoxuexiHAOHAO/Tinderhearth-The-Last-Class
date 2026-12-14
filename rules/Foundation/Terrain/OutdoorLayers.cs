namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>一个显示格四个角各算哪种地形：<c>null</c> 是不算任何一种。</summary>
/// <param name="TopLeft">左上那个角。</param>
/// <param name="TopRight">右上那个角。</param>
/// <param name="BottomLeft">左下那个角。</param>
/// <param name="BottomRight">右下那个角。</param>
public readonly record struct DisplayCorners(
    OutdoorTerrain? TopLeft, OutdoorTerrain? TopRight, OutdoorTerrain? BottomLeft, OutdoorTerrain? BottomRight);

/// <summary>数据层上刷过的那一片：范围与每一格刷的是哪种地形。由引擎层从数据层读出来，规则层看不见 TileMapLayer。</summary>
/// <remarks>
/// 显示层整层往左上错开半格，所以显示格 (x, y) 的四个角正好落在数据格 (x−1, y−1)、(x, y−1)、(x−1, y)、(x, y) 的中心上。
/// 最外一圈显示格有一半角落在范围之外，那些角按最近的边缘格算，等于把地图边上的地形往外延伸一格：
/// 当成不算任何一种的话，最外一圈会画成交界的那几格，贴着地图边的地面看着像被裁掉了一道边。
/// 范围里没刷的格、刷的那一块没标地形的，照旧不算任何一种：那是漏刷或漏标，照原样画出来，看得见。
/// </remarks>
public sealed class TerrainPaint
{
    private readonly IReadOnlyDictionary<(int X, int Y), OutdoorTerrain?> _cells;

    /// <param name="left">范围最左一列。</param>
    /// <param name="top">范围最上一行。</param>
    /// <param name="width">范围几格宽，至少 1。</param>
    /// <param name="height">范围几格高，至少 1。</param>
    /// <param name="cells">刷过的每一格是哪种地形；刷的那一块没标地形的写 <c>null</c>，没刷的不写。</param>
    public TerrainPaint(int left, int top, int width, int height, IReadOnlyDictionary<(int X, int Y), OutdoorTerrain?> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        (Left, Top, Width, Height, _cells) = (left, top, width, height, cells);
    }

    /// <summary>范围最左一列。</summary>
    public int Left { get; }

    /// <summary>范围最上一行。</summary>
    public int Top { get; }

    /// <summary>范围几格宽。</summary>
    public int Width { get; }

    /// <summary>范围几格高。</summary>
    public int Height { get; }

    /// <summary>要画的显示格：比数据层多一行一列，只多在右下。</summary>
    /// <remarks>
    /// 显示格往左上错开了半格，第一行第一列那几格已经盖住了数据层上边与左边探出去的半格；
    /// 右下那半格要再多一行一列才盖得住。
    /// </remarks>
    public IEnumerable<(int X, int Y)> DisplayCells
    {
        get
        {
            var (left, width) = (Left, Width);
            return Enumerable.Range(Top, Height + 1)
                .SelectMany(y => Enumerable.Range(left, width + 1).Select(x => (x, y)));
        }
    }

    /// <summary>数据格 (x, y) 算哪种地形：范围外按最近的边缘格算；范围里没刷、没标地形的不算任何一种。</summary>
    public OutdoorTerrain? At(int x, int y)
    {
        var cell = (Math.Clamp(x, Left, Left + Width - 1), Math.Clamp(y, Top, Top + Height - 1));
        return _cells.TryGetValue(cell, out var terrain) ? terrain : null;
    }

    /// <summary>显示格 (x, y) 四个角各算哪种地形。</summary>
    public DisplayCorners CornersOf(int x, int y) => new(
        TopLeft: At(x - 1, y - 1), TopRight: At(x, y - 1), BottomLeft: At(x - 1, y), BottomRight: At(x, y));
}

/// <summary>显示层一种地形一层，照叠放顺序从下往上叠：一个显示格在每一层取图块表上的哪一格。</summary>
/// <remarks>
/// 画某一种地形那一层时，压着这种地形、或者压着叠放顺序在它后面那几种的格角，都算这种地形：
/// 上面那一种的底下照样铺着它，交界那几格露出来的才接得上。四个角都算时取这种地形的整块，
/// 按显示格的位置取 (x mod 宽, y mod 高) 那一格，所以一大片看不出按格重复；只有几个角算时照四角编码取那一套里的一格；
/// 一个都不算时这一层这一格空着。裸土在最下面、没有那一套，只在四个角都算时取整块。
/// </remarks>
public static class OutdoorLayers
{
    /// <summary>显示格 (x, y) 在 <paramref name="layer"/> 那一层取图块表上哪一格；这一层这一格空着是 <c>null</c>。</summary>
    /// <param name="layer">画的是哪一种地形那一层。</param>
    /// <param name="corners">这个显示格四个角各算哪种地形。</param>
    /// <param name="x">显示格的列，可以是负数。</param>
    /// <param name="y">显示格的行，可以是负数。</param>
    public static SheetCell? CellAt(OutdoorTerrain layer, DisplayCorners corners, int x, int y)
    {
        var code = (Counts(corners.TopLeft) << 3) | (Counts(corners.TopRight) << 2)
            | (Counts(corners.BottomLeft) << 1) | Counts(corners.BottomRight);
        if (code == 0)
        {
            return null;
        }

        var terrain = OutdoorSheetLayout.Terrains.First(t => t.Terrain == layer);
        if (code == OutdoorSheetLayout.CodeToSetCell.Count - 1)
        {
            var block = terrain.Block;
            return new SheetCell(block.Column + FloorMod(x, block.Width), block.Row + FloorMod(y, block.Height));
        }

        if (terrain.Set is not { } set)
        {
            return null;
        }

        var offset = OutdoorSheetLayout.CodeToSetCell[code];
        return new SheetCell(set.Column + offset.Column, set.Row + offset.Row);

        int Counts(OutdoorTerrain? corner) => corner is { } t && t >= layer ? 1 : 0;
    }

    /// <summary><paramref name="layer"/> 那一层会取到图块表上的哪几格，一行一行、从左到右排。</summary>
    /// <remarks>
    /// 照 <see cref="CellAt"/> 把每一种四角、整块里每一个位置都取一遍得出来，不另写一份：显示层那份 TileSet 少建了哪几格拿它核。
    /// 那一套里四个角都不算与四个角都算的那两格不在里面：前一格空着不画，后一格换成整块。
    /// </remarks>
    public static IReadOnlyList<SheetCell> CellsUsedBy(OutdoorTerrain layer)
    {
        var block = OutdoorSheetLayout.Terrains.First(t => t.Terrain == layer).Block;
        var positions = Enumerable.Range(0, block.Height)
            .SelectMany(y => Enumerable.Range(0, block.Width).Select(x => (X: x, Y: y)))
            .ToList();
        return
        [
            .. Enumerable.Range(1, OutdoorSheetLayout.CodeToSetCell.Count - 1)
                .Select(code => new DisplayCorners(TopLeft: Corner(code, 3), TopRight: Corner(code, 2),
                    BottomLeft: Corner(code, 1), BottomRight: Corner(code, 0)))
                .SelectMany(corners => positions.Select(at => CellAt(layer, corners, at.X, at.Y)))
                .OfType<SheetCell>()
                .Distinct()
                .OrderBy(cell => cell.Row)
                .ThenBy(cell => cell.Column),
        ];

        OutdoorTerrain? Corner(int code, int bit) => ((code >> bit) & 1) == 1 ? layer : null;
    }

    private static int FloorMod(int value, int modulus) => ((value % modulus) + modulus) % modulus;
}
