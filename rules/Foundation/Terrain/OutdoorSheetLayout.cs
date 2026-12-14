namespace Tinderhearth.Rules.Foundation.Terrain;

/// <summary>室外图块表上的四种地形，照叠放顺序排：前面的在下面，后面的叠在它上面。</summary>
/// <remarks>
/// 这是图块表的格式，不是数据层里的地形编号。数据层那份 TileSet 里每种地形排第几，由作者在检查器里接到这几种上，
/// 所以作者在 TileSet 里给地形改名、改顺序，这里不用跟着改。
/// </remarks>
public enum OutdoorTerrain
{
    /// <summary>裸土：在最下面，只有一块整块，没有那一套。</summary>
    Dirt,

    /// <summary>草：叠在裸土上。</summary>
    Grass,

    /// <summary>浅水：叠在草上。</summary>
    Shallow,

    /// <summary>深水：在最上面，叠在浅水上。</summary>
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

/// <summary>一种地形在图块表上的那两样。</summary>
/// <param name="Terrain">哪一种。</param>
/// <param name="Set">那一套 16 格（排成 4×4）的左上角；裸土在最下面、没有那一套，是 <c>null</c>。</param>
/// <param name="Block">开阔地那一块整块：一个显示格四个角都算这种地形时，按位置从这一块里取一格。</param>
public sealed record SheetTerrain(OutdoorTerrain Terrain, SheetCell? Set, SheetRect Block);

/// <summary>崖那一片里的一种块。</summary>
/// <remarks>
/// 崖是两层普通格子，不按双网格画：底下那一层刷顶面、崖面与楼梯，崖边那一层盖在高处最外一圈上，
/// 曲线外面是平的草色，里面透明、露出底下那一层。北边那几种土顶与草顶各画一套，西边、东边与崖脚两个角两种顶共用。
/// 南边没有崖边：崖面朝南，人从南边看得到它。
/// </remarks>
public enum CliffPart
{
    /// <summary>崖边：土顶的西北角。</summary>
    NorthWestRim,

    /// <summary>崖边：土顶的北沿。</summary>
    NorthRim,

    /// <summary>崖边：土顶的东北角。</summary>
    NorthEastRim,

    /// <summary>崖边：草顶的西北角。</summary>
    GrassNorthWestRim,

    /// <summary>崖边：草顶的北沿。</summary>
    GrassNorthRim,

    /// <summary>崖边：草顶的东北角。</summary>
    GrassNorthEastRim,

    /// <summary>崖边：西边，两种顶共用。</summary>
    WestRim,

    /// <summary>崖边：东边，两种顶共用。</summary>
    EastRim,

    /// <summary>崖边：崖脚的西南角，两种顶共用。</summary>
    SouthWestRim,

    /// <summary>崖边：崖脚的东南角，两种顶共用。</summary>
    SouthEastRim,

    /// <summary>
    /// 顶面。图块表上这几格是裸土整块照搬过去的，只为崖那一片拼出来看着是一块完整的高处；
    /// 地图上刷顶面用那种地形的整块。
    /// </summary>
    Top,

    /// <summary>崖面最上面那一行：崖顶。</summary>
    FaceCap,

    /// <summary>崖面中间那一行：叠几行崖就多高。</summary>
    FaceMid,

    /// <summary>崖面最下面那一行：崖脚，立在草上。</summary>
    FaceFoot,

    /// <summary>草顶的崖顶：草顶的高处用它换掉崖顶那一行。</summary>
    GrassFaceCap,

    /// <summary>楼梯左边那一列：外侧一道墙。</summary>
    StairLeft,

    /// <summary>楼梯中间那几列：一格三级，接几列就多宽。</summary>
    StairMiddle,

    /// <summary>楼梯右边那一列：外侧一道墙。</summary>
    StairRight,
}

/// <summary>崖那一片里一种块占的那几格。</summary>
/// <remarks>
/// 崖边排成几格的，是同一种块的几种起伏，两头一样，随便挨着；顶面、崖面与楼梯排成几格的，
/// 是照着拼成一块高处摆的，看得出拼好的样子。
/// </remarks>
/// <param name="Part">哪一种块。</param>
/// <param name="Area">它占的那几格。</param>
public readonly record struct CliffPiece(CliffPart Part, SheetRect Area);

/// <summary>
/// 室外图块表的排法：每一套、每一块整块、崖那一片每一格在表上的位置与它是哪一种块，以及四角编码到一套里的哪一格。
/// </summary>
/// <remarks>
/// 排法只写在这一处。显示层的画法与崖的载入核对在 C# 里直接读它；交图检查与样板生成器在代码仓 tools/ 下，
/// 由 tools/sheetlib.py 照字面解析这一份，所以下面几张表要守着那份解析的写法：一项一个 new(...)，
/// 格与块的位置、宽高都写具名实参。排法写成检查器里的值，几处各存一份，挪一块要改几处，
/// 漏改的那一处不报错，表现只是画错格子。
///
/// 位置以格计、从图块表左上角数起，一格的边长是界面的基础单位（Rules.UI 的 UIMetrics.BaseUnit）。
/// 图块表定宽，以后加块只往下加行：画过的块不挪位置，地图上已经刷上去的格子才不会跟着错。
/// </remarks>
public static class OutdoorSheetLayout
{
    /// <summary>整张图块表几格宽。</summary>
    public const int WidthCells = 19;

