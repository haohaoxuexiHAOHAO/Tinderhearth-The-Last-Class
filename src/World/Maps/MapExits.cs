using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>一张能走动的图上的那一组出口：每帧问人在哪条出口跟前、朝不朝外推，推够了就报；走近时在出口旁写出那边是哪。</summary>
/// <remarks>
/// 它是哪张图，照它所在的那个场景文件在出口表里找（<see cref="MapAtlas"/>）。下面每一条出口的名字要与表里那张图的出口一一对上，
/// 对不上的与各条出口没接好的几格一次全报（<see cref="Problems"/>）。要推多久从配置读（<see cref="MapConfig"/>），判在规则层的
/// <see cref="ExitPush"/>。
///
/// 换图本身不在这里，在基地里的 <see cref="MapTravel"/>：离开基地时基地整张摘下留着，换图那一方只能跟着基地活。
/// 单独跑一张城区图时没有它，推够了只打一行日志。出口旁那几行字挂在本场景界面根的世界空间那一层上，随本场景一起释放。
/// </remarks>
public partial class MapExits : Node2D
{
    /// <summary>在这张图上走的那个人。站进出口跟前、朝外推的就是他，换到这张图时也是他站到到达点上。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面：朝哪推读它的移动方向。它那道闸关着时移动方向是零，推不够。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>本场景的界面根。出口旁那几行字挂在它世界空间那一层上。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：出口旁那几行字要像素字体，从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>朝一条出口推够了：哪一组出口报的、那条出口通向哪。一回只报一次。</summary>
    public event Action<MapExits, MapExitLink>? Pushed;

    private sealed record Watched(MapExit Exit, MapExitLink Link, ExitPush Push, string TargetName)
    {
        public ExitLabel? Label { get; set; }
    }

    private readonly List<Watched> _exits = [];
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private UIRoot _ui = null!;
    private string _mapName = "";

    /// <summary>这是出口表里的哪一张图。核过之后才有。</summary>
    public MapDefinition Map { get; private set; } = null!;

    public override void _Ready()
    {
        // 先停掉每帧回调，全部核过、几行字也挂上了再开，理由同 BaseWalker。
        SetPhysicsProcess(false);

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

        // 像素主题没有一处替整个场景装，这里不装的话，出口旁的字退回引擎默认字体，而那不报错。
        PixelTheme.Install(UIArtGuard.Require(Art, $"{nameof(MapExits)}（节点 {Name}）"), out _);

        var hold = MapConfig.Load(catalog).ExitHoldSeconds;
        TextCatalog text = ContentBootstrap.LoadText(catalog);
        _mapName = text[map.NameKey];
        foreach (var exit in GetChildren().OfType<MapExit>())
        {
            var link = map.ExitOf(exit.Name)!;
            _exits.Add(new Watched(exit, link, new ExitPush(hold), text[atlas.MapOf(link.ToMap).NameKey]));
        }

        // 界面根在它自己的 _Ready 里才建层，谁先就绪看场景树，所以等这一帧所有节点都就绪了再挂字。
        Callable.From(PlaceLabels).CallDeferred();
    }

    /// <summary>
    /// 这一组出口哪里不对，一行一处；全对是空的。不在场景树上也核得了：换图那一方挂上一张图之前先核它，核不过人就留在原地。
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
            problems.Add($"{nameof(UI)} 没接上 —— 要本场景的界面根（挂了 {nameof(UIRoot)} 的节点），出口旁的字挂在它上面");
        }

        if (Art is null)
        {
            problems.Add($"{nameof(Art)} 没接上 —— 把代码仓 assets/self-drawn/ui/ui_art.tres 拖进那一格，出口旁的字从它装像素字体");
        }

        foreach (var child in GetChildren().Where(c => c is not MapExit))
        {
            problems.Add($"「{child.Name}」不是出口 —— 这一组下面只放挂了 {nameof(MapExit)} 的节点，别的东西摆到场景里别处去");
        }

        var exits = GetChildren().OfType<MapExit>().ToList();
        if (map is not null)
        {
            problems.AddRange(MapSceneCheck.Problems(map, exits.Select(e => e.Name.ToString())));
        }

        foreach (var exit in exits)
        {
            problems.AddRange(exit.Problems(Player));
        }

        return problems;
    }

    /// <summary>人从这条出口走进这张图：站到它的到达点上、脸朝图里，几条出口推着的时长都从零算。要在本节点就绪之后调。</summary>
    public void Arrive(string exitId)
    {
        var arrived = _exits.FirstOrDefault(w => w.Exit.Name == exitId)
            ?? throw new InvalidOperationException($"图「{Map.Id}」上没有出口「{exitId}」，人站不到它的到达点上");

        _player.PlaceAt(arrived.Exit.ArrivalPoint, arrived.Exit.InwardFacing);
        foreach (var watched in _exits)
        {
            watched.Push.Reset();
            if (watched.Label is { } label)
            {
                label.Visible = false;
            }
        }

        GD.Print("[城区] 到了「", _mapName, "」，从出口 ", exitId, " 进来");
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 move = _router.MoveDirection();
        foreach (var watched in _exits)
        {
            watched.Label!.Visible = watched.Exit.IsNear(_player);
            var pushing = watched.Exit.Direction.IsPushedBy(move.X, move.Y);
            if (watched.Push.Tick(watched.Exit.IsInReach(_player), pushing, delta))
            {
                Report(watched);
                return;     // 一帧只报一条：两条出口挨着时，先换走的那一下说了算
            }
        }
    }

    /// <summary>每条出口旁挂一行字，写那边是哪，起先藏着；挂完才开始每帧问。</summary>
    private void PlaceLabels()
    {
        var layer = _ui.LayerOf(UILayer.WorldSpace);
        foreach (var watched in _exits)
        {
            var label = new ExitLabel(watched.TargetName)
            {
                Visible = false,
                // 字落在整像素上：出口那个节点摆在半个像素上时，字不发虚。
                Position = watched.Exit.GlobalPosition.Round(),
            };
            layer.AddChild(label);
            watched.Label = label;
        }

        SetPhysicsProcess(true);
    }

    private void Report(Watched watched)
    {
        GD.Print("[城区] 在「", _mapName, "」朝出口 ", watched.Exit.Name, " 推够了，那边是「", watched.TargetName, "」");
        if (Pushed is null)
        {
            GD.Print("[城区] 这张图是单独跑的，后面没有基地，换不了图 —— 从基地走过来才换得过去");
            return;
        }

        Pushed.Invoke(this, watched.Link);
    }
}
