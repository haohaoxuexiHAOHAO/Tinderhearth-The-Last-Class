using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Base;

/// <summary>
/// 当前操作格：算出玩家这一下会作用在哪一格。用手柄时给那一格画一个框；开荒、锄地按住时，那一格上画那一圈读条。
/// </summary>
/// <remarks>
/// 键鼠时取鼠标指的那一格，手柄时取角色身前那一格。两条算法只写在这里，外面统一读
/// <see cref="Cell"/>，所以以后再加逐格动作（锄、播、浇、收、建造摆位）不用分设备各接一遍。
///
/// 键鼠上不画框：指针本身就指着那一格。指着够不到的格按下去，那一片地在即时提示那一行写离得太远
/// （<see cref="BaseField"/>），不然玩家按下去没反应也找不到原因。手柄没有指针，所以身前那一格画框；
/// 它指不到够不到的格，框只有够得到那一张。
///
/// 可及范围是十字形，斜角一律够不到。原因不是距离，是角色只有上下左右四个朝向：指向斜角他
/// 没有朝向可转，画面上会变成身子朝正面、手在斜着锄。
///
/// 规则出自设计仓 design/界面系统.md 的「当前操作格」一节。
/// </remarks>
public partial class BaseCellCursor : Node2D
{
    /// <summary>做世界坐标与格坐标换算用的瓦片层。</summary>
    /// <remarks>
    /// 必须和 <see cref="BaseField"/> 接的是同一层（也就是耕地层 Tilled）。接了格子大小或位置
    /// 不同的另一层时，框会落在这一格而真正作用的是旁边那一格，引擎不报错。
    /// </remarks>
    [Export]
    public TileMapLayer? GridLayer { get; set; }

    /// <summary>角色。要读他站在哪一格；手柄时还要读他的朝向。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面。这里只用它判断玩家最后用的是键鼠还是手柄。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>可及范围伸多远，按格数算。形状固定是十字，这个值只决定长度。</summary>
    /// <remarks>
    /// 没有默认值，必须在检查器里填，至少 1（1 就是脚下那一格加上下左右四格）。
    /// 填多少要实机试：太小则鼠标指偏一点就够不到，太大则角色看起来手伸得过长。
    /// 定下来之后登进设计仓 design/数值模型.md。
    /// </remarks>
    [Export]
    public int ReachInCells { get; set; }

    /// <summary>素材资源。手柄上那个框与读条那一圈从它取，缺了或缺格当场报错并一次列全。</summary>
    /// <remarks>接的是 <c>assets/self-drawn/ui/ui_art.tres</c>，与随身栏接的是同一份。</remarks>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>玩家这一下会作用在哪一格。所有逐格动作都读这个属性。</summary>
    public Vector2I Cell { get; private set; }

    /// <summary>
    /// <see cref="Cell"/> 够不够得到。够不到时动作被拒，那一片地写一句离得太远；只有键鼠指得到够不到的格。
    /// </summary>
    /// <remarks>
    /// 手柄上那个框一直画，站在床边、门口也画：对一格地做事那个键只对这一格做事，门、床用的是另一个键（工作区根 desc/按键操作.md 的「在基地和城区里」）。
    /// </remarks>
    public bool IsWithinReach { get; private set; }

    /// <summary>最后用的是键鼠还是手柄：即时提示里写不写键看它。</summary>
    public InputDeviceKind Device => _router.Device;

    /// <summary>人这一刻在不在走：按着方向就算，贴着墙按着也算，与他播不播走路那一段同一个判法（<see cref="BaseWalker"/>）。</summary>
    public bool PlayerWalking => _router.MoveDirection() != Vector2.Zero;

    /// <summary>人这一刻脸朝哪一向。</summary>
    public Vector2I PlayerFacing => _player.Facing;

    // 下面几个是 _Ready 里校验过的非空副本，省掉每帧的判空。
    private TileMapLayer _grid = null!;
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private Texture2D _usable = null!;

    // 上一次重画时最后用的是哪一种设备：换了设备，框要画上或擦掉。
    private InputDeviceKind _drawnFor;

    // 开荒、锄地按住时画在这一格正中的那一圈读条；键鼠上没有框，照样画。
    private CastRing _ring = null!;