    /// <summary>一套几格见方：16 格排成 4×4。</summary>
    public const int SetSide = 4;

    /// <summary>四角编码到一套里的哪一格：下标是编码，值是那一格相对那一套左上角的位置。</summary>
    /// <remarks>
    /// 编码按「左上、右上、左下、右下」四位拼成 0 到 15，左上是最高位；一个角算这一套的地形记 1。
    /// 0 是四个角都不算，那一格全透明；15 是四个角都算，那一格整格是这种地形。
    ///
    /// 这个顺序是从原先那几张配对图里量出来的：逐格看四个角是哪种地形，16 种组合恰好各一次，
    /// 相邻两格共用的格角也对得上，所以一套 4×4 能当一整张画。图块表的每一套照同一个顺序画，
    /// 一套里的格不要调换位置：调换要跟着改这张表，而漏改不报错，表现只是交界拼错。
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

    /// <summary>四种地形各自的那一套与整块，照叠放顺序：前面的在下面。</summary>
    /// <remarks>每种地形占一列：上面一套，空一行，下面一块整块；两列之间空一列。</remarks>
    public static IReadOnlyList<SheetTerrain> Terrains { get; } =
    [
        new(OutdoorTerrain.Dirt, Set: null, Block: new(Column: 0, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Grass, Set: new(Column: 5, Row: 0), Block: new(Column: 5, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Shallow, Set: new(Column: 10, Row: 0), Block: new(Column: 10, Row: 5, Width: 4, Height: 4)),
        new(OutdoorTerrain.Deep, Set: new(Column: 15, Row: 0), Block: new(Column: 15, Row: 5, Width: 4, Height: 4)),
    ];

    /// <summary>崖边那一层的块。</summary>
    /// <remarks>
    /// 先是土顶那一块高处的最外一圈：北边一行、西边东边各一列、崖脚两个角；然后是草顶另画的北沿与两个北角，
    /// 在土顶那一块下面一行。
    /// </remarks>
    public static IReadOnlyList<CliffPiece> CliffRims { get; } =
    [
        new(CliffPart.NorthWestRim, new(Column: 0, Row: 10, Width: 1, Height: 1)),
        new(CliffPart.NorthRim, new(Column: 1, Row: 10, Width: 14, Height: 1)),
        new(CliffPart.NorthEastRim, new(Column: 15, Row: 10, Width: 1, Height: 1)),
        new(CliffPart.WestRim, new(Column: 0, Row: 11, Width: 1, Height: 5)),
        new(CliffPart.EastRim, new(Column: 15, Row: 11, Width: 1, Height: 5)),
        new(CliffPart.SouthWestRim, new(Column: 0, Row: 16, Width: 1, Height: 1)),
        new(CliffPart.SouthEastRim, new(Column: 15, Row: 16, Width: 1, Height: 1)),
        new(CliffPart.GrassNorthWestRim, new(Column: 0, Row: 17, Width: 1, Height: 1)),
        new(CliffPart.GrassNorthRim, new(Column: 1, Row: 17, Width: 4, Height: 1)),
        new(CliffPart.GrassNorthEastRim, new(Column: 5, Row: 17, Width: 1, Height: 1)),
    ];

    /// <summary>崖底下那一层的块：土顶那一块高处崖边以里的每一格，加上草顶另画的崖顶那一行。</summary>
    /// <remarks>
    /// 楼梯开在南边，从顶面倒数第二行一直到崖脚；它左右的顶面、崖顶、中间与崖脚分成两段写。
    /// </remarks>
    public static IReadOnlyList<CliffPiece> CliffBases { get; } =
    [
        new(CliffPart.Top, new(Column: 1, Row: 11, Width: 14, Height: 1)),
        new(CliffPart.Top, new(Column: 1, Row: 12, Width: 5, Height: 2)),
        new(CliffPart.Top, new(Column: 10, Row: 12, Width: 5, Height: 2)),
        new(CliffPart.FaceCap, new(Column: 1, Row: 14, Width: 5, Height: 1)),
        new(CliffPart.FaceCap, new(Column: 10, Row: 14, Width: 5, Height: 1)),
        new(CliffPart.FaceMid, new(Column: 1, Row: 15, Width: 5, Height: 1)),
        new(CliffPart.FaceMid, new(Column: 10, Row: 15, Width: 5, Height: 1)),
        new(CliffPart.FaceFoot, new(Column: 1, Row: 16, Width: 5, Height: 1)),
        new(CliffPart.FaceFoot, new(Column: 10, Row: 16, Width: 5, Height: 1)),
        new(CliffPart.StairLeft, new(Column: 6, Row: 12, Width: 1, Height: 5)),
        new(CliffPart.StairMiddle, new(Column: 7, Row: 12, Width: 2, Height: 5)),
        new(CliffPart.StairRight, new(Column: 9, Row: 12, Width: 1, Height: 5)),
        new(CliffPart.GrassFaceCap, new(Column: 1, Row: 18, Width: 4, Height: 1)),
    ];
}
