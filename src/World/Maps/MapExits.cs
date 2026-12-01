using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>一张能走动的图上的那一组出口与门：朝出口推够了、点了一扇门就报；走近时在旁边写出那边是哪。图上委托板这类东西的交互键也在这里听。</summary>
/// <remarks>
/// 它是哪张图，照它所在的那个场景文件在出口表里找（<see cref="MapAtlas"/>）。下面每一条出口与每一扇门的名字要与表里那张图一一对上，
/// 对不上的与各条出口、各扇门、各样交互点没接好的几格一次全报（<see cref="Problems"/>）。朝出口推多久从配置读（<see cref="MapConfig"/>），
/// 判在 <see cref="ExitPush"/>；按下那一下落到哪一扇门、还是落到跟前那一样东西上（<see cref="IMapSpot"/>），判在 <see cref="InteractPick"/>。
///
/// 换图本身不在这里，在基地里的 <see cref="MapTravel"/>：离开基地时基地整张摘下留着，换图那一方只能跟着基地活，世界状态也由它交过来
/// （<see cref="World"/>），从这张图出征也交给它（<see cref="Travel"/>）。单独跑一张城区图时没有它，推够了、点了门只打一行日志。旁边那几行字挂在本场景界面根的世界空间那一层上，
/// 随本场景一起释放。
/// </remarks>
public partial class MapExits : Node2D
{
    /// <summary>在这张图上走的那个人。站进出口跟前、站到门口的就是他，换到这张图时也是他站到到达点上。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面：朝哪推、点没点门都问它。它那道闸关着时什么都读不到，推不够也点不动。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>本场景的界面根。旁边那几行字挂在它世界空间那一层上。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：旁边那几行字要像素字体，从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>进出门时盖住画面的那一块：本场景界面根下面的遮罩（挂 <see cref="SleepCurtain"/> 的节点）。这一组里有门就必须接上。</summary>
    /// <remarks>门换图是先盖上、再换、再揭开；只有出口的图换图不过遮罩，可以不接。</remarks>
    [Export]
    public SleepCurtain? Curtain { get; set; }

    /// <summary>朝一条出口推够了，或点了一扇门：哪一组报的、要去哪。一回只报一次。</summary>
    public event Action<MapExits, MapRoute>? Passed;

    /// <summary>人从基地带过来的那一份世界：委托板上那几条、现在几点、冒险评级都在里面。单独跑这张图时是 <c>null</c>。</summary>
    /// <remarks>由换图那一方在挂上这张图之前给（<see cref="MapTravel"/>）；世界的家在基地那片地上，这里只是借过来读。</remarks>
    public CurrentWorld? World { get; internal set; }

    /// <summary>基地里的换图那一方：从这张图出征（委托板上点了出发）要经它走。与 <see cref="World"/> 一起给，单独跑这张图时是 <c>null</c>。</summary>
    public MapTravel? Travel { get; internal set; }

    private sealed record WatchedExit(MapExit Exit, MapExitLink Link, ExitPush Push, string TargetName)
    {
        public ExitLabel? Label { get; set; }
    }

    private sealed record WatchedDoor(MapDoor Door, MapDoorLink Link, string TargetName)
    {
        public ExitLabel? Label { get; set; }
    }

    /// <summary>按下那一下能落到的一样：它这一下的情形，与挑中了它之后做什么。</summary>
    private sealed record Choice(InteractPick.Candidate Candidate, Action Take);

    private readonly List<WatchedExit> _exits = [];
    private readonly List<WatchedDoor> _doors = [];
    private readonly List<IMapSpot> _spots = [];
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private UIRoot _ui = null!;
    private string _mapName = "";

    /// <summary>这是出口表里的哪一张图。核过之后才有。</summary>
    public MapDefinition Map { get; private set; } = null!;

