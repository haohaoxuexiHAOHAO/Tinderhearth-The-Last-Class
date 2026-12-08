using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>
/// 一张能走动的图上的交互键：门、委托板与床这类走到跟前就用的东西，与当前操作格那一格，都在这一个节点听、一起挑；
/// 按键提示、鼠标指针与当前操作格那个框也照同一个挑法在这里定。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」：F 与手柄的交互键用范围里离人最近的那一样，鼠标左键照指着的那一样，
/// 都不是就落到当前操作格上（这张图上有地的话）。落到哪判在规则层的 <see cref="InteractPick"/>；
/// 提示出在哪一样上、指针画哪一张、框画不画判在 <see cref="InteractPrompt"/>，读的是同一个挑法。
///
/// 一张图只有这一处听：两处各听各的话，同一下按键先被谁接住看引擎的调用先后，而那不报错，站在床边按一下会又睡又锄。
/// 它不并进那一组出口（<see cref="MapExits"/>）：基地在摆出口之前就要能锄地、能睡觉，城区里又没有地。
/// 门在那一组出口里（<see cref="MapExits.Doors"/>），委托板、床这类在场景里摆在哪都算（<see cref="IMapSpot"/>），
/// 地是挂了 <see cref="IMapGround"/> 的那一片，最多一片。
///
/// 世界停着（界面开着）、输入门面那道闸关着（换图那一段、睡下那一段）时不出提示，指针回到箭头。
///
/// 这几样接得对不对（<see cref="SceneProblems"/>）：有那一组出口的图由它连同自己那一份一起核，换图之前也核；还没摆出口的基地由这里核。
/// </remarks>
public partial class MapInteraction : Node2D
{
    /// <summary>在这张图上走的那个人：站没站进一样东西的范围、离它多远，都量他。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面：按没按交互键、最后用的是键鼠还是手柄都问它。它那道闸关着时（换图那一段、睡下那一段）什么都读不到。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>本场景的界面根。按键提示挂在它世界空间那一层上。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：按键提示的键帽从这里取，字要的像素字体也从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>
    /// 按下那一下能落到的一样：它这一下的情形、挑中了它之后做什么、按键提示上那一句与画在哪。
    /// 那一句与那一点只在提示换到它身上时才取。
    /// </summary>
    private sealed record Choice(InteractPick.Candidate Candidate, Action Take, Func<string> Words, Func<Vector2> PromptPoint);

    private readonly List<IMapSpot> _spots = [];
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private UIRoot _ui = null!;
    private UIArt _art = null!;
    private TextCatalog _text = TextCatalog.Empty;
    private MapExits? _exits;
    private IMapGround? _ground;
    private KeyPrompt? _prompt;

    // 提示现在出在哪一样上、写没写键；没出是 null。只在它变了时才重画。
    private (string Id, bool IsDoor, bool ShowsKey)? _shown;
    private InteractPrompt.PointerShape _pointer = InteractPrompt.PointerShape.Arrow;

    /// <summary>鼠标指针现在画的是哪一张（交给系统的那一种默认指针）。</summary>
    internal InteractPrompt.PointerShape PointerShown => _pointer;

