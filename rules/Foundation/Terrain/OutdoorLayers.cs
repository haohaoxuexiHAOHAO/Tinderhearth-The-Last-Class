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
/// 水在下面、陆地叠在上面：陆地边上的岸边块与南岸的崖面带着透明的地方，露出底下的水。
/// 岸边的亮线、崖脚的白浪与倒影不是图块，由引擎层另画一层，夹在浅水与深水之间（见 <see cref="ShoreEffects"/>）。
/// </remarks>
public enum OutdoorLayer
{
    /// <summary>浅水：刷过的每一格都铺浅水整块，陆地底下也铺。数据格上。</summary>
    Shallow,

    /// <summary>深水：照四角画深水那一套，叠在浅水上。错开半格的显示格上。</summary>
    Deep,

    /// <summary>陆地里头：不挨着水的陆地铺草或裸土整块。数据格上。</summary>
    Land,

    /// <summary>草与土交界底下垫的裸土整块：只在四个角都是陆地、草与裸土都有的显示格上。</summary>
    DirtUnder,

    /// <summary>草与土交界：照四角画草那一套，叠在垫的裸土上。显示格上。</summary>
    Grass,

    /// <summary>岸边：挨着水的陆地画岸边块，北边是陆地的水格画崖面。数据格上，用岸边那张图块表。</summary>
    Shore,
}

/// <summary>一层显示层上的一格画图块表上的哪一格。</summary>
/// <param name="X">那一层上的列。</param>
/// <param name="Y">那一层上的行。</param>
/// <param name="Cell">图块表上的哪一格：<see cref="OutdoorLayer.Shore"/> 那一层取岸边那张，别的层取地面那张。</param>
/// <param name="Part">岸边那一层上是哪一种块；别的层是 <c>null</c>。</param>
public readonly record struct PlacedTile(int X, int Y, SheetCell Cell, ShorePart? Part);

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

    /// <summary>数据层上拼不出来的那几处，按行、列排；只报刷过的范围里的格。拼不出来的陆地格在陆地与岸边两层上空着。</summary>
    public IReadOnlyList<ShapeProblem> Problems { get; }

    /// <summary>一层上画的每一格。</summary>
    public IReadOnlyList<PlacedTile> TilesOf(OutdoorLayer layer) => _tiles[layer];
}

/// <summary>显示层每一层画哪几格：照数据层每一格与它四周是哪种地形算。</summary>
/// <remarks>
/// 岸边块放在哪里只看上下左右（见 <see cref="Classify"/>）。作者画的岸边块拼不出来的几种形状报出来、不硬拼：
/// 一格宽的陆地、朝北的内拐角、裸土挨着水或没刷的格、崖面两头接不上（比如往南开的一格宽水口）。
/// 整块与同一种块的几种起伏按位置取，一大片看不出按格重复。
/// </remarks>
public static class OutdoorLayers
{
    /// <summary>这一层画在错开半格的显示格上，不是数据格上。</summary>
    public static bool OnDisplayGrid(OutdoorLayer layer) =>
        layer is OutdoorLayer.Deep or OutdoorLayer.DirtUnder or OutdoorLayer.Grass;

    /// <summary>照数据层算出每一层画哪几格。</summary>
    public static OutdoorPlan Plan(TerrainPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);

        var tiles = Enum.GetValues<OutdoorLayer>().ToDictionary(layer => layer, _ => new List<PlacedTile>());
        var problems = new List<ShapeProblem>();
        var shore = new Dictionary<(int X, int Y), ShorePart>();
        foreach (var (x, y) in paint.DataCells)
        {
            if (paint.At(x, y) is not { } terrain)
            {
                continue;
            }

            tiles[OutdoorLayer.Shallow].Add(new(x, y, BlockCell(OutdoorTerrain.Shallow, x, y), Part: null));
            var (part, reason) = Classify(paint, x, y);
            if (reason is not null)
            {
                if (paint.Contains(x, y))
                {
                    problems.Add(new ShapeProblem(x, y, reason));
                }
            }
            else if (part is { } found)
            {
                shore[(x, y)] = found;
            }
            else if (IsLand(terrain))
            {
                tiles[OutdoorLayer.Land].Add(new(x, y, BlockCell(terrain, x, y), Part: null));
            }
        }

