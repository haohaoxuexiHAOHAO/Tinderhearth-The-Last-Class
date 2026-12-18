namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>数据层里刷的四种地形。</summary>
/// <remarks>
/// 这是图块表认的四种，不是数据层里的地形编号。数据层那份 TileSet 里每种地形排第几，由作者在检查器里接到这几种上，
/// 所以作者在 TileSet 里给地形改名、改顺序，这里不用跟着改。
/// </remarks>
public enum OutdoorTerrain
{
    /// <summary>裸土：只在陆地里头，不挨着水，斜角上也不挨（岸边块只画了草的）。</summary>
    Dirt,

    /// <summary>草。</summary>
    Grass,

    /// <summary>浅水。</summary>
    Shallow,

    /// <summary>深水：叠在浅水上。</summary>
    Deep,
}

/// <summary>图块表上的一格，以格计，从左上角数起。</summary>
/// <param name="Column">第几列。</param>
/// <param name="Row">第几行。</param>
public readonly record struct SheetCell(int Column, int Row);

/// <summary>图块表上的一块：左上角那一格与宽高，以格计。</summary>
/// <param name="Column">左上角那一格在第几列。</param>
/// <param name="Row">左上角那一格在第几行。</param>
/// <param name="Width">几格宽。</param>
/// <param name="Height">几格高。</param>
public readonly record struct SheetRect(int Column, int Row, int Width, int Height)
{
    /// <summary>最右那一格的下一列。</summary>
    public int Right => Column + Width;

    /// <summary>最下那一行的下一行。</summary>
    public int Bottom => Row + Height;

    /// <summary>这一块里的每一格，一行一行、从左到右。</summary>
    public IEnumerable<SheetCell> Cells
    {
        get
        {
            var (column, width) = (Column, Width);
            return Enumerable.Range(Row, Height)
                .SelectMany(row => Enumerable.Range(column, width).Select(c => new SheetCell(c, row)));
        }
    }
}

/// <summary>一种地形在地面那张图块表上的那两样。</summary>
/// <param name="Terrain">哪一种。</param>
/// <param name="Set">
/// 那一套 16 格（排成 4×4）的左上角：草那一套叠在裸土上。别的三种没有那一套，是 <c>null</c>：
/// 裸土与浅水在下面；深水与浅水的交界由代码照数据层算（<see cref="DeepEdges"/>），不用图块。
/// </param>
/// <param name="Block">
/// 整块：平涂一种颜色。草、裸土与浅水的着色器只认这个颜色，往上加花纹与水纹；深水不铺图块，
/// 它的整块只给数据层的深水标记瓦片用，颜色要与深水材质里的底色一样。
/// </param>
public sealed record SheetTerrain(OutdoorTerrain Terrain, SheetCell? Set, SheetRect Block);

/// <summary>岸边那张图块表上的一格：它四个角上哪几个是陆地，和它在表上哪一格。</summary>
/// <param name="Corners">
/// 四角编码，跟 <see cref="OutdoorSheetLayout.CodeToSetCell"/> 同一个拼法：「左上、右上、左下、右下」四位，左上是最高位，
/// 一个角是陆地记 1。陆地是草或裸土，水与没刷的格都不算。
/// </param>
/// <param name="Cell">它在表上哪一格。同一种四角画了几格的，是几种起伏，按位置轮着取。</param>
/// <remarks>
/// 岸边块跟草那一套一样画在错开半格的显示格上，一格跨四个数据格的角（见 <see cref="OutdoorLayers"/>）。
/// 北、西、东三面是一道草边；南边那一面陆地底下垂着一段崖面，崖面挂进南边那一格水的上半截。
/// 俯视的视角里人从南边看过去，所以只有南岸看得见崖面。
/// </remarks>
public readonly record struct ShorePiece(int Corners, SheetCell Cell);

/// <summary>
/// 室外两张图块表的排法：地面那张每一套、每一块整块在哪里，四角编码到一套里的哪一格；岸边那张每一格是哪一种四角。
/// </summary>
/// <remarks>
/// 排法只写在这一处。画显示层的代码直接读它；交图检查在代码仓 tools/ 下，由 tools/sheetlib.py 照字面解析这一份，
/// 所以下面几张表要守着那份解析的写法：一项一个 new(...)，格与块的位置、宽高都写具名实参。
///
/// 位置以格计、从图块表左上角数起，一格的边长是界面的基础单位（Rules.UI 的 UIMetrics.BaseUnit）。
/// 两张表定宽，以后加块只往下加行：画过的块不挪位置。崖顶的高台与楼梯是作者在 Godot 里手摆的，不在这里。
/// </remarks>
public static class OutdoorSheetLayout
{
    /// <summary>两张图块表都是几格宽。</summary>
    public const int WidthCells = 19;

    /// <summary>一套几格见方：16 格排成 4×4。</summary>
    public const int SetSide = 4;

    /// <summary>四角编码到一套里的哪一格：下标是编码，值是那一格相对那一套左上角的位置。</summary>
    /// <remarks>
    /// 编码按「左上、右上、左下、右下」四位拼成 0 到 15，左上是最高位；一个角算这一套的地形记 1。
    /// 0 是四个角都不算，那一格全透明；15 是四个角都算，那一格整格是这种地形。
    ///
    /// 16 种组合各一格，相邻两格共用的格角也对得上，所以一套 4×4 能当一整张画。一套里的格不要调换位置：
    /// 调换要跟着改这张表，而漏改不报错，表现只是交界拼错。
    /// </remarks>
    public static IReadOnlyList<SheetCell> CodeToSetCell { get; } =
    [
        new(Column: 0, Row: 3), // 0000 四个角都不算
        new(Column: 1, Row: 3), // 0001
        new(Column: 0, Row: 0), // 0010
        new(Column: 3, Row: 0), // 0011
        new(Column: 0, Row: 2), // 0100
        new(Column: 1, Row: 0), // 0101
        new(Column: 2, Row: 3), // 0110
        new(Column: 1, Row: 1), // 0111
        new(Column: 3, Row: 3), // 1000
        new(Column: 0, Row: 1), // 1001
        new(Column: 3, Row: 2), // 1010
        new(Column: 2, Row: 0), // 1011
        new(Column: 1, Row: 2), // 1100
        new(Column: 2, Row: 2), // 1101
        new(Column: 3, Row: 1), // 1110
        new(Column: 2, Row: 1), // 1111 四个角都算
    ];

