using System.Diagnostics;
using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Base;
using Tinderhearth.World.Combat;

namespace Tinderhearth.World.Maps;

/// <summary>换图：在一张图上朝一条出口推够了、或用了一扇门，就换到出口表里写的那张图、站到那个口子的到达点上；从酒馆出征也经它走。摆在基地里。</summary>
/// <remarks>
/// 离开基地时把基地那一整棵树从场景树上摘下来、不释放，回来再挂回去，与讨伐同一个做法（<see cref="BattleTrip"/>），
/// 所以地、背包、日期与没存档的改动都还在。城区与房子里面那几张图上没有要留的东西，进去时照出口表里写的场景载入，离开时释放。
/// 换图那一方因此只能摆在基地里：它跟着基地一起离开场景树，别的几张图报上来的照样交到它这里。
///
/// 先载入、核过那张图再动场景树：载入不了或对不上时人还在原来那张图上，报错说清缺什么。出口当场换，摘与挂推迟到这一帧末尾，
/// 理由同 <see cref="BattleTrip"/>；门先盖上原来那张图的遮罩、盖满了再换，换过去之后那张图的遮罩揭开，不暂停世界。
/// 从报上来到揭开，两张图的输入都关着，同一帧里睡觉、讨伐或再用一次门都开始不了。人在城里时关掉游戏，基地不在树上，
/// 引擎不会替它收拾，那时由本节点释放它。
///
/// 出征（<see cref="Depart"/>）：准备页上点了出发，先载入、核过这一条的战斗区域，核过了那一条才离开委托板；然后拿走那张图、
/// 挂上出发的加载页，停够了挂上那一块区域，带去的人站好就开打。收场那一刻那一块调回这里结算这一趟（<see cref="ExpeditionSettlement"/>），
/// 拿账去弹结算那一屏；那一屏一关，拿走区域、挂上回家的加载页，停够了把基地挂回去，人站到回家点上。
/// 基地整趟都摘下放着，加载页与战斗区域上没有要留的东西，拿走就释放。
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

    /// <summary>出征的加载页：下面摆了一个 <see cref="LoadingScreen"/> 的那个场景，接的是 <c>scenes/loading/loading.tscn</c>。出发、回家各造一张。</summary>
    [Export]
    public PackedScene? Loading { get; set; }

    /// <summary>基地里的回家点：一个 Marker2D，摆在出征回来站的那一处的脚底。</summary>
    [Export]
    public Marker2D? HomePoint { get; set; }

    /// <summary>出征回来站到回家点上时脸朝哪。没选当场报错。</summary>
    [Export]
    public CardinalDirection HomeFacing { get; set; }

    private MapExits _homeExits = null!;
    private BaseField _field = null!;
    private MapAtlas _atlas = null!;
    private BattleAreas _areas = null!;
    private CommissionContent _commissions = null!;
    private CombatContent _combat = null!;
    private IReadOnlyDictionary<string, CharacterDefinition> _characters = null!;
    private IReadOnlyList<CharacterDefinition> _students = null!;
    private EnergyConfig _energy = null!;
    private LootConfig _loot = null!;

    // 这一趟交给战斗区域的那一份背包：结算时从它读每个人拿到了什么。下一趟出发时换掉。
    private BattleLoot? _tripLoot;
    private PackedScene _loading = null!;
    private Marker2D _homePoint = null!;
    private bool _ready;

    // 人不在基地时：摘下来放着的基地、现在挂着的那张图与它那一组出口。人在基地里时三个都是 null。
    // 出征途中挂着的是加载页或战斗区域，它们没有出口，那一组是 null。
    private Node? _home;
    private Node? _away;
    private MapExits? _awayExits;

    /// <summary>报上来了、还没换过去的那一趟：从哪一组报的、去哪、已经造好核过的那张图（回基地时为 null）。</summary>
    private sealed record Trip(MapExits From, MapRoute Route, MapDefinition Target, Node? Arriving);

    private Trip? _trip;

    /// <summary>出征的那一趟：手上那一趟、哪一块区域、造好核过的那一块（拿走之后为 null）。不在出征时整个是 null。</summary>
    private sealed class Outing(Expedition expedition, string areaId, BattleStage stage)
    {
        public Expedition Expedition { get; } = expedition;

        public string AreaId { get; } = areaId;

        public BattleStage? Stage { get; set; } = stage;
    }

    private Outing? _outing;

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

        _loading = Loading ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(Loading)} 没接上 —— 要出征的加载页，把代码仓 scenes/loading/loading.tscn 拖进那一格");

        _homePoint = HomePoint ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(HomePoint)} 没接上 —— 要基地里的回家点（一个 Marker2D），出征回来站在它上面");
        if (_homePoint.Owner != Owner)
        {
            throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）接的回家点（{_homePoint.Name}）不在它所在的这个场景里 —— 回家点摆在基地里");
        }

        if (!Enum.IsDefined(HomeFacing) || HomeFacing == CardinalDirection.NotSet)
        {
            throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(HomeFacing)} 还没选 —— 选出征回来站到回家点上时脸朝哪一向");
        }

        var catalog = ContentBootstrap.BuildCatalog();
        _atlas = MapAtlas.Load(catalog);
        _commissions = CommissionContent.Load(catalog);
        _areas = BattleAreas.Load(catalog, _commissions);
        _combat = CombatContent.Load(catalog);
        _characters = _combat.Characters;

        // 名册里的学生：没出战的那几个照这一趟补经验。名册还没进世界状态，读开局那一份（启动时核过每一个都在册）。
        _students = [.. RosterConfig.Load(catalog).StartingStudentIds.Select(id => _characters[id])];
        _energy = EnergyConfig.Load(catalog);
        _loot = LootConfig.Load(catalog);
        _ready = true;
        _homeExits.Passed += OnPassed;
        _field.RegisterTravel(this);

        // 那一组出口在它自己的 _Ready 里才认出自己是哪张图，谁先就绪看场景树，所以等这一帧所有节点都就绪了再核。
        Callable.From(RequireHome).CallDeferred();
    }

    // 头一回进树早于 _Ready，那时还没核过，交给 _Ready 接；基地摘下再挂回时 _Ready 不再跑，在这里接回来。
    public override void _EnterTree()
    {
        if (_ready)
        {
            _homeExits.Passed += OnPassed;
            _field.RegisterTravel(this);
        }
    }

    public override void _ExitTree()
    {
        if (_ready)
        {
            _homeExits.Passed -= OnPassed;
            _field.UnregisterTravel(this);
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

    /// <summary>
    /// 准备页上点了出发：先载入、核过这一条的战斗区域，核过了那一条才离开委托板、记下今天出过征（<see cref="ExpeditionPrep.Depart"/>），
    /// 交回这一趟。关上这张图的输入，拿走它、挂上出发的加载页推迟到这一帧末尾。
    /// 核不过、出不了发就抛：人还在这张图上，板上那一条一点不动。
    /// </summary>
    /// <param name="from">点出发的那张图那一组出口：人现在在的那张图。</param>
    /// <param name="prep">点了出发的那一页准备页。</param>
    public Expedition Depart(MapExits from, ExpeditionPrep prep)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(prep);
        if (_trip is not null || _outing is not null)
        {
            throw new InvalidOperationException("正在换图或已经出征了，这一下不出发");
        }

        if (from != _awayExits)
        {
            throw new InvalidOperationException($"图「{from.Map.Id}」不是现在挂着的那张图，从它出不了征");
        }

        var area = _areas.AreaOf(prep.Template.BattleAreaId);
        List<string> party = [.. prep.Party.Select(m => m.Id)];
        var gate = from.Router!.Gate;
        var closed = false;
        BattleStage? stage = null;
        Node? page = null;
        try
        {
            // 先同步载入：载入用了多久打出来，那一块大到看得出卡顿时再换成后台载入。
            var clock = Stopwatch.StartNew();
            stage = BuildArea(area, prep.Template.MaxParty, party);
            clock.Stop();
            var world = _field.World?.State ?? throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）接的那片地（{_field.Name}）还没有世界状态，出不了征");

            // 包裹那一页上的格子画物品图标，用的是基地那片地上配的那一份，战斗区域不另配。
            var icons = _field.GoodsSource?.Icons ?? throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）接的那片地（{_field.Name}）还没备好物品图标，出不了征");
            GD.Print("[出征] 载入战斗区域「", area.Id, "」（", area.Scene, "）用了 ", clock.ElapsedMilliseconds, " 毫秒，核过了");

            var (loading, screen) = BuildLoading(LoadingDestination.Depart);
            page = loading;
            gate.Close(GateHolder);
            closed = true;
            var expedition = prep.Depart();

            // 从这里起世界已经动了（那一条离开了委托板），下面几步都不会抛。
            stage.Party = expedition.Party;
            stage.BasicAttacks = expedition.BasicAttacks;
            stage.Sightings = world.Sightings;
            stage.Growth = world.Growth;
            // 讨伐里开宝箱照的宝箱定义：对着世界里那一份物品读，启动时那一次也读过、核过。
            _tripLoot = BattleLoot.For(world, _loot, ChestDefinition.LoadAll(ContentBootstrap.BuildCatalog(), world.Bag.Items));
            stage.Loot = _tripLoot;
            stage.ItemIcons = icons;
            stage.Settle = SettleTrip;
            stage.TraitId = expedition.Commission.TraitId;
            stage.CommissionId = expedition.Commission.TemplateId;
            _outing = new Outing(expedition, area.Id, stage);
            screen.Elapsed += OnDepartWaited;
            Callable.From(() => ShowDepartLoading(loading)).CallDeferred();
            return expedition;
        }
        catch
        {
            // 场景树还没动过，人还在这张图上：造好的那几样释放掉、关上的输入还回去，报错照样抛出去。
            if (closed)
            {
                gate.Reopen(GateHolder);
            }

            stage?.Free();
            page?.Free();
            throw;
        }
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
        exits.Travel = this;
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

    /// <summary>拿走点了出发的那张图，挂上出发的加载页。</summary>
    private void ShowDepartLoading(Node page)
    {
        // 推迟的这一下之前关掉了游戏：那一趟已经由 OnAwayLeaving 收拾掉了。
        if (_outing is not { } outing || _away is null)
        {
            return;
        }

        var tree = _away.GetTree();
        Release(_away, _awayExits);
        Attach(tree, page);
        GD.Print("[出征] 过加载页去战斗区域「", outing.AreaId, "」");
    }

    /// <summary>出发的加载页停够了：推迟到这一帧末尾换上那一块战斗区域。</summary>
    private void OnDepartWaited() => Callable.From(EnterArea).CallDeferred();

    /// <summary>拿走出发的加载页，挂上那一块战斗区域：带去的人在它就绪时站上我方那几格，一挂上就开打。</summary>
    private void EnterArea()
    {
        if (_outing is not { Stage: { } stage } outing || _away is null)
        {
            return;
        }

        var tree = _away.GetTree();
        Release(_away, null);
        stage.Finished += OnBattleFinished;
        Attach(tree, stage);
        GD.Print("[出征] 进了战斗区域「", outing.AreaId, "」，带 ", string.Join("、", outing.Expedition.Party));
    }

    /// <summary>
    /// 那一场收场那一刻（战斗区域调它，结算那一屏弹出来之前）：结算手上那一趟，交回这一趟的账给那一屏读。账不留在这里。
    /// </summary>
    private ExpeditionLedger SettleTrip(BattleOutcome outcome, IReadOnlyList<Kill> kills)
    {
        var world = _field.World?.State ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）接的那片地（{_field.Name}）还没有世界状态，这一趟结算不了");
        var gains = _tripLoot?.Gains ?? throw new InvalidOperationException(
            $"{nameof(MapTravel)}（节点 {Name}）这一趟没有交给战斗区域的背包，结算不了拿到了什么");
        var ledger = ExpeditionSettlement.Settle(world, outcome, kills, _commissions, _combat, _students, _energy, gains);
        GD.Print("[出征] 拿到的：", string.Join("；", ledger.Loot.Select(l =>
            $"{l.CharacterId} {string.Join("、", l.Gained.Select(s => $"{s.Item.Id}×{s.Count}"))}"
                + (l.Delivered.Count > 0 ? $"，交到货物箱 {string.Join("、", l.Delivered.Select(s => $"{s.Item.Id}×{s.Count}"))}" : ""))));
        static string Gained(GainedExperience g) =>
            $"{g.CharacterId} +{g.Points}" + (g.LeveledUp ? $"（{g.LevelBefore} → {g.LevelAfter} 级）" : $"（{g.LevelAfter} 级）");
        GD.Print("[出征] 结算：", ledger.Outcome, "，用掉 ", ledger.Hours, " 小时、", ledger.BackAt, " 回来；",
                 string.Join("、", ledger.Energy.Select(e => $"{e.CharacterId} 扣 {e.Points} 点精力")), "；冒险评级 ",
                 ledger.RatingBefore.Points, " → ", ledger.RatingAfter.Points, " 点（", ledger.RatingAfter.RankIn(_commissions.Config).Id,
                 " 档）；押金 ", ledger.DepositCopper, " 铜币", ledger.DepositRefunded ? "退回" : "不退", "，报酬 ", ledger.RewardCopper,
                 " 铜币，钱包现在 ", world.Wallet.Copper, " 铜币");
        GD.Print("[出征] 经验：打死 ", kills.Count, " 个；去了的 ", string.Join("、", ledger.Experience.Select(Gained)),
                 ledger.HomeExperience.Count == 0 ? "" : "；没出战的 " + string.Join("、", ledger.HomeExperience.Select(Gained)));
        return ledger;
    }

    /// <summary>那一场结束了（结算那一屏关了）：推迟到这一帧末尾换上回家的加载页，理由同 <see cref="BattleTrip"/>。</summary>
    private void OnBattleFinished(BattleOutcome outcome) => Callable.From(() => LeaveArea(outcome)).CallDeferred();

    /// <summary>拿走战斗区域，挂上回家的加载页。</summary>
    private void LeaveArea(BattleOutcome outcome)
    {
        if (_outing is not { Stage: { } stage } outing)
        {
            return;
        }

        var (page, screen) = BuildLoading(LoadingDestination.Home);
        screen.Elapsed += OnHomeWaited;
        var tree = stage.GetTree();
        stage.Finished -= OnBattleFinished;
        Release(stage, null);
        outing.Stage = null;
        Attach(tree, page);
        GD.Print("[出征] 这一趟打完了（", outcome, "），过加载页回家");
    }

    /// <summary>回家的加载页停够了：推迟到这一帧末尾把基地挂回去。</summary>
    private void OnHomeWaited() => Callable.From(ArriveHome).CallDeferred();

    /// <summary>拿走回家的加载页，把基地挂回原处，人站到回家点上；走出基地时关上的输入还回去。</summary>
    private void ArriveHome()
    {
        if (_outing is null || _away is null || _home is not { } home)
        {
            return;
        }

        var tree = _away.GetTree();
        Release(_away, null);
        tree.Root.AddChild(home);
        tree.CurrentScene = home;
        _home = null;
        _away = null;
        _outing = null;
        _homeExits.ArriveAt(_homePoint.GlobalPosition, HomeFacing, "回家点");
        var gate = _homeExits.Router!.Gate;
        if (gate.Holders.Contains(GateHolder))
        {
            gate.Reopen(GateHolder);
        }

        GD.Print("[出征] 回到基地，地、背包、日期与没存档的改动都是出发前那样");
    }

    /// <summary>主角的角色定义：城区里抬头显示的精力读的是他的（<see cref="MapExits"/>）。</summary>
    internal CharacterDefinition Protagonist =>
        _characters.TryGetValue(CharacterDefinition.ProtagonistId, out var protagonist)
            ? protagonist
            : throw new InvalidOperationException($"讨伐那一份内容里没有主角「{CharacterDefinition.ProtagonistId}」");

    /// <summary>精力那一份配置：城区里抬头显示的精力照它算。</summary>
    internal EnergyConfig Energy => _energy;

    /// <summary>右上角那一块季节格每一季画什么：基地那片地启动时核过的那一份（<see cref="BaseField.SeasonPictures"/>）。</summary>
    internal IReadOnlyDictionary<Season, ItemPicture> SeasonPictures => _field.SeasonPictures;

    /// <summary>
    /// 人在城区或房子里面到点强制结束：那张图上关上输入，主角头顶冒一个气泡说这一句；说完盖上那张图的遮罩，回到基地站在回家点上，
    /// 由那片地照强制结束推进一天、揭开基地的遮罩、弹摘要（<see cref="BaseField.ForcedEndArrivedHome"/>）。
    /// </summary>
    /// <remarks>正在换图或出征时不会走到这里：那几段里那张图的输入关着，它的时钟不走。真走到了就打一行、不动。</remarks>
    /// <param name="away">报到点的那张图的那一组出口：现在挂着的那一张。</param>
    /// <param name="line">主角自语的那一句。</param>
    internal void ForcedEndFrom(MapExits away, string line)
    {
        if (!ReferenceEquals(away, _awayExits) || _trip is not null || _outing is not null)
        {
            GD.PrintErr("[时钟] 图「", away.Map.Id, "」报到点，可它不是现在挂着的那一张，或者正在换图、出征：这一下不算");
            return;
        }

        away.Router!.Gate.Close(GateHolder);
        var art = UIArtGuard.Require(away.Art, $"{nameof(MapExits)}（节点 {away.Name}）");
        var box = art.WorldBubble ?? throw new InvalidOperationException("素材资源里少了 world/bubble —— 应当已在核素材资源时报过");
        var tail = art.WorldBubbleTail ?? throw new InvalidOperationException("素材资源里少了 world/bubble_tail —— 应当已在核素材资源时报过");
        var player = away.Player!;
        var bubble = new SpeechBubble(box, tail, player, player.HeadOffsetY, line, WorldUILayout.BubbleSeconds, () => CoverAndGoHome(away));
        away.UI!.LayerOf(UILayer.WorldSpace).AddChild(bubble);
    }

    /// <summary>那一句说完了：盖上那张图的遮罩，盖满了推迟到这一帧末尾回基地。</summary>
    private void CoverAndGoHome(MapExits away)
    {
        var curtain = away.Curtain ?? throw new InvalidOperationException(
            $"图「{away.Map.Id}」那一组出口（{away.Name}）没接遮罩 —— 到点回基地要先盖上它，载入时就该核出来");
        curtain.PlayFadeOut(() => Callable.From(() => ArriveHomeForcedEnd(away)).CallDeferred());
    }

    /// <summary>拿走那张图、把基地挂回原处，人站到回家点上；那片地接着推进一天，再还回走出基地时关上的输入。</summary>
    private void ArriveHomeForcedEnd(MapExits away)
    {
        if (!ReferenceEquals(away, _awayExits))
        {
            return;
        }

        ComeHome(away);
        _homeExits.ArriveAt(_homePoint.GlobalPosition, HomeFacing, "回家点");

        // 先让那片地关上睡下那一道闸、推进一天，再还回走出基地时关上的那一道：两道交接之间输入一刻都不开。
        _field.ForcedEndArrivedHome();
        var gate = _homeExits.Router!.Gate;
        if (gate.Holders.Contains(GateHolder))
        {
            gate.Reopen(GateHolder);
        }
    }

    /// <summary>主角站到回家点上，脸朝回家时那一向：人在基地里到点强制结束、整屏盖住的那一刻，由那片地调（<see cref="BaseField"/>）。</summary>
    /// <remarks>到点之后醒在床前，与出征回来站在同一处；回家点要摆在床前，摆在哪是场景的事。</remarks>
    internal void StandAtHomePoint() => _homeExits.ArriveAt(_homePoint.GlobalPosition, HomeFacing, "回家点");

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

    /// <summary>照战斗区域那张表载入一块区域、造出来，核过它装不装得下这一趟。载入不了或装不下就抛，场景树一点不动。</summary>
    private static BattleStage BuildArea(BattleAreaDefinition area, int maxParty, IReadOnlyList<string> party)
    {
        var scene = GD.Load<PackedScene>(area.Scene) ?? throw new InvalidOperationException(
            $"战斗区域「{area.Id}」的场景 {area.Scene} 载入不了 —— 内容目录 {BattleAreaDefinition.ContentDirectory}/ 里写的这个场景不在工程里");

        var node = scene.Instantiate();
        if (node is not BattleStage stage)
        {
            node.Free();
            throw new InvalidOperationException(
                $"战斗区域「{area.Id}」（{area.Scene}）的根节点没挂 {nameof(BattleStage)} —— 战斗区域照讨伐那一套打，根节点挂它");
        }

        var problems = stage.AreaProblems(maxParty, party);
        if (problems.Count > 0)
        {
            stage.Free();
            throw new InvalidOperationException(
                $"战斗区域「{area.Id}」（{area.Scene}）有 {problems.Count} 处不对，出不了发，人还在原来那张图上：\n  "
                    + string.Join("\n  ", problems));
        }

        return stage;
    }

    /// <summary>造一张加载页、告诉它往哪去。场景里要正好摆一个 <see cref="LoadingScreen"/>。</summary>
    private (Node Page, LoadingScreen Screen) BuildLoading(LoadingDestination destination)
    {
        var page = _loading.Instantiate();
        List<LoadingScreen> screens =
            [.. new[] { page }.Concat(page.FindChildren("*", "", recursive: true, owned: true)).OfType<LoadingScreen>()];
        if (screens.Count != 1)
        {
            page.Free();
            throw new InvalidOperationException(
                $"{nameof(MapTravel)}（节点 {Name}）的 {nameof(Loading)}（{_loading.ResourcePath}）里要正好摆一个 {nameof(LoadingScreen)}，"
                    + $"现在有 {screens.Count} 个");
        }

        screens[0].Destination = destination;
        return (page, screens[0]);
    }

    /// <summary>挂上出征途中的一个场景（加载页或战斗区域）。它不经换图离开场景树（关掉游戏）时，由 <see cref="OnAwayLeaving"/> 收拾。</summary>
    private void Attach(SceneTree tree, Node scene)
    {
        scene.TreeExiting += OnAwayLeaving;
        tree.Root.AddChild(scene);
        tree.CurrentScene = scene;
        _away = scene;
        _awayExits = null;
    }

    /// <summary>拿走一张图或出征途中的一个场景：先解掉接在它上面的，再摘下、释放。</summary>
    private void Release(Node away, MapExits? awayExits)
    {
        if (awayExits is not null)
        {
            awayExits.Passed -= OnPassed;
        }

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

    /// <summary>出征那一趟作废：造好、还没挂上去的那一块战斗区域释放掉。</summary>
    private void DropOuting()
    {
        if (_outing?.Stage is { } stage && IsInstanceValid(stage) && !stage.IsInsideTree())
        {
            stage.Free();
        }

        _outing = null;
    }

    /// <summary>
    /// 人不在基地时现在挂着的那个场景离开了场景树（关掉游戏就是这样）：基地回不去了，释放它（连同本节点），不然它一直留在内存里。
    /// 出征途中还没挂上去的那一块战斗区域一并释放。
    /// </summary>
    private void OnAwayLeaving()
    {
        var home = _home;
        DropTrip();
        DropOuting();
        _home = null;
        _away = null;
        _awayExits = null;
        home?.Free();
    }
}
