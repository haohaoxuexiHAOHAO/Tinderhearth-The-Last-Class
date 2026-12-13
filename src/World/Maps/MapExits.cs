using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;

namespace Tinderhearth.World.Maps;

/// <summary>
/// 一张能走动的图上的那一组出口与门：朝出口推够了、用了一扇门就报；走近出口时在旁边写「前往」那边。
/// 门那边是哪写在门的按键提示里（<see cref="MapInteraction"/>），门旁不另写。两处写哪一句照 <see cref="PassageWords"/>。
/// </summary>
/// <remarks>
/// 它是哪张图，照它所在的那个场景文件在出口表里找（<see cref="MapAtlas"/>）。下面每一条出口与每一扇门的名字要与表里那张图一一对上，
/// 对不上的与各条出口、各扇门、各样交互点没接好的几格一次全报（<see cref="Problems"/>）。朝出口推多久从配置读（<see cref="MapConfig"/>），
/// 判在 <see cref="ExitPush"/>。F 不在这里听：门与委托板这类东西由本场景那一个接交互键的节点一起挑
/// （<see cref="MapInteraction"/>），门用了之后做什么从这里取（<see cref="Doors"/>）。
///
/// 换图本身不在这里，在基地里的 <see cref="MapTravel"/>：离开基地时基地整张摘下留着，换图那一方只能跟着基地活，世界状态也由它交过来
/// （<see cref="World"/>），从这张图出征也交给它（<see cref="Travel"/>）。单独跑一张城区图时没有它，推够了、用了门只打一行日志。
/// 出口旁那几行字挂在本场景界面根的世界空间那一层上，随本场景一起释放。
/// </remarks>
public partial class MapExits : Node2D
{
    /// <summary>在这张图上走的那个人。站进出口跟前、站到门口的就是他，换到这张图时也是他站到到达点上。</summary>
    [Export]
    public BaseWalker? Player { get; set; }

    /// <summary>输入门面：朝哪推问它。它那道闸关着时什么都读不到，推不够。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>本场景的界面根。出口旁那几行字挂在它世界空间那一层上。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>素材资源：出口旁那几行字要像素字体，从这里装（<see cref="PixelTheme"/>）。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>进出门时盖住画面的那一块：本场景界面根下面的遮罩（挂 <see cref="SleepCurtain"/> 的节点）。这一组里有门就必须接上。</summary>
    /// <remarks>
    /// 门换图是先盖上、再换、再揭开；人在城区里到 25:30 也是先盖上再回基地（<see cref="MapTravel.ForcedEndFrom"/>）。
    /// 所以基地以外的图都要接；基地那一组只有出口，换图不过遮罩，可以不接。
    /// </remarks>
    [Export]
    public SleepCurtain? Curtain { get; set; }

    /// <summary>即时提示那一行：本场景界面根下面挂 <see cref="InstantNoticeView"/> 的节点。基地以外的图要接，22:00 与 25:00 那两句写在它上面。</summary>
    /// <remarks>基地那一组不接：基地里那两句由那片地写在它自己那一行上（<see cref="BaseField"/>）。</remarks>
    [Export]
    public InstantNoticeView? Notice { get; set; }

    /// <summary>精力条怎么动：讨伐那一屏用的那一份，把代码仓 <c>assets/self-drawn/ui/gauge_motion.tres</c> 拖进这一格。基地以外的图要接。</summary>
    /// <remarks>城区里抬头显示那支精力管的气泡照它浮；基地那一组不接，基地的抬头显示归那片地。</remarks>
    [Export]
    public GaugeMotion? Motion { get; set; }

    /// <summary>朝一条出口推够了，或用了一扇门：哪一组报的、要去哪。一回只报一次。</summary>
    public event Action<MapExits, MapRoute>? Passed;

    /// <summary>人从基地带过来的那一份世界：委托板上那几条、现在几点、冒险评级都在里面。单独跑这张图时是 <c>null</c>。</summary>
    /// <remarks>由换图那一方在挂上这张图之前给（<see cref="MapTravel"/>）；世界的家在基地那片地上，这里只是借过来读。</remarks>
    public CurrentWorld? World { get; internal set; }

