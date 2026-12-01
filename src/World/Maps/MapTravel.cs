using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>换图：在一张图上朝一条出口推够了、或点了一扇门，就换到出口表里写的那张图、站到那个口子的到达点上。摆在基地里。</summary>
/// <remarks>
/// 离开基地时把基地那一整棵树从场景树上摘下来、不释放，回来再挂回去，与打一场仗同一个做法（<see cref="BattleTrip"/>），
/// 所以地、背包、日期与没存档的改动都还在。城区与房子里面那几张图上没有要留的东西，进去时照出口表里写的场景载入，离开时释放。
/// 换图那一方因此只能摆在基地里：它跟着基地一起离开场景树，别的几张图报上来的照样交到它这里。
///
/// 先载入、核过那张图再动场景树：载入不了或对不上时人还在原来那张图上，报错说清缺什么。出口当场换，摘与挂推迟到这一帧末尾，
/// 理由同 <see cref="BattleTrip"/>；门先盖上原来那张图的遮罩、盖满了再换，换过去之后那张图的遮罩揭开，不暂停世界。
/// 从报上来到揭开，两张图的输入都关着，同一帧里睡觉、打仗或再点一次门都开始不了。人在城里时关掉游戏，基地不在树上，
/// 引擎不会替它收拾，那时由本节点释放它。
/// </remarks>
public sealed partial class MapTravel : Node
{
    /// <summary>换图那一段关输入用的名字。</summary>
    private const string GateHolder = "换图";

    /// <summary>基地那一组出口（挂了 <see cref="MapExits"/> 的节点）。基地里推够了、点了门从它报上来。</summary>
    [Export]
    public MapExits? Exits { get; set; }

    /// <summary>基地那片地（挂了 <see cref="BaseField"/> 的节点）。世界状态在它那里，走进别的图时交给那张图读（委托板那几条）。</summary>
    [Export]
    public BaseField? Field { get; set; }

    private MapExits _homeExits = null!;
    private BaseField _field = null!;
    private MapAtlas _atlas = null!;
    private bool _ready;

    // 人不在基地时：摘下来放着的基地、现在挂着的那张图与它那一组出口。人在基地里时三个都是 null。
    private Node? _home;
    private Node? _away;
    private MapExits? _awayExits;

    /// <summary>报上来了、还没换过去的那一趟：从哪一组报的、去哪、已经造好核过的那张图（回基地时为 null）。</summary>
    private sealed record Trip(MapExits From, MapRoute Route, MapDefinition Target, Node? Arriving);

    private Trip? _trip;

    public override void _Ready()
    {
        _homeExits = Exits ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(Exits)} 没接上 —— 要基地那一组出口（挂了 {nameof(MapExits)} 的节点）");
        if (_homeExits.Owner != Owner)
        {
            throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）接的那一组出口（{_homeExits.Name}）不在它所在的这个场景里 —— 要接同一个场景里的那一组");
        }