    public override void _Ready()
    {
        // 先不听、不画，全部核过、提示也挂上了再开：_Ready 抛出之后引擎照样每帧调、把按键交过来，而下面那几个字段还是空的。
        SetProcess(false);
        SetProcessUnhandledInput(false);

        var scene = Owner ?? this;
        var problems = SceneProblems(scene, Player, hasDoors: false);
        if (problems.Count > 0)
        {
            // 有那一组出口的图，它连同出口与门的问题一起报（同一张单子），这里不再报一遍；本节点不听、不画。
            if (Owned<MapExits>(scene).Count > 0)
            {
                return;
            }

            throw new InvalidOperationException(
                $"{nameof(MapInteraction)}（节点 {Name}）有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        _player = Player!;
        _router = Router!;
        _ui = UI!;
        _art = UIArtGuard.Require(Art, $"{nameof(MapInteraction)}（节点 {Name}）");

        // 像素主题没有一处替整个场景装，这里不装的话，提示上的字退回引擎默认字体，而那不报错。
        PixelTheme.Install(_art, out _);
        _text = ContentBootstrap.LoadText(ContentBootstrap.BuildCatalog());
        _exits = Owned<MapExits>(scene).FirstOrDefault();
        _spots.AddRange(Owned<IMapSpot>(scene));
        _ground = Owned<IMapGround>(scene).SingleOrDefault();

        // 界面根在它自己的 _Ready 里才建层，谁先就绪看场景树，所以等这一帧所有节点都就绪了再挂提示。
        Callable.From(PlacePrompt).CallDeferred();
    }

    /// <summary>
    /// 本场景里交互那一半哪里不对，一行一处；全对是空的。委托板、床这类东西各自接没接好；地最多一片；
    /// 有门或有这类东西时，要有、也只许有一个接交互键的节点，它自己那几格也要接上。不在场景树上也核得了。
    /// </summary>
    /// <param name="scene">那张图的根节点。</param>
    /// <param name="walker">在这张图上走的那个人：各样东西跟前那一块的掩码要勾上他所在的层。</param>
    /// <param name="hasDoors">那一组出口里有没有门。</param>
    /// <remarks>只有地、没有接交互键的节点时由那一片地自己报（<see cref="BaseField"/>），这里不重复报。</remarks>
    internal static IReadOnlyList<string> SceneProblems(Node scene, CollisionObject2D? walker, bool hasDoors)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var problems = new List<string>();
        var spots = Owned<IMapSpot>(scene);
        foreach (var spot in spots)
        {
            problems.AddRange(spot.Problems(walker));
        }

        var grounds = Owned<IMapGround>(scene);
        if (grounds.Count > 1)
        {
            problems.Add($"本场景里有 {grounds.Count} 片地（{string.Join("、", grounds.Select(g => ((Node)g).Name))}）—— "
                + "一张图只许一片：交互键落到地上时只交给一处");
        }

        var listeners = Owned<MapInteraction>(scene);
        if (listeners.Count > 1)
        {
            problems.Add($"本场景里有 {listeners.Count} 个接交互键的节点（{string.Join("、", listeners.Select(l => l.Name))}）—— "
                + "一张图只许一个，不然按一下会做两件事");
        }
        else if (listeners.Count == 1)
        {
            problems.AddRange(listeners[0].OwnProblems());
        }
        else if (hasDoors || spots.Count > 0)
        {
            problems.Add($"本场景里有门、委托板或床，却没有接交互键的那个节点 —— {HowToAdd}");
        }

        return problems;
    }

    /// <summary>缺了本节点时怎么补，报错里写这一句。</summary>
    internal const string HowToAdd =
        $"在根节点下加一个 Node2D 改名 Interact，附加脚本 src/World/Maps/{nameof(MapInteraction)}.cs，"
        + $"接上 {nameof(Player)}、{nameof(Router)}、{nameof(UI)} 与 {nameof(Art)}";

    /// <summary>本节点自己那几格哪里没接上，一行一处。</summary>
    private IReadOnlyList<string> OwnProblems()
    {
        var where = $"接交互键的那个节点（{Name}）";
        var problems = new List<string>();
        if (Player is null)
        {
            problems.Add($"{where}的 {nameof(Player)} 没接上 —— 要这张图上走的那个人（挂了 {nameof(BaseWalker)} 的节点）");
        }

        if (Router is null)
        {
            problems.Add($"{where}的 {nameof(Router)} 没接上 —— 要输入门面（挂了 {nameof(InputRouter)} 的节点）");
        }

        if (UI is null)
        {
            problems.Add($"{where}的 {nameof(UI)} 没接上 —— 要本场景的界面根（挂了 {nameof(UIRoot)} 的节点），按键提示挂在它上面");
        }

        if (Art is null)
        {
            problems.Add($"{where}的 {nameof(Art)} 没接上 —— 把代码仓 assets/self-drawn/ui/ui_art.tres 拖进那一格，"
                + "按键提示的键帽与字体从它取");
        }

        return problems;
    }

    /// <summary>把按键提示挂到世界空间那一层上，起先藏着；挂完才开始每帧问、才听交互键。</summary>
    private void PlacePrompt()
    {
        var keycap = _art.GlyphKeycap ?? throw new InvalidOperationException(
            $"{nameof(MapInteraction)}（节点 {Name}）的素材资源里少了 glyph/keycap —— 应当已在核素材资源时报过");
        _prompt = new KeyPrompt(keycap);
        _ui.LayerOf(UILayer.WorldSpace).AddChild(_prompt);
        SetProcess(true);
        SetProcessUnhandledInput(true);
    }

    /// <summary>
    /// 每帧照这一刻的情形定按键提示出在哪一样上、鼠标指针画哪一张、当前操作格那个框画不画。
    /// </summary>
    /// <remarks>
    /// 指针与框只在键鼠上看鼠标：手柄上没有指针，框在人身前那一格。指着哪里问引擎记着的鼠标在哪，与当前操作格同一个读法
    /// （<see cref="BaseCellCursor"/>）：人走着、相机跟着走时鼠标不动，指着的那一点也跟着变。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (!_router.Gate.IsOpen)
        {
            Quiet();
            return;
        }

        var device = _router.Device;
        var mouse = device == InputDeviceKind.KeyboardMouse ? GetGlobalMousePosition() : (Vector2?)null;
        var choices = Choices(mouse);
        var candidates = choices.Select(c => c.Candidate).ToList();
        var prompted = InteractPick.Prompted(candidates) is { } thing ? choices.First(c => c.Candidate == thing) : null;

        ShowPrompt(prompted, InteractPrompt.ShowsKey(device));
        SetPointer(mouse is null ? InteractPrompt.PointerShape.Arrow : InteractPrompt.PointerOf(candidates));
        _ground?.ShowCellFrame(InteractPrompt.CellFrameShown(candidates, device));
    }