        foreach (var ((x, y), classified) in shore)
        {
            var part = ArchOf(shore, x, y, classified);
            var cells = OutdoorSheetLayout.CellsOf(part);
            tiles[OutdoorLayer.Shore].Add(new(x, y, cells[FloorMod((x * 7) + (y * 3), cells.Count)], part));
        }

        foreach (var (x, y) in paint.DisplayCells)
        {
            DisplayCorners corners = paint.CornersOf(x, y);
            if (SetOrBlock(OutdoorTerrain.Deep, Code(corners, OutdoorTerrain.Deep), x, y) is { } deep)
            {
                tiles[OutdoorLayer.Deep].Add(new(x, y, deep, Part: null));
            }

            OutdoorTerrain?[] all = [corners.TopLeft, corners.TopRight, corners.BottomLeft, corners.BottomRight];
            if (all.All(IsLand) && all.Contains(OutdoorTerrain.Grass) && all.Contains(OutdoorTerrain.Dirt))
            {
                tiles[OutdoorLayer.DirtUnder].Add(new(x, y, BlockCell(OutdoorTerrain.Dirt, x, y), Part: null));
                var grass = SetOrBlock(OutdoorTerrain.Grass, Code(corners, OutdoorTerrain.Grass), x, y)!.Value;
                tiles[OutdoorLayer.Grass].Add(new(x, y, grass, Part: null));
            }
        }

