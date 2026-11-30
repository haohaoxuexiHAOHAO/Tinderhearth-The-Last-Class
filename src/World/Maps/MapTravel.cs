using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>换图：在一张图上朝一条出口推够了，就换到出口表里写的那张图、站到那条出口的到达点上。摆在基地里。</summary>
/// <remarks>
/// 离开基地时把基地那一整棵树从场景树上摘下来、不释放，回来再挂回去，与打一场仗同一个做法（<see cref="BattleTrip"/>），
/// 所以地、背包、日期与没存档的改动都还在。城区那几张图上没有要留的东西，进去时照出口表里写的场景载入，离开时释放。
/// 换图那一方因此只能摆在基地里：它跟着基地一起离开场景树，城区那几张图推够了照样报到它这里。
///
/// 先载入、核过那张图再动场景树：载入不了或对不上时人还在原来那张图上，报错说清缺什么。摘与挂推迟到这一帧末尾，理由同
/// <see cref="BattleTrip"/>。推够那一刻关上原来那张图的输入，同一帧里睡觉或打仗那一条就开始不了；回到基地时打开。
/// 人在城里时关掉游戏，基地不在树上，引擎不会替它收拾，那时由本节点释放它。
/// </remarks>
public sealed partial class MapTravel : Node
{
    /// <summary>换图那一下关输入用的名字。</summary>
    private const string GateHolder = "换图";

    /// <summary>基地那一组出口（挂了 <see cref="MapExits"/> 的节点）。基地里推够了从它报上来。</summary>
    [Export]
    public MapExits? Exits { get; set; }

    private MapExits _homeExits = null!;
    private MapAtlas _atlas = null!;
    private bool _ready;

    // 人在城里时：摘下来放着的基地、现在挂着的那张城区图与它那一组出口。人在基地里时三个都是 null。
    private Node? _home;
    private Node? _away;
    private MapExits? _awayExits;

    // 推够了、还没换过去的那一下。换图推迟到这一帧末尾，这中间再报上来的不算。
    private (MapExits From, MapExitLink Link)? _pending;

    public override void _Ready()
    {
        _homeExits = Exits ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(Exits)} 没接上 —— 要基地那一组出口（挂了 {nameof(MapExits)} 的节点）");
        if (_homeExits.Owner != Owner)
        {
            throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）接的那一组出口（{_homeExits.Name}）不在它所在的这个场景里 —— 要接同一个场景里的那一组");
        }

        _atlas = MapAtlas.Load(ContentBootstrap.BuildCatalog());
        _ready = true;
        _homeExits.Pushed += OnPushed;

        // 那一组出口在它自己的 _Ready 里才认出自己是哪张图，谁先就绪看场景树，所以等这一帧所有节点都就绪了再核。
        Callable.From(RequireHome).CallDeferred();
    }

    // 头一回进树早于 _Ready，那时还没核过，交给 _Ready 接；基地摘下再挂回时 _Ready 不再跑，在这里接回来。
    public override void _EnterTree()
    {
        if (_ready)
        {
            _homeExits.Pushed += OnPushed;
        }
    }

    public override void _ExitTree()
    {
        if (_ready)
        {
            _homeExits.Pushed -= OnPushed;
        }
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

    /// <summary>一组出口报上来推够了：关上那张图的输入，推迟到这一帧末尾再换。</summary>
    private void OnPushed(MapExits from, MapExitLink link)
    {
        if (_pending is not null)
        {
            return;
        }

        from.Router!.Gate.Close(GateHolder);
        _pending = (from, link);
        Callable.From(Travel).CallDeferred();
    }

    private void Travel()
    {
        var (from, link) = _pending!.Value;
        _pending = null;
        try
        {
            var target = _atlas.MapOf(link.ToMap);
            if (target.Home)
            {
                ComeHome(from, link);
            }
            else
            {
                GoTo(from, target, link);
            }
        }
        catch
        {
            // 场景树还没动过，人还在原来那张图上：把关上的输入还回去，人接着走，报错照样抛出去。
            from.Router!.Gate.Reopen(GateHolder);
            throw;
        }
    }

    /// <summary>换到一张城区图上：先载入、核过它，再摘下原来那一张（基地留着、城区释放），挂上这一张。</summary>
    private void GoTo(MapExits from, MapDefinition target, MapExitLink link)
    {
        var tree = from.GetTree();
        var leaving = from.Owner;
        if (leaving.GetParent() != tree.Root)
        {
            throw new InvalidOperationException(
                $"图「{from.Map.Id}」的场景根（{leaving.Name}）不在场景树最上面那一层 —— 换图摘下的是那一整张图，它要直接挂在根上");
        }

        var arriving = Instantiate(target);
        var exits = arriving.GetChildren().OfType<MapExits>().Single();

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
            throw new InvalidOperationException($"图「{from.Map.Id}」那一组出口（{from.Name}）既不是基地的，也不是现在挂着的那张城区图的");
        }

        arriving.TreeExiting += OnAwayLeaving;
        exits.Pushed += OnPushed;
        tree.Root.AddChild(arriving);
        tree.CurrentScene = arriving;
        _away = arriving;
        _awayExits = exits;
        exits.Arrive(link.ToExit);
    }

    /// <summary>回到基地：拿走现在这张城区图，把基地挂回原处，人站到基地那条出口的到达点上。</summary>
    private void ComeHome(MapExits from, MapExitLink link)
    {
        var home = _home ?? throw new InvalidOperationException(
            $"图「{from.Map.Id}」的出口通向基地，可基地没摘下来 —— 只有城区那几张图的出口通向基地");

        var tree = from.GetTree();
        Release(_away!, _awayExits!);
        tree.Root.AddChild(home);
        tree.CurrentScene = home;
        _home = null;
        _away = null;
        _awayExits = null;
        _homeExits.Arrive(link.ToExit);
        _homeExits.Router!.Gate.Reopen(GateHolder);
        GD.Print("[城区] 回到基地，地、背包、日期与没存档的改动都是走之前那样");
    }

    /// <summary>照出口表里写的场景载入一张城区图、造出来，核过它那一组出口。载入不了或对不上就抛，场景树一点不动。</summary>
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

    /// <summary>拿走一张城区图：先解掉接在它上面的两处，再摘下、释放。</summary>
    private void Release(Node away, MapExits awayExits)
    {
        awayExits.Pushed -= OnPushed;
        away.TreeExiting -= OnAwayLeaving;
        away.GetParent().RemoveChild(away);
        away.QueueFree();
    }

    /// <summary>人在城里时那张城区图离开了场景树（关掉游戏就是这样）：基地回不去了，释放它（连同本节点），不然它一直留在内存里。</summary>
    private void OnAwayLeaving()
    {
        var home = _home;
        _home = null;
        _away = null;
        _awayExits = null;
        home?.Free();
    }
}