    /// <summary>基地里的换图那一方：从这张图出征（委托板上点了出发）要经它走。与 <see cref="World"/> 一起给，单独跑这张图时是 <c>null</c>。</summary>
    public MapTravel? Travel { get; internal set; }

    /// <summary>一条出口、它那边那张图的名字（打日志用），与旁边那一行写的那一句。</summary>
    private sealed record WatchedExit(MapExit Exit, MapExitLink Link, ExitPush Push, string TargetName, string LabelWords)
    {
        public ExitLabel? Label { get; set; }
    }

    /// <summary>一扇门、它那边那张图的名字（打日志用），与按键提示里写的那一句。</summary>
    private sealed record WatchedDoor(MapDoor Door, MapDoorLink Link, string TargetName, string Words);

    /// <summary>一扇门、它的按键提示里写的那一句，与用了它之后做什么。</summary>
    internal sealed record DoorUse(MapDoor Door, string Words, Action Use);

    private readonly List<WatchedExit> _exits = [];
    private readonly List<WatchedDoor> _doors = [];
    private BaseWalker _player = null!;
    private InputRouter _router = null!;
    private UIRoot _ui = null!;
    private string _mapName = "";
    private TextCatalog _text = TextCatalog.Empty;

    // 基地以外的图上才有这几样：日内时钟、即时提示那一行、精力条怎么动、抬头显示那两块（就绪那一帧末尾才挂上去）。
    private readonly DayClock _clock = new();
    private InstantNoticeView? _notice;
    private GaugeMotionSettings? _motion;
    private DayHud? _hud;

    /// <summary>这是出口表里的哪一张图。核过之后才有。</summary>
    public MapDefinition Map { get; private set; } = null!;