        return new OutdoorPlan(
            tiles.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<PlacedTile>)pair.Value),
            [.. problems.OrderBy(p => p.Y).ThenBy(p => p.X)]);
    }

    /// <summary>数据格 (x, y) 上放哪一种岸边块：不放是 <c>null</c>；拼不出来时给原因。</summary>
    /// <remarks>
    /// 陆地看北、西、东三面是不是陆地：北边是水画北岸（两侧也是水画两个北角），侧面是水画西岸或东岸；
    /// 侧面那一格是台阶处的崖面时换成接台阶的那一块。水格北边是陆地就画一段崖面，西边、东边各是陆地、崖面还是水，
    /// 决定是左端、中间、右端还是台阶处的那一块。
    /// </remarks>
    private static (ShorePart? Part, string? Reason) Classify(TerrainPaint paint, int x, int y)
    {
        var terrain = paint.At(x, y);
        if (!IsLand(terrain))
        {
            return IsFace(paint, x, y) ? FaceOf(paint, x, y) : (null, null);
        }

        bool north = IsLand(paint.At(x, y - 1)), west = IsLand(paint.At(x - 1, y)), east = IsLand(paint.At(x + 1, y));
        if (terrain == OutdoorTerrain.Dirt && !(north && west && east && IsLand(paint.At(x, y + 1))))
        {
            return (null, "裸土挨着水或没刷的格：岸边块与崖面只画了草的，裸土要隔一格草");
        }

        if (!west && !east)
        {
            return (null, "一格宽的陆地：西边、东边都不是陆地，岸边块拼不出来，至少两格宽");
        }

        if (!north)
        {
            ShorePart edge = (west, east) switch
            {
                (false, _) => ShorePart.NorthWest,
                (_, false) => ShorePart.NorthEast,
                _ => ShorePart.North,
            };
            return (edge, null);
        }

        if ((west && !IsLand(paint.At(x - 1, y - 1))) || (east && !IsLand(paint.At(x + 1, y - 1))))
        {
            return (null, "朝北的内拐角：北边与侧面是陆地、斜对角不是，岸边块拼不出来");
        }

        ShorePart? side = (west, east) switch
        {
            (false, _) => IsFace(paint, x - 1, y) ? ShorePart.LandStepFaceWest : ShorePart.West,
            (_, false) => IsFace(paint, x + 1, y) ? ShorePart.LandStepFaceEast : ShorePart.East,
            _ => null,
        };
        return (side, null);
    }

    /// <summary>北边是陆地的水格上那段崖面是哪一块：看西边、东边各是陆地、崖面还是水。</summary>
    private static (ShorePart? Part, string? Reason) FaceOf(TerrainPaint paint, int x, int y)
    {
        var (west, east) = (SideOf(paint, x - 1, y), SideOf(paint, x + 1, y));
        ShorePart? part = (west, east) switch
        {
            (FaceSide.Water, FaceSide.Face) => ShorePart.FaceLeft,
            (FaceSide.Face, FaceSide.Face) => ShorePart.Face,
            (FaceSide.Face, FaceSide.Water) => ShorePart.FaceRight,
            (FaceSide.Land, FaceSide.Water) => ShorePart.StepFaceLandWest,
            (FaceSide.Water, FaceSide.Land) => ShorePart.StepFaceLandEast,
            _ => null,
        };
        return part is null
            ? (null, $"南岸的崖面西边是{Label(west)}、东边是{Label(east)}，崖面两头接不上")
            : (part, null);
    }

    /// <summary>崖面一侧那一格算什么。没刷的格算水：那里没有陆地，崖面在那一头收口。</summary>
    private enum FaceSide
    {
        Water,
        Face,
        Land,
    }

    private static FaceSide SideOf(TerrainPaint paint, int x, int y) => (IsLand(paint.At(x, y)), IsFace(paint, x, y)) switch
    {
        (true, _) => FaceSide.Land,
        (_, true) => FaceSide.Face,
        _ => FaceSide.Water,
    };

    private static string Label(FaceSide side) => side switch
    {
        FaceSide.Land => "陆地",
        FaceSide.Face => "崖面",
        _ => "水",
    };

    /// <summary>水格、北边是陆地：这一格画一段崖面。</summary>
    private static bool IsFace(TerrainPaint paint, int x, int y) =>
        (paint.At(x, y) is OutdoorTerrain.Shallow or OutdoorTerrain.Deep) && IsLand(paint.At(x, y - 1));

    /// <summary>崖面中间每五格里挑一对换成拱形：两格都是崖面中间才换，换了也是成对的。</summary>
    private static ShorePart ArchOf(Dictionary<(int X, int Y), ShorePart> shore, int x, int y, ShorePart part) =>
        part switch
        {
            ShorePart.Face when FloorMod(x, 5) == 1 && shore.GetValueOrDefault((x + 1, y)) == ShorePart.Face => ShorePart.ArchLeft,
            ShorePart.Face when FloorMod(x, 5) == 2 && shore.GetValueOrDefault((x - 1, y)) == ShorePart.Face => ShorePart.ArchRight,
            _ => part,
        };

    private static bool IsLand(OutdoorTerrain? terrain) => terrain is OutdoorTerrain.Grass or OutdoorTerrain.Dirt;

    /// <summary>四角编码：一个角是 <paramref name="terrain"/> 记 1，左上是最高位。</summary>
    private static int Code(DisplayCorners corners, OutdoorTerrain terrain)
    {
        return (Bit(corners.TopLeft) << 3) | (Bit(corners.TopRight) << 2) | (Bit(corners.BottomLeft) << 1) | Bit(corners.BottomRight);

        int Bit(OutdoorTerrain? corner) => corner == terrain ? 1 : 0;
    }

    /// <summary>四角编码取一格：0 是这一格不画；15 取整块；别的取那一套里的一格。</summary>
    private static SheetCell? SetOrBlock(OutdoorTerrain terrain, int code, int x, int y)
    {
        if (code == 0)
        {
            return null;
        }

        if (code == OutdoorSheetLayout.CodeToSetCell.Count - 1)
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
