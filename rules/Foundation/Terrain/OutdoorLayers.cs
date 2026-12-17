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
/// 显示层画到范围外一圈，按最近的边缘格算，等于把地图边上的地形往外延伸一格：地图边上的地面与水不会像被裁掉了一道边。
/// 范围里没刷的格、刷的那一块没标地形的，不算任何一种，哪一层都不画，留一个空洞：那是漏刷或漏标，看得见。
/// 错开半格的显示格 (x, y) 的四个角正好落在数据格 (x−1, y−1)、(x, y−1)、(x−1, y)、(x, y) 的中心上。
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

    /// <summary>数据格上要画的格：范围加外面一圈，一行一行、从左到右。</summary>
    public IEnumerable<(int X, int Y)> DataCells => Span(extra: 0);

    /// <summary>错开半格的显示格上要画的格：比 <see cref="DataCells"/> 多一行一列，只多在右下。</summary>
    /// <remarks>显示格往左上错开了半格，最右一列、最下一行的那半格要再多一行一列才盖得住。</remarks>
    public IEnumerable<(int X, int Y)> DisplayCells => Span(extra: 1);

    /// <summary>数据格 (x, y) 在不在刷过的那个范围里。</summary>
    public bool Contains(int x, int y) => x >= Left && x < Left + Width && y >= Top && y < Top + Height;

    /// <summary>数据格 (x, y) 算哪种地形：范围外按最近的边缘格算；范围里没刷、没标地形的不算任何一种。</summary>
    public OutdoorTerrain? At(int x, int y)
    {
        var cell = (Math.Clamp(x, Left, Left + Width - 1), Math.Clamp(y, Top, Top + Height - 1));
        return _cells.TryGetValue(cell, out var terrain) ? terrain : null;
    }

    /// <summary>显示格 (x, y) 四个角各算哪种地形。</summary>
    public DisplayCorners CornersOf(int x, int y) => new(
        TopLeft: At(x - 1, y - 1), TopRight: At(x, y - 1), BottomLeft: At(x - 1, y), BottomRight: At(x, y));

    private IEnumerable<(int X, int Y)> Span(int extra)
    {
        var (left, width) = (Left, Width);
        return Enumerable.Range(Top - 1, Height + 2 + extra)
            .SelectMany(y => Enumerable.Range(left - 1, width + 2 + extra).Select(x => (x, y)));
    }
}

/// <summary>显示层的几层，照叠放顺序从下往上。</summary>
/// <remarks>
/// 水在下面、陆地叠在上面：岸边块带着透明的地方，露出底下的水。
/// 岸边的亮线、崖脚的白浪与倒影不是图块，由引擎层另画一层，夹在浅水与深水之间（见 <see cref="ShoreEffects"/>）。
/// 只有浅水画在数据格上；别的几层都画在错开半格的显示格上，照一格四个角各是哪种地形挑。
/// </remarks>
public enum OutdoorLayer
{
    /// <summary>浅水：刷过的每一格都铺浅水整块，陆地底下也铺。数据格上。</summary>
    Shallow,

    /// <summary>深水：照四角画深水那一套，叠在浅水上。</summary>
    Deep,

    /// <summary>陆地里头：四个角都是陆地、全是草或全是裸土的显示格，铺那一种的整块。</summary>
    Land,

    /// <summary>草与土交界底下垫的裸土整块：四个角都是陆地、草与裸土都有的显示格。</summary>
    DirtUnder,

    /// <summary>草与土交界：照四角画草那一套，叠在垫的裸土上。</summary>
    Grass,

    /// <summary>岸边：四个角里有陆地也有水的显示格，照四角取岸边那张图块表上的一格。</summary>
    Shore,
}

/// <summary>一层显示层上的一格画图块表上的哪一格。</summary>
/// <param name="X">那一层上的列。</param>
/// <param name="Y">那一层上的行。</param>
/// <param name="Cell">图块表上的哪一格：<see cref="OutdoorLayer.Shore"/> 那一层取岸边那张，别的层取地面那张。</param>
/// <param name="Corners">岸边那一层上是哪一种四角（拼法见 <see cref="ShorePiece.Corners"/>）；别的层是 <c>null</c>。</param>
public readonly record struct PlacedTile(int X, int Y, SheetCell Cell, int? Corners);

