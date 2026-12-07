using Godot;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>一张能走动的图上的交互键：门、委托板与床这类走到跟前就用的东西，与当前操作格那一格，都在这一个节点听、一起挑。</summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」：F 与手柄的交互键用范围里离人最近的那一样，鼠标左键照指着的那一样，
/// 都不是就落到当前操作格上（这张图上有地的话）。落到哪判在规则层的 <see cref="InteractPick"/>。
///
/// 一张图只有这一处听：两处各听各的话，同一下按键先被谁接住看引擎的调用先后，而那不报错，站在床边按一下会又睡又锄。
/// 它不并进那一组出口（<see cref="MapExits"/>）：基地在摆出口之前就要能锄地、能睡觉，城区里又没有地。
/// 门在那一组出口里（<see cref="MapExits.Doors"/>），委托板、床这类在场景里摆在哪都算（<see cref="IMapSpot"/>），
/// 地是挂了 <see cref="IMapGround"/> 的那一片，最多一片。
///
/// 这几样接得对不对（<see cref="SceneProblems"/>）：有那一组出口的图由它连同自己那一份一起核，换图之前也核；还没摆出口的基地由这里核。
/// </remarks>
public partial class MapInteraction : Node2D
{
    /// <summary>在这张图上走的那个人：站没站进一样东西的范围、离它多远，都量他。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面：按没按交互键问它。它那道闸关着时（换图那一段、睡下那一段）什么都读不到。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>按下那一下能落到的一样：它这一下的情形，与挑中了它之后做什么。</summary>
    private sealed record Choice(InteractPick.Candidate Candidate, Action Take);

    private readonly List<IMapSpot> _spots = [];
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private MapExits? _exits;
    private IMapGround? _ground;

    public override void _Ready()
    {
        // 先不听，全部核过再开：_Ready 抛出之后引擎照样把按键交过来，而下面那几个字段还是空的。
        SetProcessUnhandledInput(false);

        var scene = Owner ?? this;
        var exits = Owned<MapExits>(scene);
        var problems = new List<string>();
        if (Player is null)
        {
            problems.Add($"{nameof(Player)} 没接上 —— 要这张图上走的那个人（挂了 {nameof(BaseWalker)} 的节点）");
        }

        if (Router is null)
        {
            problems.Add($"{nameof(Router)} 没接上 —— 要输入门面（挂了 {nameof(InputRouter)} 的节点）");
        }

        // 有那一组出口的图，这几样由它连同别的问题一起报；还没摆出口的基地只有这里报。
        if (exits.Count == 0)
        {
            problems.AddRange(SceneProblems(scene, Player, hasDoors: false));
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{nameof(MapInteraction)}（节点 {Name}）有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        _player = Player!;
        _router = Router!;
        _exits = exits.FirstOrDefault();
        _spots.AddRange(Owned<IMapSpot>(scene));
        _ground = Owned<IMapGround>(scene).SingleOrDefault();
        SetProcessUnhandledInput(true);
    }

    /// <summary>
    /// 本场景里交互那一半哪里不对，一行一处；全对是空的。委托板、床这类东西各自接没接好；地最多一片；
    /// 有门或有这类东西时，要有、也只许有一个接交互键的节点。不在场景树上也核得了。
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
        else if (listeners.Count == 0 && (hasDoors || spots.Count > 0))
        {
            problems.Add($"本场景里有门、委托板或床，却没有接交互键的那个节点 —— {HowToAdd}");
        }

        return problems;
    }

    /// <summary>缺了本节点时怎么补，报错里写这一句。</summary>
    internal const string HowToAdd =
        $"在根节点下加一个 Node2D 改名 Interact，附加脚本 src/World/Maps/{nameof(MapInteraction)}.cs，接上 {nameof(Player)} 与 {nameof(Router)}";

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
    /// <param name="pointer">鼠标左键那一下指着的那一点，世界坐标；按键那一下不看指针，是 <c>null</c>。</param>
    private List<Choice> Choices(Vector2? pointer) =>
    [
        .. (_exits?.Doors ?? []).Select(door => new Choice(
            new InteractPick.Candidate(
                door.Door.Name,
                IsDoor: true,
                InReach: door.Door.IsInReach(_player),
                UnderPointer: pointer is { } at && door.Door.IsUnderPointer(at),
                Distance: door.Door.GlobalPosition.DistanceTo(_player.GlobalPosition)),
            door.Use)),
        .. _spots.Select(spot => new Choice(
            new InteractPick.Candidate(
                spot.Spot.Name,
                IsDoor: false,
                InReach: spot.IsInReach(_player),
                UnderPointer: pointer is { } at && spot.IsUnderPointer(at),
                Distance: spot.Spot.GlobalPosition.DistanceTo(_player.GlobalPosition)),
            () => spot.Use(_exits))),
    ];

    /// <summary>场景里摆的（有主的）那几个某一类节点，摆在哪都算；代码在运行时加的不算。不在场景树上也找得到。</summary>
    private static List<T> Owned<T>(Node scene) => [.. scene.FindChildren("*", "", recursive: true, owned: true).OfType<T>()];
}
