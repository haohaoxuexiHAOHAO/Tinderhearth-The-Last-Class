namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>数据层里刷的四种地形。</summary>
/// <remarks>
/// 这是图块表认的四种，不是数据层里的地形编号。数据层那份 TileSet 里每种地形排第几，由作者在检查器里接到这几种上，
/// 所以作者在 TileSet 里给地形改名、改顺序，这里不用跟着改。
/// </remarks>
public enum OutdoorTerrain
{
    /// <summary>裸土：只在陆地里头，不挨着水（岸边块只画了草的）。</summary>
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
/// 那一套 16 格（排成 4×4）的左上角：草那一套叠在裸土上，深水那一套叠在浅水上。
/// 裸土与浅水在下面、没有那一套，是 <c>null</c>。
/// </param>
/// <param name="Block">整块：平涂一种颜色。着色器只认这个颜色，往上加花纹与水纹。</param>
public sealed record SheetTerrain(OutdoorTerrain Terrain, SheetCell? Set, SheetRect Block);

/// <summary>岸边那张图块表上的一种块，放在哪一格由数据层算（见 <see cref="OutdoorLayers"/>）。</summary>
/// <remarks>
/// 北、西、东三面是陆地那一格自己带一道草边，北边薄、两侧厚；南边是水那一格上摆一段崖面，崖顶垂着草。
/// 俯视的视角里人从南边看过去，所以只有南岸看得见崖面。
/// </remarks>
public enum ShorePart
{
    /// <summary>北岸：陆地，北边是水。</summary>
    North,

    /// <summary>西岸：陆地，西边是水，北边是陆地。</summary>
    West,

    /// <summary>东岸：陆地，东边是水，北边是陆地。</summary>
    East,

    /// <summary>西北角：陆地，北边、西边是水。</summary>
    NorthWest,

    /// <summary>东北角：陆地，北边、东边是水。</summary>
    NorthEast,

    /// <summary>陆地，西边那一格是台阶处的崖面（陆地往下一行缩进了一格）。</summary>
    LandStepFaceWest,

    /// <summary>陆地，东边那一格是台阶处的崖面。</summary>
    LandStepFaceEast,

    /// <summary>崖面左端：西边是水，东边接着崖面。</summary>
    FaceLeft,

    /// <summary>崖面中间。</summary>
    Face,

    /// <summary>崖面中间一对拱形的左半格，右边紧挨着 <see cref="ArchRight"/>。</summary>
    ArchLeft,

    /// <summary>崖面中间一对拱形的右半格。</summary>
    ArchRight,

    /// <summary>崖面右端：西边接着崖面，东边是水。</summary>
    FaceRight,

    /// <summary>台阶处的崖面：西边是陆地，东边是水。</summary>
    StepFaceLandWest,

    /// <summary>台阶处的崖面：东边是陆地，西边是水。</summary>
    StepFaceLandEast,
}

/// <summary>岸边那张图块表上的一格是哪一种块。</summary>
/// <param name="Part">哪一种块。</param>
/// <param name="Cell">它在表上哪一格。同一种块画了几格的，是几种起伏，按位置轮着取。</param>
public readonly record struct ShorePiece(ShorePart Part, SheetCell Cell);

/// <summary>
/// 室外两张图块表的排法：地面那张每一套、每一块整块在哪里，四角编码到一套里的哪一格；岸边那张每一格是哪一种块。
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
    /// <remarks>每种地形占一列：上面一套，空一行，下面一块整块；两列之间空一列。</remarks>
    public static IReadOnlyList<SheetTerrain> Terrains { get; } =
    [
        new(OutdoorTerrain.Dirt, Set: null, Block: new(Column: 0, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Grass, Set: new(Column: 5, Row: 0), Block: new(Column: 5, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Shallow, Set: null, Block: new(Column: 10, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Deep, Set: new(Column: 15, Row: 0), Block: new(Column: 15, Row: 5, Width: 4, Height: 4)),
    ];

    /// <summary>岸边那张图块表上的每一格，同一种块的几格照轮着取的次序排。</summary>
    /// <remarks>块隔一格摆：第 0、2、4 行，每行的偶数列。</remarks>
    public static IReadOnlyList<ShorePiece> ShorePieces { get; } =
    [
        new(ShorePart.FaceLeft, new(Column: 0, Row: 0)),
        new(ShorePart.Face, new(Column: 2, Row: 0)),
        new(ShorePart.Face, new(Column: 8, Row: 0)),
        new(ShorePart.Face, new(Column: 10, Row: 0)),
        new(ShorePart.ArchLeft, new(Column: 4, Row: 0)),
        new(ShorePart.ArchRight, new(Column: 6, Row: 0)),
        new(ShorePart.FaceRight, new(Column: 12, Row: 0)),
        new(ShorePart.LandStepFaceEast, new(Column: 14, Row: 0)),
        new(ShorePart.StepFaceLandWest, new(Column: 16, Row: 0)),
        new(ShorePart.StepFaceLandEast, new(Column: 18, Row: 0)),
        new(ShorePart.LandStepFaceWest, new(Column: 0, Row: 2)),
        new(ShorePart.West, new(Column: 2, Row: 2)),
        new(ShorePart.West, new(Column: 4, Row: 2)),
        new(ShorePart.West, new(Column: 6, Row: 2)),
        new(ShorePart.North, new(Column: 8, Row: 2)),
        new(ShorePart.North, new(Column: 10, Row: 2)),
        new(ShorePart.North, new(Column: 12, Row: 2)),
        new(ShorePart.North, new(Column: 14, Row: 2)),
        new(ShorePart.North, new(Column: 16, Row: 2)),
        new(ShorePart.North, new(Column: 18, Row: 2)),
        new(ShorePart.North, new(Column: 10, Row: 4)),
        new(ShorePart.NorthEast, new(Column: 0, Row: 4)),
        new(ShorePart.East, new(Column: 2, Row: 4)),
        new(ShorePart.East, new(Column: 4, Row: 4)),
        new(ShorePart.East, new(Column: 6, Row: 4)),
        new(ShorePart.NorthWest, new(Column: 8, Row: 4)),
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

    /// <summary>一种块画了哪几格，照轮着取的次序。</summary>
    public static IReadOnlyList<SheetCell> CellsOf(ShorePart part) =>
        [.. ShorePieces.Where(p => p.Part == part).Select(p => p.Cell)];
}