    /// <summary>世界停下来（开了一层界面）的那一刻，提示藏起来、指针回到箭头：停着时本节点不再每帧问。</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationPaused)
        {
            Quiet();
        }
    }

    /// <summary>离开场景树（换到别的图、基地被摘下）时，指针回到箭头，留着的话下一张图上会是一只手。</summary>
    public override void _ExitTree() => Quiet();

    /// <summary>交互键只在这里听：用一样东西、落到当前操作格，还是什么都不做，照 <see cref="InteractPick"/> 挑。</summary>
    /// <remarks>
    /// 指着哪里照这一下事件自己的坐标换到世界里算，不问引擎记着的鼠标在哪：后者在没有窗口的无头跑里读不到。
    /// 闸关着时输入门面一样都读不到，所以转场中再按一次不会再换一次。界面开着时世界停着，本节点也收不到。
    /// </remarks>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (PressOf(@event) is not { } press)
        {
            return;
        }

        var pointer = press == InteractPick.Press.Pointer && @event is InputEventMouse mouse
            ? ToGlobal(((InputEventMouse)MakeInputLocal(mouse)).Position)
            : (Vector2?)null;
        var choices = Choices(pointer);
        var choice = InteractPick.Pick(choices.Select(c => c.Candidate), press);
        switch (choice.Target)
        {
            case InteractPick.Target.Thing:
                GetViewport().SetInputAsHandled();
                choices.First(c => c.Candidate == choice.Thing).Take();
                break;

            case InteractPick.Target.Nothing:
                GetViewport().SetInputAsHandled();
                GD.Print("[交互] 点了「", choice.Thing!.Value.Id, "」，人不在它跟前，用不了 —— 走近了再点");
                break;

            case InteractPick.Target.Ground when _ground is not null:
                GetViewport().SetInputAsHandled();
                _ground.ActOnCurrentCell();
                break;
        }
    }

    /// <summary>这一下是哪一种按下：鼠标左键，或者别的交互键（F、手柄的交互键）；别的都不算。</summary>
    private InteractPick.Press? PressOf(InputEvent @event) => @event switch
    {
        InputEventMouseButton when _router.IsPressedBy(InputActions.Interact, @event) => InteractPick.Press.Pointer,
        _ when _router.IsPressedBy(InputActions.Interact, @event) => InteractPick.Press.Key,
        _ => null,
    };

    /// <summary>这一刻每一扇门、每一样东西的情形，与挑中它之后做什么。</summary>
    /// <param name="pointer">鼠标指着的那一点，世界坐标；不看指针时（按键那一下、手柄上）是 <c>null</c>。</param>
    private List<Choice> Choices(Vector2? pointer) =>
    [
        .. (_exits?.Doors ?? []).Select(door => new Choice(
            new InteractPick.Candidate(
                door.Door.Name,
                IsDoor: true,
                InReach: door.Door.IsInReach(_player),
                UnderPointer: pointer is { } at && door.Door.IsUnderPointer(at),
                Distance: door.Door.GlobalPosition.DistanceTo(_player.GlobalPosition)),
            door.Use,
            () => InteractPrompt.DoorWords(_text, door.TargetName),
            () => door.Door.PromptPoint)),
        .. _spots.Select(spot => new Choice(
            new InteractPick.Candidate(
                spot.Spot.Name,
                IsDoor: false,
                InReach: spot.IsInReach(_player),
                UnderPointer: pointer is { } at && spot.IsUnderPointer(at),
                Distance: spot.Spot.GlobalPosition.DistanceTo(_player.GlobalPosition)),
            () => spot.Use(_exits),
            () => _text[spot.PromptKey],
            () => spot.PromptPoint)),
    ];

    /// <summary>提示出在这一样上（<c>null</c> 就藏起来）；与现在出的那一个一样就不动。</summary>
    private void ShowPrompt(Choice? prompted, bool showsKey)
    {
        if (_prompt is null)
        {
            return;
        }

        (string, bool, bool)? wanted = prompted is null ? null : (prompted.Candidate.Id, prompted.Candidate.IsDoor, showsKey);
        if (wanted == _shown)
        {
            return;
        }

        _shown = wanted;
        if (prompted is null)
        {
            _prompt.Hide();
            return;
        }

        _prompt.ShowAt(showsKey ? InputHints.LabelOf(InteractPrompt.Key) : null, prompted.Words(), prompted.PromptPoint());
    }

    /// <summary>换系统的默认指针：没指着控件时画的就是它，指着控件时照控件自己的那一种。</summary>
    /// <remarks>
    /// 只在变了时换：换一次引擎就补发一下鼠标移动好让指针当场换上（Godot 文档 Input.set_default_cursor_shape）。
    /// 三张都是作者画的那几张，由 <see cref="CursorSkin"/> 装成手形、禁止与箭头那三种。
    /// </remarks>
    private void SetPointer(InteractPrompt.PointerShape shape)
    {
        if (shape == _pointer)
        {
            return;
        }

        _pointer = shape;
        Input.SetDefaultCursorShape(shape switch
        {
            InteractPrompt.PointerShape.Hand => Input.CursorShape.PointingHand,
            InteractPrompt.PointerShape.Blocked => Input.CursorShape.Forbidden,
            _ => Input.CursorShape.Arrow,
        });
    }

    /// <summary>不出提示、指针回到箭头：闸关着、世界停着、离开场景树时。框不动，下一回每帧问的时候再定。</summary>
    private void Quiet()
    {
        _shown = null;
        if (_prompt is not null && IsInstanceValid(_prompt))
        {
            _prompt.Hide();
        }

        SetPointer(InteractPrompt.PointerShape.Arrow);
    }

    /// <summary>场景里摆的（有主的）那几个某一类节点，摆在哪都算；代码在运行时加的不算。不在场景树上也找得到。</summary>
    private static List<T> Owned<T>(Node scene) => [.. scene.FindChildren("*", "", recursive: true, owned: true).OfType<T>()];
}