    public override void _Ready()
    {
        // 先停掉每帧回调，全部核过、几行字也挂上了再开，理由同 BaseWalker。
        SetPhysicsProcess(false);
        SetProcess(false);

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
        _text = text;
        _mapName = text[map.NameKey];
        if (!map.Home)
        {
            _notice = Notice!;
            _motion = GaugeMotion.Require(Motion, $"{nameof(MapExits)}（节点 {Name}）");
        }
        foreach (var exit in GetChildren().OfType<MapExit>())
        {
            var link = map.ExitOf(exit.Name)!;
            var there = atlas.MapOf(link.ToMap);
            _exits.Add(new WatchedExit(exit, link, new ExitPush(hold), text[there.NameKey], PassageWords.ExitWords(text, there)));
        }

        foreach (var door in GetChildren().OfType<MapDoor>())
        {
            var link = map.DoorOf(door.Name)!;
            var there = atlas.MapOf(link.ToMap);
            _doors.Add(new WatchedDoor(door, link, text[there.NameKey], PassageWords.DoorWords(text, map, there)));
        }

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
        var away = map is { Home: false };
        if (doors.Count > 0 && Curtain is null)
        {
            problems.Add($"{nameof(Curtain)} 没接上 —— 这一组里有门，进出门要先盖上遮罩再换图；拖本场景界面根下面那个遮罩"
                + $"（挂了 {nameof(SleepCurtain)} 的节点）");
        }
        else if (away && Curtain is null)
        {
            problems.Add($"{nameof(Curtain)} 没接上 —— 人在这张图上到 25:30，要先盖上遮罩再回基地；拖本场景界面根下面那个遮罩"
                + $"（挂了 {nameof(SleepCurtain)} 的节点）");
        }

        // 基地那一组不用接这两格：基地里到点那两句与抬头显示归那片地（BaseField）。
        if (away && Notice is null)
        {
            problems.Add($"{nameof(Notice)} 没接上 —— 要本场景界面根下面的即时提示那一行（挂了 {nameof(InstantNoticeView)} 的节点），"
                + "22:00 与 25:00 那两句写在它上面");
        }

        if (away && Motion is null)
        {
            problems.Add($"{nameof(Motion)} 没接上 —— 把代码仓 assets/self-drawn/ui/gauge_motion.tres 拖进那一格，抬头显示那支精力管的气泡照它浮");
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

        // 交互那一半（委托板、床这类东西，那一片地，接交互键的那个节点）也在换图之前一起核，核不过人留在原来那张图上。
        problems.AddRange(MapInteraction.SceneProblems(Owner ?? this, Player, hasDoors: doors.Count > 0));

        return problems;
    }

    /// <summary>这一组里的每一扇门，与用了它之后做什么：报给换图那一方，单独跑这张图时只打一行日志。核过之后才有。</summary>
    /// <remarks>交互键不在这里听，在本场景那一个接交互键的节点（<see cref="MapInteraction"/>），它照这一份挑门、写门的按键提示。</remarks>
    internal IEnumerable<DoorUse> Doors =>
        _doors.Select(w => new DoorUse(
            w.Door, w.Words, () => Report(w.Door.Name, $"用了门 {w.Door.Name}", w.TargetName, w.Link.Route)));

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

    /// <summary>刚站到这张图上：几条出口推着的时长都从零算，出口旁那几行字先藏起来，走近了再写。</summary>
    private void Settle()
    {
        foreach (var watched in _exits)
        {
            watched.Push.Reset();
            if (watched.Label is { } label)
            {
                label.Visible = false;
            }
        }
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
                Report(watched.Exit.Name, $"朝出口 {watched.Exit.Name} 推够了", watched.TargetName, watched.Link.Route);
                return;     // 一帧只报一条：两条出口挨着时，先换走的那一下说了算
            }
        }
    }

    /// <summary>每条出口旁挂一行字，写「前往」那边，起先藏着；挂完才开始每帧问。门旁不挂：门那边是哪写在门的按键提示里。</summary>
    private void PlaceLabels()
    {
        var layer = _ui.LayerOf(UILayer.WorldSpace);
        foreach (var watched in _exits)
        {
            watched.Label = PlaceLabel(layer, watched.Exit, watched.LabelWords);
        }

        SetPhysicsProcess(true);

        // 基地以外的图、从基地走过来的（换图那一方交过世界）：挂上抬头显示，时钟接着走。单独跑这张图时没有世界，两样都没有。
        if (!Map.Home && World is { } world && Travel is { } travel)
        {
            var art = UIArtGuard.Require(Art, $"{nameof(MapExits)}（节点 {Name}）");
            _hud = new DayHud(_ui, art, _motion!, _text, world.State, travel.Protagonist, travel.Energy);
            SetProcess(true);
        }
    }

    /// <summary>
    /// 城区里的日内时钟：每帧把这一帧的现实秒数交给它，22:00 与 25:00 即时提示那一行各说一句，25:30 交给换图那一方回基地收场；
    /// 再照现在那一份世界重写抬头显示（<see cref="DayClock"/>、<see cref="DayHud"/>）。
    /// </summary>
    /// <remarks>
    /// 时刻接着基地那一份往下走：世界是从基地交过来的同一份。开着界面时世界暂停、本节点不跑；过门暗下去那一段与到点自语那一下
    /// 输入那道闸关着，这里不推。出征时这张图已经换走了，讨伐里时钟也就停着。基地里那一份时钟在那片地上（<see cref="BaseField"/>）。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (World is not { } world || Travel is not { } travel)
        {
            return;
        }

        if (_router.Gate.IsOpen)
        {
            foreach (var moment in _clock.Advance(world.State, delta))
            {
                if (moment == DayMoment.ForcedEnd)
                {
                    GD.Print("[时钟] 在「", _mapName, "」到点了，这一天强制结束");
                    travel.ForcedEndFrom(this, DayNotices.ForcedEndLine(_text, Random.Shared.Next(DayNotices.ForcedEndLineKeys.Count)));
                    continue;
                }

                var line = DayNotices.NoticeFor(moment, _text)
                    ?? throw new InvalidOperationException($"作息时刻「{moment}」没有即时提示那一句");
                _notice!.Show(line);
                GD.Print("[时钟] ", line);
            }
        }

        _hud?.Refresh(world.State, travel.Protagonist, travel.Energy);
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