    public override void _Ready()
    {
        // 先停掉每帧回调与点门，全部核过、几行字也挂上了再开，理由同 BaseWalker。
        SetPhysicsProcess(false);
        SetProcessUnhandledInput(false);

        var catalog = ContentBootstrap.BuildCatalog();
        var atlas = MapAtlas.Load(catalog);
        var problems = Problems(atlas, out var map);
        if (problems.Count > 0 || map is null)
        {
            throw new InvalidOperationException(
                $"{nameof(MapExits)}（节点 {Name}）有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        Map = map;
        _player = Player!;
        _router = Router!;
        _ui = UI!;

        // 像素主题没有一处替整个场景装，这里不装的话，旁边的字退回引擎默认字体，而那不报错。
        PixelTheme.Install(UIArtGuard.Require(Art, $"{nameof(MapExits)}（节点 {Name}）"), out _);

        var hold = MapConfig.Load(catalog).ExitHoldSeconds;
        TextCatalog text = ContentBootstrap.LoadText(catalog);
        _mapName = text[map.NameKey];
        foreach (var exit in GetChildren().OfType<MapExit>())
        {
            var link = map.ExitOf(exit.Name)!;
            _exits.Add(new WatchedExit(exit, link, new ExitPush(hold), text[atlas.MapOf(link.ToMap).NameKey]));
        }

        foreach (var door in GetChildren().OfType<MapDoor>())
        {
            var link = map.DoorOf(door.Name)!;
            _doors.Add(new WatchedDoor(door, link, text[atlas.MapOf(link.ToMap).NameKey]));
        }

        _spots.AddRange(Spots());

        // 界面根在它自己的 _Ready 里才建层，谁先就绪看场景树，所以等这一帧所有节点都就绪了再挂字。
        Callable.From(PlaceLabels).CallDeferred();
    }

    /// <summary>
    /// 这一组出口与门哪里不对，一行一处；全对是空的。不在场景树上也核得了：换图那一方挂上一张图之前先核它，核不过人就留在原地。
    /// </summary>
    /// <param name="atlas">出口表。</param>
    /// <param name="map">照本场景文件在表里找到的那一张；找不到为 <c>null</c>。</param>
    public IReadOnlyList<string> Problems(MapAtlas atlas, out MapDefinition? map)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        var problems = new List<string>();

        var scene = (Owner ?? this).SceneFilePath;
        map = atlas.Maps.Values.FirstOrDefault(m => m.Scene == scene);
        if (map is null)
        {
            problems.Add($"场景「{scene}」不在出口表里 —— 内容目录 {MapDefinition.ContentDirectory}/ 下没有一张图的 scene 写的是它");
        }

        if (Player is null)
        {
            problems.Add($"{nameof(Player)} 没接上 —— 要这张图上走的那个人（挂了 {nameof(BaseWalker)} 的节点）");
        }

        if (Router is null)
        {
            problems.Add($"{nameof(Router)} 没接上 —— 要输入门面（挂了 {nameof(InputRouter)} 的节点）");
        }

        if (UI is null)
        {
            problems.Add($"{nameof(UI)} 没接上 —— 要本场景的界面根（挂了 {nameof(UIRoot)} 的节点），旁边的字挂在它上面");
        }

        if (Art is null)
        {
            problems.Add($"{nameof(Art)} 没接上 —— 把代码仓 assets/self-drawn/ui/ui_art.tres 拖进那一格，旁边的字从它装像素字体");
        }

        foreach (var child in GetChildren().Where(c => c is not (MapExit or MapDoor)))
        {
            problems.Add($"「{child.Name}」不是出口也不是门 —— 这一组下面只放挂了 {nameof(MapExit)} 或 {nameof(MapDoor)} 的节点，"
                + "别的东西摆到场景里别处去");
        }

        var exits = GetChildren().OfType<MapExit>().ToList();
        var doors = GetChildren().OfType<MapDoor>().ToList();
        if (doors.Count > 0 && Curtain is null)
        {
            problems.Add($"{nameof(Curtain)} 没接上 —— 这一组里有门，进出门要先盖上遮罩再换图；拖本场景界面根下面那个遮罩"
                + $"（挂了 {nameof(SleepCurtain)} 的节点）");
        }

        if (map is not null)
        {
            problems.AddRange(MapSceneCheck.Problems(map, exits.Select(e => e.Name.ToString()), doors.Select(d => d.Name.ToString())));
        }

        foreach (var exit in exits)
        {
            problems.AddRange(exit.Problems(Player));
        }

        foreach (var door in doors)
        {
            problems.AddRange(door.Problems(Player));
        }

        foreach (var spot in Spots())
        {
            problems.AddRange(spot.Problems(Player));
        }

        return problems;
    }

    /// <summary>本场景里站到跟前按交互键就用的那几样：挂了 <see cref="IMapSpot"/> 的节点，摆在哪都算。不在场景树上也找得到。</summary>
    /// <remarks>只认场景里摆的（有主的）节点，代码在运行时加的不算。</remarks>
    private IReadOnlyList<IMapSpot> Spots() =>
        [.. (Owner ?? this).FindChildren("*", "", recursive: true, owned: true).OfType<IMapSpot>()];

    /// <summary>
    /// 人从这条出口或这扇门走进这张图：站到它的到达点上，出口进来脸朝图里、门进来脸朝那扇门声明的方向；几条出口推着的时长都从零算。
    /// 要在本节点就绪之后调。
    /// </summary>
    public void Arrive(string passageId)
    {
        if (_exits.FirstOrDefault(w => w.Exit.Name == passageId) is { } exit)
        {
            _player.PlaceAt(exit.Exit.ArrivalPoint, exit.Exit.InwardFacing);
        }
        else if (_doors.FirstOrDefault(w => w.Door.Name == passageId) is { } door)
        {
            _player.PlaceAt(door.Door.ArrivalPoint, door.Door.ArrivalFacingVector);
        }
        else
        {
            throw new InvalidOperationException($"图「{Map.Id}」上没有出口或门「{passageId}」，人站不到它的到达点上");
        }

        Settle();
        GD.Print("[城区] 到了「", _mapName, "」，从 ", passageId, " 进来");
    }

    /// <summary>
    /// 人不经哪条出口或哪扇门、直接站到这张图上的一处（出征回来站到基地的回家点上）；几条出口推着的时长都从零算。要在本节点就绪之后调。
    /// </summary>
    /// <param name="feet">站在哪，世界坐标。</param>
    /// <param name="facing">脸朝哪一向。</param>
    /// <param name="what">那一处叫什么，打日志用。</param>
    public void ArriveAt(Vector2 feet, CardinalDirection facing, string what)
    {
        var (x, y) = facing.Step();
        _player.PlaceAt(feet, new Vector2I(x, y));
        Settle();
        GD.Print("[城区] 到了「", _mapName, "」，站在", what, "上");
    }

    /// <summary>刚站到这张图上：几条出口推着的时长都从零算，旁边那几行字先藏起来，走近了再写。</summary>
    private void Settle()
    {
        foreach (var watched in _exits)
        {
            watched.Push.Reset();
        }

        foreach (var label in _exits.Select(w => w.Label).Concat(_doors.Select(w => w.Label)).OfType<ExitLabel>())
        {
            label.Visible = false;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (var watched in _doors)
        {
            watched.Label!.Visible = watched.Door.IsInReach(_player);
        }

        Vector2 move = _router.MoveDirection();
        foreach (var watched in _exits)
        {
            watched.Label!.Visible = watched.Exit.IsNear(_player);
            var pushing = watched.Exit.Direction.IsPushedBy(move.X, move.Y);
            if (watched.Push.Tick(watched.Exit.IsInReach(_player), pushing, delta))
            {
                Report(watched.Exit.Name, $"朝出口 {watched.Exit.Name} 推够了", watched.TargetName, watched.Link.Route);
                return;     // 一帧只报一条：两条出口挨着时，先换走的那一下说了算
            }
        }
    }

    /// <summary>
    /// 点门与按交互键只在这里听：键鼠的鼠标右键进门、要指着门；键鼠的交互键（左键与 F）用跟前那一样东西、不进门；
    /// 手柄的交互键不看指针，门与东西一起比。落到谁身上判在 <see cref="InteractPick"/>。
    /// </summary>
    /// <remarks>
    /// 指着哪里照这一下事件自己的坐标换到世界里算，不问引擎记着的鼠标在哪：后者在没有窗口的无头跑里读不到。
    /// 闸关着时（换图那一段、睡下那一段）输入门面一样都读不到，所以转场中再点一次不会再换一次。界面开着时世界停着，本节点也收不到。
    /// </remarks>
    public override void _UnhandledInput(InputEvent @event)
    {
        if ((_doors.Count == 0 && _spots.Count == 0) || PressOf(@event) is not { } press)
        {
            return;
        }

        var withPointer = press == InteractPick.Press.EnterClick;
        var pointer = @event is InputEventMouse mouse ? ToGlobal(((InputEventMouse)MakeInputLocal(mouse)).Position) : Vector2.Zero;
        var choices = _doors
            .Select(w => new Choice(
                new InteractPick.Candidate(
                    w.Door.Name,
                    IsDoor: true,
                    InReach: w.Door.IsInReach(_player),
                    UnderPointer: withPointer && w.Door.IsUnderPointer(pointer),
                    Distance: w.Door.GlobalPosition.DistanceTo(_player.GlobalPosition)),
                () => Report(w.Door.Name, $"点了门 {w.Door.Name}", w.TargetName, w.Link.Route)))
            .Concat(_spots.Select(spot => new Choice(
                new InteractPick.Candidate(
                    spot.Spot.Name,
                    IsDoor: false,
                    InReach: spot.IsInReach(_player),
                    UnderPointer: false,
                    Distance: spot.Spot.GlobalPosition.DistanceTo(_player.GlobalPosition)),
                () => spot.Use(this))))
            .ToList();

        if (InteractPick.Pick(choices.Select(c => c.Candidate), press) is not { } picked)
        {
            if (withPointer && choices.FirstOrDefault(c => c.Candidate is { IsDoor: true, UnderPointer: true }) is { } missed)
            {
                GD.Print("[城区] 点了门 ", missed.Candidate.Id, "，人不在门口范围里，进不去 —— 走到门口再点");
            }

            return;
        }

        GetViewport().SetInputAsHandled();
        choices.First(c => c.Candidate == picked).Take();
    }

    /// <summary>这一下是哪一种按下：鼠标右键、手柄的交互键、键鼠的交互键；别的都不算。</summary>
    private InteractPick.Press? PressOf(InputEvent @event) => @event switch
    {
        InputEventMouseButton when _router.IsPressedBy(InputActions.EnterInterior, @event) => InteractPick.Press.EnterClick,
        InputEventJoypadButton when _router.IsPressedBy(InputActions.Interact, @event) => InteractPick.Press.GamepadInteract,
        _ when _router.IsPressedBy(InputActions.Interact, @event) => InteractPick.Press.InteractKey,
        _ => null,
    };

    /// <summary>每条出口与每扇门旁挂一行字，写那边是哪，起先藏着；挂完才开始每帧问、才听点门。</summary>
    private void PlaceLabels()
    {
        var layer = _ui.LayerOf(UILayer.WorldSpace);
        foreach (var watched in _exits)
        {
            watched.Label = PlaceLabel(layer, watched.Exit, watched.TargetName);
        }

        foreach (var watched in _doors)
        {
            watched.Label = PlaceLabel(layer, watched.Door, watched.TargetName);
        }

        SetPhysicsProcess(true);
        SetProcessUnhandledInput(true);
    }

    private static ExitLabel PlaceLabel(CanvasLayer layer, Node2D anchor, string text)
    {
        var label = new ExitLabel(text)
        {
            Visible = false,
            // 字落在整像素上：那个节点摆在半个像素上时，字不发虚。
            Position = anchor.GlobalPosition.Round(),
        };
        layer.AddChild(label);
        return label;
    }

    private void Report(string passage, string what, string targetName, MapRoute route)
    {
        GD.Print("[城区] 在「", _mapName, "」", what, "，那边是「", targetName, "」");
        if (Passed is null)
        {
            GD.Print("[城区] 这张图是单独跑的，后面没有基地，换不了图 —— 从基地走过来才换得过去（", passage, "）");
            return;
        }

        Passed.Invoke(this, route);
    }
}