        _field = Field ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(Field)} 没接上 —— 要基地那片地（挂了 {nameof(BaseField)} 的节点），"
                + "世界状态在它那里，走进酒馆时委托板要读");

        _atlas = MapAtlas.Load(ContentBootstrap.BuildCatalog());
        _ready = true;
        _homeExits.Passed += OnPassed;

        // 那一组出口在它自己的 _Ready 里才认出自己是哪张图，谁先就绪看场景树，所以等这一帧所有节点都就绪了再核。
        Callable.From(RequireHome).CallDeferred();
    }

    // 头一回进树早于 _Ready，那时还没核过，交给 _Ready 接；基地摘下再挂回时 _Ready 不再跑，在这里接回来。
    public override void _EnterTree()
    {
        if (_ready)
        {
            _homeExits.Passed += OnPassed;
        }
    }

    public override void _ExitTree()
    {
        if (_ready)
        {
            _homeExits.Passed -= OnPassed;
        }

        // 基地自己被换走时那一趟已经交出去了；这里还有一趟，就是遮罩盖到一半时关掉了游戏，造好的那张图还没挂上去。
        DropTrip();
    }

    /// <summary>本节点所在的那张图在出口表里得是基地：离开时摘下留着的是它所在的那一张。</summary>
    private void RequireHome()
    {
        // 那一组出口没核过（它自己已经报过错）就不再多报一条。
        if (_homeExits.Map is not { } map || map.Home)
        {
            return;
        }

        throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）摆在图「{map.Id}」里，可出口表里那张图的 home 不是 true —— 换图那一方只摆在基地里");
    }

    /// <summary>一组出口报上来：关上那张图的输入，先造好、核过要去的那张图；出口推迟到这一帧末尾换，门先盖上遮罩再换。</summary>
    private void OnPassed(MapExits from, MapRoute route)
    {
        if (_trip is not null)
        {
            return;
        }

        from.Router!.Gate.Close(GateHolder);
        try
        {
            var target = _atlas.MapOf(route.ToMap);
            _trip = new Trip(from, route, target, target.Home ? null : Instantiate(target));
            if (route.Kind == PassageKind.Door)
            {
                from.Curtain!.PlayFadeOut(Move);
            }
            else
            {
                Callable.From(Move).CallDeferred();
            }
        }
        catch
        {
            // 场景树还没动过，人还在原来那张图上：把关上的输入还回去，人接着走，报错照样抛出去。
            DropTrip();
            from.Router!.Gate.Reopen(GateHolder);
            throw;
        }
    }

    /// <summary>换过去：摘下或拿走原来那张图、挂上要去的那一张，人站到到达点上；门那一趟再揭开遮罩、揭开了才还输入。</summary>
    private void Move()
    {
        var trip = _trip!;
        _trip = null;

        MapExits arriving;
        try
        {
            arriving = trip.Target.Home ? ComeHome(trip.From) : GoTo(trip.From, trip.Arriving!);
        }
        catch
        {
            // 没换过去：揭开原来那张图的遮罩、还回输入，免得画面一直盖着、按什么都没反应。
            trip.From.Curtain?.Abort();
            trip.From.Router!.Gate.Reopen(GateHolder);
            throw;
        }

        // 走门离开的那张图的遮罩还盖着：城区那几张随即释放，基地却是摘下留着的，回来时不能还盖着。
        if (trip.Route.Kind == PassageKind.Door)
        {
            trip.From.Curtain?.Abort();
        }

        arriving.Arrive(trip.Route.ArriveAt);
        var gate = arriving.Router!.Gate;
        var closedHere = gate.Holders.Contains(GateHolder);
        if (trip.Route.Kind == PassageKind.Door)
        {
            // 基地的输入走的时候就关着；新载入的那张图是开着的，揭开之前关上。
            if (!closedHere)
            {
                gate.Close(GateHolder);
            }

            arriving.Curtain!.PlayFadeIn(() => gate.Reopen(GateHolder));
        }
        else if (closedHere)
        {
            gate.Reopen(GateHolder);
        }
    }

    /// <summary>挂上一张城区或房子里面的图：先摘下原来那一张（基地留着、别的释放），再挂上这一张。交回它那一组出口。</summary>
    private MapExits GoTo(MapExits from, Node arriving)
    {
        var tree = from.GetTree();
        var leaving = from.Owner;
        if (leaving.GetParent() != tree.Root)
        {
            arriving.Free();
            throw new InvalidOperationException(
                $"图「{from.Map.Id}」的场景根（{leaving.Name}）不在场景树最上面那一层 —— 换图摘下的是那一整张图，它要直接挂在根上");
        }

        if (from == _homeExits)
        {
            _home = leaving;
            tree.Root.RemoveChild(leaving);
            GD.Print("[城区] 走出基地，基地先摘下来放着，回来时挂回去");
        }
        else if (from == _awayExits)
        {
            Release(_away!, _awayExits!);
        }
        else
        {
            arriving.Free();
            throw new InvalidOperationException($"图「{from.Map.Id}」那一组出口（{from.Name}）既不是基地的，也不是现在挂着的那张图的");
        }

        var exits = arriving.GetChildren().OfType<MapExits>().Single();
        exits.World = _field.World;
        arriving.TreeExiting += OnAwayLeaving;
        exits.Passed += OnPassed;
        tree.Root.AddChild(arriving);
        tree.CurrentScene = arriving;
        _away = arriving;
        _awayExits = exits;
        return exits;
    }

    /// <summary>回到基地：拿走现在这张图，把基地挂回原处。交回基地那一组出口。</summary>
    private MapExits ComeHome(MapExits from)
    {
        var home = _home ?? throw new InvalidOperationException(
            $"图「{from.Map.Id}」的出口或门通向基地，可基地没摘下来 —— 只有别的图上的口子通向基地");

        var tree = from.GetTree();
        Release(_away!, _awayExits!);
        tree.Root.AddChild(home);
        tree.CurrentScene = home;
        _home = null;
        _away = null;
        _awayExits = null;
        GD.Print("[城区] 回到基地，地、背包、日期与没存档的改动都是走之前那样");
        return _homeExits;
    }

    /// <summary>照出口表里写的场景载入一张图、造出来，核过它那一组出口与门。载入不了或对不上就抛，场景树一点不动。</summary>
    private Node Instantiate(MapDefinition target)
    {
        var scene = GD.Load<PackedScene>(target.Scene) ?? throw new InvalidOperationException(
            $"图「{target.Id}」的场景 {target.Scene} 载入不了 —— 出口表里写的这个场景不在工程里");

        var node = scene.Instantiate();
        var exits = node.GetChildren().OfType<MapExits>().ToList();
        IReadOnlyList<string> problems = exits.Count == 1
            ? exits[0].Problems(_atlas, out _)
            : [$"根节点（{node.Name}）下面要正好有一组出口（挂了 {nameof(MapExits)} 的节点），现在有 {exits.Count} 组"];
        if (problems.Count > 0)
        {
            node.Free();
            throw new InvalidOperationException(
                $"图「{target.Id}」（{target.Scene}）有 {problems.Count} 处不对，换不过去，人还在原来那张图上：\n  "
                    + string.Join("\n  ", problems));
        }

        return node;
    }

    /// <summary>拿走一张图：先解掉接在它上面的两处，再摘下、释放。</summary>
    private void Release(Node away, MapExits awayExits)
    {
        awayExits.Passed -= OnPassed;
        away.TreeExiting -= OnAwayLeaving;
        away.GetParent().RemoveChild(away);
        away.QueueFree();
    }

    /// <summary>还没换过去的那一趟作废：造好、还没挂上去的那张图释放掉。</summary>
    private void DropTrip()
    {
        if (_trip?.Arriving is { } arriving && IsInstanceValid(arriving) && !arriving.IsInsideTree())
        {
            arriving.Free();
        }

        _trip = null;
    }

    /// <summary>人不在基地时现在那张图离开了场景树（关掉游戏就是这样）：基地回不去了，释放它（连同本节点），不然它一直留在内存里。</summary>
    private void OnAwayLeaving()
    {
        var home = _home;
        DropTrip();
        _home = null;
        _away = null;
        _awayExits = null;
        home?.Free();
    }
}
