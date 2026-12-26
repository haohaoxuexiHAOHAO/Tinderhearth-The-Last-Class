using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>格子上这一刻要标出来的那几样，全按格坐标给。</summary>
/// <param name="Reachable">用剩下的行动力走得到的格子。</param>
/// <param name="ReachableIfConverted">要把那一件占回合的事换成再走满一次才走得到的格子。</param>
/// <param name="Path">指着的那一格要走的那条路，不含起点、含终点；没有就是空表。</param>
/// <param name="Current">轮到的那个人站在哪一格；没人可标时是 <c>null</c>。</param>
/// <param name="Targets">瞄准时打得着的那几个人站的格子。</param>
/// <param name="Hovered">鼠标指着哪一格；指在界面上或屋子外面时是 <c>null</c>。</param>
/// <param name="HoveredUsable">点下去那一格有没有用：走得到、瞄着的技能放得到那一格的人身上，或者拿得了那一格够得着的包裹。</param>
public sealed record BoardView(
    IReadOnlySet<GridCell> Reachable,
    IReadOnlySet<GridCell> ReachableIfConverted,
    IReadOnlyList<GridCell> Path,
    GridCell? Current,
    IReadOnlySet<GridCell> Targets,
    GridCell? Hovered,
    bool HoveredUsable)
{
    /// <summary>什么都不标。没人等玩家操作时（没人操作的那个人在动、在播动作、分出了胜负）用它。</summary>
    public static BoardView Empty { get; } = new(
        new HashSet<GridCell>(), new HashSet<GridCell>(), [], null, new HashSet<GridCell>(), null, false);
}

/// <summary>格子上那几样记号：入口在哪、留在原地的包裹在哪、能走到哪、换了才走得到哪、要走的那条路、轮到谁、瞄准时能打谁、鼠标指着哪一格。</summary>
/// <remarks>
/// 能走到的两种画成不同的形状，不只换色（设计仓 production/界面绘制约定.md：相反的意思靠形状分开）：剩下的行动力走得到的画一圈，
/// 换了才走得到的只画四个角。鼠标指着的那一格用作者画的当前操作格那两张（够得到、够不到），其余记号是代码画的几块色，
/// 颜色取色板里的几档（<see cref="HudPalette"/>），尺寸在 <see cref="WorldUILayout"/>。记号作者画好之后换成他的件。
///
/// 战斗区域的入口那一格一直标着，别人在动、分出胜负时也不撤：玩家要随时看得出往哪走回去撤离。借的是作者画的建造预览里
/// 「门前那一格」那一张（<c>world/place_door</c>：一格的框加一个箭头），与要清的目标头顶那面小旗形状不同；入口的记号画好之后换掉。
/// 留在原地的包裹也一直画着，画作者画的那一张（<see cref="ParcelIcon"/>），还没画是一个只描边的占位框。
///
/// 格坐标与世界坐标的换算跟着那一间屋的地面那一层走，所以本节点要与那一层摆在同一个位置上（<see cref="BattleStage"/> 核）。
/// </remarks>
public sealed partial class BattleBoard : Node2D
{
    private TileMapLayer _grid = null!;
    private Texture2D _usable = null!;
    private Texture2D _blocked = null!;
    private Texture2D? _entranceMark;
    private GridCell? _entrance;
    private Texture2D? _parcelMark;
    private IReadOnlyCollection<GridCell> _parcels = [];
    private BoardView _view = BoardView.Empty;

    /// <summary>
    /// 接上地面那一层、素材资源、入口那一格与包裹画成什么（讨伐那一间屋没有入口、不掉东西，两样都给 <c>null</c>）。
    /// 由 <see cref="BattleStage"/> 在就绪时调一次。
    /// </summary>
    internal void Bind(TileMapLayer grid, UIArt art, GridCell? entrance, Texture2D? parcel)
    {
        _grid = grid;
        _usable = HudPlace.Piece(art.WorldCellUsable?.Texture, "world/cell_usable");
        _blocked = HudPlace.Piece(art.WorldCellBlocked?.Texture, "world/cell_blocked");
        _entrance = entrance;
        _entranceMark = entrance is null ? null : HudPlace.Piece(art.WorldPlaceDoor, "world/place_door");
        _parcelMark = parcel;
        QueueRedraw();
    }

