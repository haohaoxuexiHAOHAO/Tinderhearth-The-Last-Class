using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Base;

/// <summary>
/// 当前操作格的光标：算出玩家这一下会作用在哪一格，并给那一格画一个框。
/// </summary>
/// <remarks>
/// 键鼠时取鼠标指的那一格，手柄时取角色身前那一格。两条算法只写在这里，外面统一读
/// <see cref="Cell"/>，所以以后再加逐格动作（锄、播、浇、收、建造摆位）不用分设备各接一遍。
///
/// 够不到的格也画框，只是换成够不到那一张：两张形状不同，不只换色。一律不画的话，玩家按下去
/// 没反应却看不出原因。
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

    /// <summary>素材资源。够得到与够不到那两张框从它取，缺了或缺格当场报错并一次列全。</summary>
    /// <remarks>接的是 <c>assets/self-drawn/ui/ui_art.tres</c>，与随身栏接的是同一份。</remarks>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>玩家这一下会作用在哪一格。所有逐格动作都读这个属性。</summary>
    public Vector2I Cell { get; private set; }

    /// <summary>
    /// <see cref="Cell"/> 够不够得到。够不到时动作要被拒，但框照画，只是换成够不到那一张。
    /// </summary>
    public bool IsWithinReach { get; private set; }

    /// <summary>
    /// 那个框画不画。指着门、床这类东西，或者手柄上有按键提示时不画：按下去用的是那一样，不是这一格。
    /// 由本场景那一个接交互键的节点每帧照规则层的判法设（经那一片地转过来），这里只照着画。
    /// </summary>
    public bool FrameShown
    {
        get => _frameShown;
        set
        {
            if (_frameShown != value)
            {
                _frameShown = value;
                QueueRedraw();
            }
        }
    }

    private bool _frameShown = true;

    // 下面几个是 _Ready 里校验过的非空副本，省掉每帧的判空。
    private TileMapLayer _grid = null!;
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private Texture2D _usable = null!;
    private Texture2D _blocked = null!;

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
        _blocked = HudPlace.Piece(art.WorldCellBlocked?.Texture, "world/cell_blocked");

        // 那两张照一格地往外大一圈画；接的那一层格子不是那么大，框就会套歪，而那不报错。
        var tile = _grid.TileSet.TileSize;
        var drawn = new Vector2I(_usable.GetWidth(), _usable.GetHeight());
        if (drawn != new Vector2I(WorldUILayout.CellCursorSide(tile.X), WorldUILayout.CellCursorSide(tile.Y)))
        {
            throw new InvalidOperationException(
                $"{nameof(BaseCellCursor)} 接的那一层（{_grid.Name}）格子是 {tile}，当前操作格那两张是 {drawn}，"
                    + $"要比一格地四边各大 {WorldUILayout.CellCursorOutset} 像素 —— 接的多半不是地面那一层");
        }

        if (ReachInCells < 1)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseCellCursor)}（节点 {Name}）的 {nameof(ReachInCells)} 是 {ReachInCells} —— "
                    + "这个量没有默认值，要在检查器里填一个至少为 1 的数"
                    + "（形状固定是十字、不含斜角，这个数只决定伸多远，填多少实机试）");
        }

        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        Vector2I playerCell = CellOf(_player.GlobalPosition);
        Vector2I target = _router.Device == InputDeviceKind.Gamepad
            ? playerCell + _player.Facing
            : CellOf(GetGlobalMousePosition());

        var reachable = WithinReach(target - playerCell);

        // 只在格子或可及状态真的变了才重画。这一格多数帧都不动，每帧重画是白算的。
        if (target != Cell || reachable != IsWithinReach)
        {
            Cell = target;
            IsWithinReach = reachable;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (!_frameShown)
        {
            return;
        }

        Vector2I tileSize = _grid.TileSet.TileSize;
        Vector2 center = ToLocal(_grid.ToGlobal(_grid.MapToLocal(Cell)));
        var corner = center - ((Vector2)tileSize / 2f) - (Vector2.One * WorldUILayout.CellCursorOutset);

        // 两张都只勾边、中间透明。整格填色会盖住格子上的作物，而「这一格能不能收」要靠看作物。
        DrawTexture(IsWithinReach ? _usable : _blocked, corner);
    }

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