    public override void _Ready()
    {
        // 先停掉每帧回调，全部校验过了再开。_Ready 抛出之后引擎并不会停掉这个节点，_Process
        // 照旧每帧跑而下面那几个字段还是 null —— 于是说清缺了什么的那一条会被成百条空引用刷走。
        SetProcess(false);

        _grid = GridLayer ?? throw new InvalidOperationException(
            $"{nameof(BaseCellCursor)}（节点 {Name}）的 {nameof(GridLayer)} 没接上 —— "
                + "它要靠一层 TileMapLayer 把世界坐标换成格坐标");

        _player = Player ?? throw new InvalidOperationException(
            $"{nameof(BaseCellCursor)}（节点 {Name}）的 {nameof(Player)} 没接上 —— "
                + "两个设备族都要读角色站在哪一格，手柄那一侧还要读他朝哪一向");

        _router = Router ?? throw new InvalidOperationException(
            $"{nameof(BaseCellCursor)}（节点 {Name}）的 {nameof(Router)} 没接上 —— "
                + "它要靠门面判断最后用的是键鼠还是手柄");

        if (_grid.TileSet is null)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseCellCursor)} 接的那一层（{_grid.Name}）还没有 TileSet —— "
                + "没有 TileSet 就没有格大小，框画不出来");
        }

        var art = UIArtGuard.Require(Art, $"{nameof(BaseCellCursor)}（节点 {Name}）");
        _usable = HudPlace.Piece(art.WorldCellUsable?.Texture, "world/cell_usable");

        // 那个框照一格地往外大一圈画；接的那一层格子不是那么大，框就会套歪，而那不报错。
        var tile = _grid.TileSet.TileSize;
        var drawn = new Vector2I(_usable.GetWidth(), _usable.GetHeight());
        if (drawn != new Vector2I(WorldUILayout.CellCursorSide(tile.X), WorldUILayout.CellCursorSide(tile.Y)))
        {
            throw new InvalidOperationException(
                $"{nameof(BaseCellCursor)} 接的那一层（{_grid.Name}）格子是 {tile}，当前操作格那个框是 {drawn}，"
                    + $"要比一格地四边各大 {WorldUILayout.CellCursorOutset} 像素 —— 接的多半不是地面那一层");
        }

        if (ReachInCells < 1)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseCellCursor)}（节点 {Name}）的 {nameof(ReachInCells)} 是 {ReachInCells} —— "
                    + "这个量没有默认值，要在检查器里填一个至少为 1 的数"
                    + "（形状固定是十字、不含斜角，这个数只决定伸多远，填多少实机试）");
        }

        // 那一圈是现成的两张（world/ring_cast 与 world/ring_cast_fill），由代码挂在本节点下面，场景里不加节点；起先藏着。
        _ring = new CastRing(art) { Name = "HoldRing" };
        AddChild(_ring);
        _ring.Position = CenterOf(Cell);

        SetProcess(true);
    }

    /// <summary>开荒、锄地按住时，这一格上那一圈读条走到哪（0 到 1）；<c>null</c> 就藏起来：松了手、换到了不读条的格。</summary>
    /// <remarks>走到哪由规则层的 <see cref="Rules.Economy.FieldWorkHold"/> 算，那一片地每帧交过来（<see cref="BaseField"/>）。</remarks>
    public void ShowHold(double? progress) =>
        _ring.Set(progress is { } p ? new CastState(Active: true, Progress: p, Interrupted: false) : CastState.Idle);

    public override void _Process(double delta)
    {
        Vector2I playerCell = CellOf(_player.GlobalPosition);
        Vector2I target = _router.Device == InputDeviceKind.Gamepad
            ? playerCell + _player.Facing
            : CellOf(GetGlobalMousePosition());

        var reachable = WithinReach(target - playerCell);
        var device = _router.Device;

        // 只在格子、可及状态或设备真的变了才重画。这一格多数帧都不动，每帧重画是白算的。
        if (target != Cell || reachable != IsWithinReach || device != _drawnFor)
        {
            Cell = target;
            IsWithinReach = reachable;
            _drawnFor = device;
            _ring.Position = CenterOf(Cell);
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        // 键鼠上不画：指针本身就指着那一格。手柄取的是身前那一格，一直够得到。
        if (_drawnFor != InputDeviceKind.Gamepad || !IsWithinReach)
        {
            return;
        }

        Vector2I tileSize = _grid.TileSet.TileSize;
        var corner = CenterOf(Cell) - ((Vector2)tileSize / 2f) - (Vector2.One * WorldUILayout.CellCursorOutset);

        // 只勾边、中间透明。整格填色会盖住格子上的作物，而「这一格能不能收」要靠看作物。
        DrawTexture(_usable, corner);
    }

    /// <summary>这一格的正中，本节点的坐标。框照它往外画，读条那一圈的圆心摆在它上面。</summary>
    private Vector2 CenterOf(Vector2I cell) => ToLocal(_grid.ToGlobal(_grid.MapToLocal(cell)));

    /// <summary>某个世界坐标落在哪一格。</summary>
    private Vector2I CellOf(Vector2 globalPosition) =>
        _grid.LocalToMap(_grid.ToLocal(globalPosition));

    /// <summary>
    /// 相对角色的偏移够不够得到。十字形的判法：两个分量里有一个是 0（排除斜角），
    /// 且两者绝对值之和不超过 <see cref="ReachInCells"/>。
    /// </summary>
    private bool WithinReach(Vector2I delta) =>
        (delta.X == 0 || delta.Y == 0)
        && Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) <= ReachInCells;
}