    /// <summary>留在原地的包裹在哪几格。局面变了时调，播着的时候也照旧画着，不跟着别的记号撤。</summary>
    internal void ShowParcels(IReadOnlyCollection<GridCell> cells)
    {
        _parcels = cells ?? throw new ArgumentNullException(nameof(cells));
        QueueRedraw();
    }

    /// <summary>换成这一份。只在鼠标换了一格、局面变了时调，不每帧调。</summary>
    internal void Show(BoardView view)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_grid is null)
        {
            return;
        }

        var ink = PixelTheme.Ink;
        var dim = PixelTheme.ToColor(HudPalette.Dim);
        var hot = PixelTheme.ToColor(HudPalette.Hot);
        var inset = Vector2.One * WorldUILayout.ReachMarkInset;
        var mark = Tile - (inset * 2);

        // 入口画在最底下：走得到的那一圈、要走的路与鼠标指着的那一格都压在它上面，看得出那一格也走得到。
        if (_entrance is { } entrance && _entranceMark is { } door)
        {
            DrawTexture(door, CornerOf(entrance));
        }

        // 包裹也在地上，压在入口上面、记号下面：它不挡路，走得到的那一圈照样画在它那一格上；站在上面的人画在它上面（站位那一层在本节点之上）。
        if (_parcelMark is { } parcel)
        {
            foreach (var cell in _parcels)
            {
                DrawTexture(parcel, CornerOf(cell));
            }
        }

        foreach (var cell in _view.Reachable)
        {
            Ring(new Rect2(CornerOf(cell) + inset, mark), ink);
        }

        foreach (var cell in _view.ReachableIfConverted)
        {
            Corners(new Rect2(CornerOf(cell) + inset, mark), dim);
        }

        foreach (var cell in _view.Targets)
        {
            Ring(new Rect2(CornerOf(cell), Tile), hot);
        }

        if (_view.Current is { } current)
        {
            Corners(new Rect2(CornerOf(current), Tile), hot);
        }

        var dot = Vector2.One * WorldUILayout.PathDotSide;
        foreach (var cell in _view.Path)
        {
            DrawRect(new Rect2(CornerOf(cell) + ((Tile - dot) / 2), dot), hot);
        }

        if (_view.Hovered is { } hovered)
        {
            DrawTexture(_view.HoveredUsable ? _usable : _blocked, CornerOf(hovered) - (Vector2.One * WorldUILayout.CellCursorOutset));
        }
    }

    private Vector2 Tile => _grid.TileSet.TileSize;

    /// <summary>这一格的左上角，本节点的坐标。</summary>
    private Vector2 CornerOf(GridCell cell) =>
        ToLocal(_grid.ToGlobal(_grid.MapToLocal(new Vector2I(cell.X, cell.Y)))) - (Tile / 2);

    /// <summary>沿这一块的边描一圈，一像素宽。用实心的细条拼，不用描边线：描边线会落在半像素上。</summary>
    private void Ring(Rect2 rect, Color color)
    {
        var x = new Vector2(rect.Size.X, 1);
        var y = new Vector2(1, rect.Size.Y);
        DrawRect(new Rect2(rect.Position, x), color);
        DrawRect(new Rect2(rect.Position + new Vector2(0, rect.Size.Y - 1), x), color);
        DrawRect(new Rect2(rect.Position, y), color);
        DrawRect(new Rect2(rect.Position + new Vector2(rect.Size.X - 1, 0), y), color);
    }

    /// <summary>只描这一块的四个角，每个角两条边各 <see cref="WorldUILayout.CornerTickLength"/> 长。</summary>
    private void Corners(Rect2 rect, Color color)
    {
        var tick = WorldUILayout.CornerTickLength;
        var end = rect.End - Vector2.One;
        foreach (var corner in (Vector2[])[rect.Position, new(end.X, rect.Position.Y), new(rect.Position.X, end.Y), end])
        {
            var dx = corner.X > rect.Position.X ? 1 - tick : 0;
            var dy = corner.Y > rect.Position.Y ? 1 - tick : 0;
            DrawRect(new Rect2(new Vector2(corner.X + dx, corner.Y), new Vector2(tick, 1)), color);
            DrawRect(new Rect2(new Vector2(corner.X, corner.Y + dy), new Vector2(1, tick)), color);
        }
    }
}