/// <summary>数据层上一处拼不出来的地形。</summary>
/// <param name="X">数据格的列。</param>
/// <param name="Y">数据格的行。</param>
/// <param name="Reason">拼不出来的原因，写给作者看。</param>
public sealed record ShapeProblem(int X, int Y, string Reason);

/// <summary>照数据层算出来的显示层：每一层画哪几格，加上拼不出来的那几处。</summary>
public sealed class OutdoorPlan
{
    private readonly IReadOnlyDictionary<OutdoorLayer, IReadOnlyList<PlacedTile>> _tiles;

    internal OutdoorPlan(IReadOnlyDictionary<OutdoorLayer, IReadOnlyList<PlacedTile>> tiles, IReadOnlyList<ShapeProblem> problems) =>
        (_tiles, Problems) = (tiles, problems);

    /// <summary>
    /// 数据层上拼不出来的那几处，按行、列排，一格只报一次；只报刷过的范围里的格。拼不出来的显示格在陆地与岸边两层上空着。
    /// </summary>
    public IReadOnlyList<ShapeProblem> Problems { get; }

    /// <summary>一层上画的每一格。</summary>
    public IReadOnlyList<PlacedTile> TilesOf(OutdoorLayer layer) => _tiles[layer];
}

/// <summary>显示层每一层画哪几格：照每一个显示格四个角上的数据格各是哪种地形算。</summary>
/// <remarks>
/// 岸边块跟交界那两套一样看四个角（见 <see cref="ShorePiece"/>），作者画的块拼不出来的两种形状报出来、不硬拼：
/// 只在斜角上挨着的两格陆地（同一处也是两格水只在斜角上挨着），与裸土挨着水或没刷的格（斜角上挨着也算）。
/// 整块与同一种四角的几种起伏按位置取，一大片看不出按格重复。
/// </remarks>
public static class OutdoorLayers
{
    /// <summary>四个角都算：四角编码的最大值。</summary>
    private const int AllCorners = 0b1111;

    /// <summary>只在斜角上挨着的两种四角：左上与右下是陆地，右上与左下是陆地。</summary>
    private static readonly int[] Diagonals = [0b1001, 0b0110];

    /// <summary>斜角上挨着时写给作者的原因。</summary>
    private const string DiagonalReason = "两格陆地（或两格水）只在斜角上挨着：岸边块没有这一种，连成一片或隔开一格";

    /// <summary>裸土挨水时写给作者的原因。</summary>
    private const string DirtReason = "裸土挨着水或没刷的格（斜角上挨着也算）：岸边块只画了草的，裸土外面要隔一圈草";

    /// <summary>这一层画在错开半格的显示格上，不是数据格上。</summary>
    public static bool OnDisplayGrid(OutdoorLayer layer) => layer is not OutdoorLayer.Shallow;

    /// <summary>照数据层算出每一层画哪几格。</summary>
    public static OutdoorPlan Plan(TerrainPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);

        var tiles = Enum.GetValues<OutdoorLayer>().ToDictionary(layer => layer, _ => new List<PlacedTile>());
        var problems = new Dictionary<(int X, int Y), string>();
        foreach (var (x, y) in paint.DataCells)
        {
            if (paint.At(x, y) is not null)
            {
                tiles[OutdoorLayer.Shallow].Add(new(x, y, BlockCell(OutdoorTerrain.Shallow, x, y), Corners: null));
            }
        }

        foreach (var (x, y) in paint.DisplayCells)
        {
            DisplayCorners corners = paint.CornersOf(x, y);
            if (SetOrBlock(OutdoorTerrain.Deep, Code(corners, terrain => terrain == OutdoorTerrain.Deep), x, y) is { } deep)
            {
                tiles[OutdoorLayer.Deep].Add(new(x, y, deep, Corners: null));
            }

            var land = Code(corners, IsLand);
            if (land == 0)
            {
                continue;
            }

            if (land == AllCorners)
            {
                PlaceLand(tiles, corners, x, y);
                continue;
            }

            if (ProblemOf(corners, land) is { } problem)
            {
                foreach (var cell in CellsWhere(paint, x, y, problem.Corner))
                {
                    problems.TryAdd(cell, problem.Reason);
                }

                continue;
            }

            var cells = OutdoorSheetLayout.ShoreCellsOf(land);
            tiles[OutdoorLayer.Shore].Add(new(x, y, cells[FloorMod((x * 7) + (y * 5), cells.Count)], land));
        }