    /// <summary>地面那张图块表上，四种地形各自的那一套与整块。</summary>
    /// <remarks>
    /// 每种地形占一列：上面留一套的位置，空一行，下面一块整块；两列之间空一列。只有草画了那一套，
    /// 别的三列上面那 4×4 格空着，画了东西交图检查会报。
    /// </remarks>
    public static IReadOnlyList<SheetTerrain> Terrains { get; } =
    [
        new(OutdoorTerrain.Dirt, Set: null, Block: new(Column: 0, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Grass, Set: new(Column: 5, Row: 0), Block: new(Column: 5, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Shallow, Set: null, Block: new(Column: 10, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Deep, Set: null, Block: new(Column: 15, Row: 5, Width: 4, Height: 4)),
    ];

    /// <summary>岸边那张图块表上的每一格，同一种四角的几格照轮着取的次序排。</summary>
    /// <remarks>
    /// 有陆地也有水的四角一共十四种，斜对角那两种（只有左上与右下是陆地、只有右上与左下是陆地）没有块，
    /// 那样刷的地方报出来、空着（见 <see cref="OutdoorLayers"/>）。块隔一格摆：第 0、2 行，每行的偶数列。
    /// 下面的注释写的是那一格画着陆地的哪一处：只有右下一个角是陆地，那一格画的是这片陆地的西北角。
    /// </remarks>
    public static IReadOnlyList<ShorePiece> ShorePieces { get; } =
    [
        new(Corners: 0b0100, Cell: new(Column: 0, Row: 0)), // 西南角：崖面左端
        new(Corners: 0b1000, Cell: new(Column: 2, Row: 0)), // 东南角：崖面右端
        new(Corners: 0b1101, Cell: new(Column: 4, Row: 0)), // 左下是水：西边往南缩进一格，或水塘的东北角
        new(Corners: 0b1110, Cell: new(Column: 6, Row: 0)), // 右下是水：东边往南缩进一格，或水塘的西北角
        new(Corners: 0b0111, Cell: new(Column: 8, Row: 0)), // 左上是水：西边往南多出一格，或水塘的东南角
        new(Corners: 0b1011, Cell: new(Column: 10, Row: 0)), // 右上是水：东边往南多出一格，或水塘的西南角
        new(Corners: 0b0001, Cell: new(Column: 12, Row: 0)), // 西北角
        new(Corners: 0b0010, Cell: new(Column: 14, Row: 0)), // 东北角
        new(Corners: 0b1100, Cell: new(Column: 16, Row: 0)), // 南岸崖面
        new(Corners: 0b1100, Cell: new(Column: 18, Row: 0)),
        new(Corners: 0b1100, Cell: new(Column: 0, Row: 2)),
        new(Corners: 0b0101, Cell: new(Column: 2, Row: 2)), // 西岸
        new(Corners: 0b0101, Cell: new(Column: 4, Row: 2)),
        new(Corners: 0b0101, Cell: new(Column: 6, Row: 2)),
        new(Corners: 0b1010, Cell: new(Column: 8, Row: 2)), // 东岸
        new(Corners: 0b1010, Cell: new(Column: 10, Row: 2)),
        new(Corners: 0b1010, Cell: new(Column: 12, Row: 2)),
        new(Corners: 0b0011, Cell: new(Column: 14, Row: 2)), // 北岸
        new(Corners: 0b0011, Cell: new(Column: 16, Row: 2)),
        new(Corners: 0b0011, Cell: new(Column: 18, Row: 2)),
    ];

    /// <summary>地面那张图块表用到第几行为止（不含）：图块表至少要这么高。</summary>
    public static int GroundRows =>
        Terrains.Max(t => Math.Max(t.Block.Bottom, t.Set is { } set ? set.Row + SetSide : 0));

    /// <summary>岸边那张图块表用到第几行为止（不含）。</summary>
    public static int ShoreRows => ShorePieces.Max(p => p.Cell.Row + 1);

    /// <summary>地面那张图块表上要建图块的每一格：每一套 16 格与每一块整块，一行一行、从左到右。</summary>
    public static IReadOnlyList<SheetCell> GroundCells { get; } =
    [
        .. Terrains
            .SelectMany(t => t.Set is { } set
                ? t.Block.Cells.Concat(new SheetRect(set.Column, set.Row, SetSide, SetSide).Cells)
                : t.Block.Cells)
            .Distinct()
            .OrderBy(cell => cell.Row)
            .ThenBy(cell => cell.Column),
    ];

    /// <summary>一种地形在地面那张图块表上的那两样。</summary>
    public static SheetTerrain TerrainOf(OutdoorTerrain terrain) => Terrains.First(t => t.Terrain == terrain);

    /// <summary>一种四角在岸边那张上画了哪几格，照轮着取的次序；没画的（斜对角那两种）是空的。</summary>
    public static IReadOnlyList<SheetCell> ShoreCellsOf(int corners) =>
        [.. ShorePieces.Where(p => p.Corners == corners).Select(p => p.Cell)];
}