        return new OutdoorPlan(
            tiles.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<PlacedTile>)pair.Value),
            [.. problems.Select(p => new ShapeProblem(p.Key.X, p.Key.Y, p.Value)).OrderBy(p => p.Y).ThenBy(p => p.X)]);
    }

    /// <summary>四个角都是陆地：全是一种铺那一种的整块；草与裸土都有，先垫一块裸土，草那一套叠在上面。</summary>
    private static void PlaceLand(Dictionary<OutdoorLayer, List<PlacedTile>> tiles, DisplayCorners corners, int x, int y)
    {
        OutdoorTerrain?[] all = [corners.TopLeft, corners.TopRight, corners.BottomLeft, corners.BottomRight];
        if (all.Distinct().Count() == 1)
        {
            tiles[OutdoorLayer.Land].Add(new(x, y, BlockCell(all[0]!.Value, x, y), Corners: null));
            return;
        }

        tiles[OutdoorLayer.DirtUnder].Add(new(x, y, BlockCell(OutdoorTerrain.Dirt, x, y), Corners: null));
        var grass = SetOrBlock(OutdoorTerrain.Grass, Code(corners, terrain => terrain == OutdoorTerrain.Grass), x, y)!.Value;
        tiles[OutdoorLayer.Grass].Add(new(x, y, grass, Corners: null));
    }

    /// <summary>有陆地也有水的显示格拼不出来时：原因，与报在哪几个角上的数据格。拼得出来是 <c>null</c>。</summary>
    private static (string Reason, Func<OutdoorTerrain?, bool> Corner)? ProblemOf(DisplayCorners corners, int land)
    {
        OutdoorTerrain?[] all = [corners.TopLeft, corners.TopRight, corners.BottomLeft, corners.BottomRight];
        if (all.Contains(OutdoorTerrain.Dirt))
        {
            return (DirtReason, terrain => terrain == OutdoorTerrain.Dirt);
        }

        return Diagonals.Contains(land) ? (DiagonalReason, IsLand) : null;
    }

    /// <summary>显示格 (x, y) 四个角上、刷过的范围里、地形合 <paramref name="corner"/> 的那几个数据格。</summary>
    private static IEnumerable<(int X, int Y)> CellsWhere(TerrainPaint paint, int x, int y, Func<OutdoorTerrain?, bool> corner) =>
        new[] { (x - 1, y - 1), (x, y - 1), (x - 1, y), (x, y) }
            .Where(cell => paint.Contains(cell.Item1, cell.Item2) && corner(paint.At(cell.Item1, cell.Item2)));

    private static bool IsLand(OutdoorTerrain? terrain) => terrain is OutdoorTerrain.Grass or OutdoorTerrain.Dirt;

    /// <summary>四角编码：一个角合 <paramref name="counts"/> 记 1，左上是最高位。</summary>
    private static int Code(DisplayCorners corners, Func<OutdoorTerrain?, bool> counts)
    {
        return (Bit(corners.TopLeft) << 3) | (Bit(corners.TopRight) << 2) | (Bit(corners.BottomLeft) << 1) | Bit(corners.BottomRight);

        int Bit(OutdoorTerrain? corner) => counts(corner) ? 1 : 0;
    }

    /// <summary>四角编码取一格：0 是这一格不画；15 取整块；别的取那一套里的一格。</summary>
    private static SheetCell? SetOrBlock(OutdoorTerrain terrain, int code, int x, int y)
    {
        if (code == 0)
        {
            return null;
        }

        if (code == AllCorners)
        {
            return BlockCell(terrain, x, y);
        }

        var set = OutdoorSheetLayout.TerrainOf(terrain).Set!.Value;
        var offset = OutdoorSheetLayout.CodeToSetCell[code];
        return new SheetCell(set.Column + offset.Column, set.Row + offset.Row);
    }

    /// <summary>整块里按位置取一格：(x mod 宽, y mod 高)。</summary>
    private static SheetCell BlockCell(OutdoorTerrain terrain, int x, int y)
    {
        var block = OutdoorSheetLayout.TerrainOf(terrain).Block;
        return new SheetCell(block.Column + FloorMod(x, block.Width), block.Row + FloorMod(y, block.Height));
    }

    private static int FloorMod(int value, int modulus) => ((value % modulus) + modulus) % modulus;
}
