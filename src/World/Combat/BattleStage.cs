using System.Globalization;
using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>讨伐那一屏：读作者摆的那一间屋与站位，开打，把点击翻成规则层的命令，把规则层算出来的东西一样一样播出来。</summary>
/// <remarks>
/// 一场讨伐打到哪了全在规则层（<see cref="Battle"/>）：谁先谁后、走到哪、打不打得中、谁倒下、分没分出胜负。没人操作的人照
/// <see cref="BattleAi"/> 打完一回合，交回的每一步在这里播。谁由玩家操作看控制器登记表（<see cref="ActorControllerRegistry"/>），
/// 不按「是不是主角」判：开打时照「玩家直接操作主角」登记，接管一名学生时把他换成玩家、下一轮换回来
/// （工作区根 desc/战斗规则.md 的「玩家操作谁」）。
///
/// 一样东西播着的时候不收点击，规则层的局面已经走到前头了，画面要先追上。播完再收拾画面：血条、状态、出手顺序、技能栏与格子上的记号。
///
/// 这一场发生了什么只读规则层记的那一份（<see cref="Battle.Log"/>），不自己比前后的血量去猜。日志也要等画面追上：
/// 本节点记着屏上播到了第几条，每播完一样才往后挪，战斗日志那一页（<see cref="BattleLogDialog"/>）只写挪过的那几条，
/// 于是敌人那一下还没播，日志里不会先写着打了多少。日志那一页在播着的时候也打得开，开着时世界停着，播放跟着停。
///
/// 右键格子上的一个人，弹他的角色信息面板（<see cref="CharacterInfoDialog"/>）。敌人的主动技能要见他放过才写出来：
/// 屏上每播一个敌人放的技能，就记进见过的那一份（<see cref="Sightings"/>），那一份跟着存档走。
///
/// 出征进的战斗区域也挂本节点：那里的场景只摆敌人，带来的人由换图那一方交过来（<see cref="Party"/>），站上我方那几格。
/// 讨伐那一间屋不交，站位全是场景里摆的。出征时打死敌人掉的东西进各人的背包（<see cref="Loot"/>），拿到了什么写在
/// 即时提示那一行上（<see cref="Notice"/>）；放不下的装进包裹，画在敌人倒下那一格（<see cref="ParcelIcon"/>），轮到它的主人时
/// 挨着点一下，打开拿东西那一页（<see cref="CargoBoxPanel"/>），拿一次用掉那一件占回合的事。讨伐那一间屋不掉东西。
///
/// 战斗区域还有入口那一格与要清的目标（<see cref="Battle.HasObjective"/>）：入口一直标在格子上，目标头顶画一面小旗，
/// 左上角写还剩几个；清完了也不结束，主角走回入口按撤离才收场。目标没清完就撤离，先弹一道确认写明会丢什么，
/// 取消了什么都没发生（设计仓 design/界面系统.md 的「弹窗」一节）。打输了先黑一下屏再弹结算那一屏，
/// 撤出关卡不黑屏（工作区根 desc/战斗规则.md 的「委托失败」）；黑多久从配置读（<see cref="MapConfig.DefeatBlackoutSeconds"/>）。
///
/// 胜负一出，讨伐那一间屋弹胜负那个窗；战斗区域先结算这一趟（<see cref="Settle"/>），再弹结算那一屏（<see cref="ExpeditionResultPanel"/>）。
/// 弹出来的那一个一关就是这一场结束了，交给 <see cref="Finished"/>；没人接着处理（直接跑那一间屋）时重开一场。
/// 「关了」看导航栈里它还开着没有，不只接那个按钮：返回键也关得掉它，而那一下由界面根收、不经那个窗（实测）。
///
/// 场景里的节点是灰盒，美术画好之后作者照自己的眼光重搭，节点名照旧；缺了哪一格当场报错，说清缺谁。
/// </remarks>
public sealed partial class BattleStage : Node2D
{
    /// <summary>目标没清完就撤离时那一问是哪一个界面：挂在弹窗那一层，关卡里也开得了。</summary>
    private static readonly UISurface WithdrawSurface = new("battle.withdraw", UILayer.Dialog, SurfaceKind.View);

    /// <summary>留在原地的包裹那一页是哪一个界面：挂在面板那一层，动的是背包，归随身物，关卡里开得了。</summary>
    private static readonly UISurface ParcelSurface = new("battle.parcel", UILayer.Panel, SurfaceKind.Carried);

    private static readonly PictureSet StatusSet = new("状态", "Status Icons", "Status Id", "Icon");
    private static readonly PictureSet HeadSet = new("角色", "Head Icons", "Character Id", "Picture");
    private static readonly PictureSet SkillSet = new("技能", "Skill Icons", "Skill Id", "Icon");
    private static readonly PictureSet UnknownSet = new("图", nameof(UnknownSkillIcon), "", "Icon");
    private static readonly PictureSet TraitSet = new("委托特性", "Trait Icons", "Trait Id", "Icon");
    private static readonly PictureSet ParcelSet = new("图", nameof(ParcelIcon), "", "Picture");

    // 未知那一张在报错里叫什么：它只有一张，不按标识配。
    private const string UnknownEntry = "没见过的技能画的那一张";

    // 包裹那一张在报错里叫什么，理由同上。
    private const string ParcelEntry = "留在原地的包裹画的那一张";

    private static readonly IActorController PlayerControl = new Driver(ActorControllerKind.LocalPlayer);
    private static readonly IActorController AiControl = new Driver(ActorControllerKind.AI);

    private readonly ActorControllerRegistry _controllers = new();
    private readonly Queue<Action<Action>> _plays = new();
    private readonly List<BattleSpot> _spots = [];
    private readonly List<WorldGauges> _bars = [];
    private readonly List<WorldHeadMarks> _marks = [];
    private readonly Dictionary<string, ItemPicture> _statusPictures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemPicture> _headPictures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemPicture> _skillPictures = new(StringComparer.Ordinal);

    private UIRoot _ui = null!;
    private InputRouter _router = null!;
    private BattleHud _hud = null!;
    private BattleOutcomeDialog? _outcome;
    private TileMapLayer _floor = null!;
    private BattleBoard _board = null!;
    private WorldSpaceUI _world = null!;
    private SkillInfoDialog _skillInfo = null!;
    private CharacterInfoDialog _characterInfo = null!;
    private BattleLogDialog _logPage = null!;
    private SkillSightings _sightings = null!;
    private ItemPicture _unknownPicture = null!;

    // 角色信息面板上写的是谁：面板上右键一个技能时，说明框里的数照他的属性算。
    private Combatant? _inspected;
    private StatusLooks _looks = null!;

    // 身边冒的小点跟着走的战斗时钟：只在本节点每帧回调里走，暂停时停，倍速时乘上去。
    private double _lookClock;
    private BattleEffects _effects = null!;
    private TextCatalog _text = TextCatalog.Empty;
    private CombatConfig _config = null!;
    private Battle _battle = null!;
    private MoveReach? _reach;
    private SkillDefinition? _aiming;
    private Combatant? _takenOverByPlayer;
    private GridCell? _hovered;

    // 规则层记的日志里，屏上已经播到了第几条（条数）：日志那一页只写这几条。
    private int _logShown;
    private bool _playing;
    private bool _outcomeShown;
    private bool _subscribed;

    // 战斗区域才有的几样；讨伐那一间屋里都是 null。
    private ConfirmDialog? _withdrawConfirm;
    private ItemPicture? _targetFlag;
    private double _blackoutSeconds;
    private ColorRect? _blackout;
    private double _blackoutLeft;
    private Func<BattleOutcome, IReadOnlyList<Kill>, ExpeditionLedger>? _settle;
    private ExpeditionResultPanel? _result;
    private CommissionContent? _commissions;
    private IReadOnlyDictionary<string, CharacterDefinition>? _characters;
    private InstantNoticeView? _notice;

    // 日志里拿到了什么已经写上即时提示的，到第几条（条数）为止：一次出手里打死好几个，那一批几行只写一回。
    private int _lootNoticedUntil;

    // 留在原地的包裹那一页与现在打开的是哪一个；讨伐那一间屋不掉东西，没有这一页。
    private CargoBoxPanel? _parcelPage;
    private BattleBagPanel? _bagPanel;
    private Parcel? _openParcel;
    private Texture2D? _parcelPicture;

    // 左上角那一块第三格：这一条委托的特性，画它的图标、指着弹「特性：…」，开打时配好；讨伐那一间屋没有委托，是 null。
    private InfoPanelIcon? _traitIcon;
    private string? _goalText;

    // 每个人头顶的血条与蓝条藏着：玩家级偏好那一格，点左下角那个开关就换。
    private bool _barsHidden;

    // 屏上播得多快：玩家级偏好那一格，点左下角的倍速按钮就换。
    private BattleSpeed _speed;

    // 镜头：规则层算往哪挪，这里每一帧抄进那个 Camera2D。
    private BattleCamera _camera = null!;
    private Camera2D _cameraNode = null!;

    // 镜头框过的是哪一回合：轮到下一个人（或同一个人的下一回合）就重新框他。
    private (int Index, int OwnTurns, int Round)? _framedTurn;

    // 这一回合开头镜头挪了没有：电脑控制的人挪到了停一下再动手。
    private bool _cameraMovedForTurn;

    // 正在走的那个人：每一帧重新框他，镜头跟着滑。
    private BattleSpot? _walking;

    // 等镜头滑到了再接着播的那一样。
    private Action? _afterCamera;

    // 生效那一下拉近时镜头中心在哪，整数世界像素；没在拉近是 null，照规则层那一台抄（AdvanceCamera）。
    private Vector2? _closeUp;

    // 收场时弹出来的是哪一个：胜负那个窗或结算那一屏。它关了这一场才结束。
    private UISurface? _shown;

    /// <summary>输入门面。点格子与取消瞄准经它问。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>界面根。出手顺序与技能栏、胜负那个窗都摆在它下面。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>出手顺序与技能栏，摆在界面根下面。</summary>
    [Export]
    public BattleHud? Hud { get; set; }

    /// <summary>胜负一出弹的那个窗，摆在界面根下面。讨伐那一间屋要；战斗区域收场弹的是结算那一屏，不接它。</summary>
    [Export]
    public BattleOutcomeDialog? Outcome { get; set; }

    /// <summary>地面那一层：刷了图块的每一格都是地面。格坐标与世界坐标的换算都照它。</summary>
    [Export]
    public TileMapLayer? Floor { get; set; }

    /// <summary>墙那一层：刷了图块的每一格都是墙。要与地面那一层格子一样大、摆在同一个位置上。</summary>
    [Export]
    public TileMapLayer? Walls { get; set; }

    /// <summary>格子上的记号那一层，要与地面那一层摆在同一个位置上。</summary>
    [Export]
    public BattleBoard? Board { get; set; }

    /// <summary>站位都摆在它下面，一个站位一个 <see cref="BattleSpot"/>；先后就是场景里的先后。</summary>
    [Export]
    public Node2D? Spots { get; set; }

    /// <summary>镜头。开打时对准第一个出手的人，之后跟着轮到的人（<see cref="BattleCamera"/>）；Zoom 填 (1, 1)，掉血的状态生效那一下由代码临时拉近。</summary>
    [Export]
    public Camera2D? Camera { get; set; }

    /// <summary>素材资源。像素主题、血条与格子上的当前操作格从它取，缺了或缺格当场报错并一次列全。</summary>
    /// <remarks>接的是 <c>assets/self-drawn/ui/ui_art.tres</c>，与基地里接的是同一份。</remarks>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>血条回血时追多快。接的是 <c>assets/self-drawn/ui/gauge_motion.tres</c>。</summary>
    [Export]
    public GaugeMotion? Motion { get; set; }

    /// <summary>
    /// 状态的小图标，一个状态一份：技能栏上方那一行画的那几个（<see cref="CombatStatusIds.Pictured"/>，格挡、标记、屏障也在里面，
    /// 不借技能的图标）与左上角那一块画的天气、白天黑夜，每一个都要有（还没画的勾「暂无」）。
    /// </summary>
    [Export]
    public StatusIcon[] StatusIcons { get; set; } = [];

    /// <summary>出手顺序那一队的小头像，一个角色一份；这一间屋里站着的每一个人都要有（还没画的勾「暂无」）。</summary>
    [Export]
    public HeadIcon[] HeadIcons { get; set; } = [];

    /// <summary>技能栏与技能说明框上的图标，一个技能一份；在册的每一个技能都要有（还没画的勾「暂无」）。</summary>
    [Export]
    public SkillIcon[] SkillIcons { get; set; } = [];

    /// <summary>角色信息面板上，敌人还没放过的技能画的那一张。接的是 <c>assets/self-drawn/icons/unknown.tres</c>（还没画的勾「暂无」）。</summary>
    [Export]
    public UnknownIcon? UnknownSkillIcon { get; set; }

    /// <summary>
    /// 左上角那一块第三格画的委托特性，一种特性一份，放在 <c>assets/self-drawn/icons/trait/</c>；委托那一份配置里画的那几种都要有
    /// （<see cref="CommissionTrait.ShownInBattle"/>，还没画的勾「暂无」）。平常不画，不用配；现在一份都不用。
    /// 战斗区域出发那一下就核；讨伐那一间屋没有委托，不用配。
    /// </summary>
    [Export]
    public TraitIcon[] TraitIcons { get; set; } = [];

    /// <summary>
    /// 状态在身上的样子那一套：每种冒粒子的状态一份，回 HP、回 MP 那一阵各一份，与几样共用的。接的是
    /// <c>res://assets/self-drawn/battle_fx/status_looks.tres</c>，两个讨伐场景接同一份。缺了或配得不对开打时一次全报，
    /// 战斗区域在出发那一下就核。站位在编辑器里预览时也读它。
    /// </summary>
    [Export]
    public StatusLooks? Looks { get; set; }

    /// <summary>
    /// 技能特效，一个技能一份，放 <c>assets/self-drawn/battle_fx/</c>：谁放了那个技能，在被放的那个人身上播一遍。没配的技能不播
    /// （<see cref="BattleEffects"/>），开打时核；战斗区域在出发那一下就核。
    /// </summary>
    [Export]
    public SkillEffect[] SkillEffects { get; set; } = [];

    /// <summary>状态特效，一个状态一份，放 <c>assets/self-drawn/battle_fx/</c>：谁身上挂着那个状态，在他身上一直循环播。没配的状态不播。</summary>
    [Export]
    public StatusEffect[] StatusEffects { get; set; } = [];

    /// <summary>战斗区域里我方站哪几格：下面一格一个 Marker2D，摆在那一格的脚底；带去的人照准备页上的先后站上去。讨伐那一间屋不接。</summary>
    [Export]
    public Node2D? AllyCells { get; set; }

    /// <summary>战斗区域的入口那一格：一个 Marker2D，摆在那一格的脚底；主角走回这里撤离。讨伐那一间屋不接。</summary>
    [Export]
    public Marker2D? Entrance { get; set; }

    /// <summary>
    /// 即时提示那一行：本场景界面根下面挂 <see cref="InstantNoticeView"/> 的节点，打死敌人拿到了什么写在它上面。
    /// 战斗区域要接，没接出不了发；讨伐那一间屋不掉东西，不接。
    /// </summary>
    [Export]
    public InstantNoticeView? Notice { get; set; }

    /// <summary>
    /// 留在原地的包裹画成什么：接 <c>assets/self-drawn/icons/parcel.tres</c>，一格那么大，全游戏一张；还没画的勾着暂无。
    /// 战斗区域要接，没接或配得不对出不了发；讨伐那一间屋不掉东西，不接。
    /// </summary>
    [Export]
    public ParcelIcon? ParcelIcon { get; set; }

    /// <summary>出征带来的人，照准备页上的先后，主角在第一个；挂上场景之前由换图那一方给。没给就是讨伐那一间屋，站位全是场景里摆的。</summary>
    /// <remarks>
    /// 给了的话，每个人照自己那一份站位场景（<see cref="BattleAreaCheck.ActorSceneOf"/>）造出来，站上 <see cref="AllyCells"/> 那几格。
    /// </remarks>
    public IReadOnlyList<string>? Party { get; set; }

    /// <summary>出征带来的每个人这一趟带的兵器攻击，按角色标识给技能标识；与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给。</summary>
    /// <remarks>
    /// 站上我方那几格时交给各人的站位（<see cref="BattleSpot.BasicAttackId"/>），开打时就是他的普通攻击。带了人进来却没给它、
    /// 或者缺了谁的，当场报错。
    /// </remarks>
    public IReadOnlyDictionary<string, string>? BasicAttacks { get; set; }

    /// <summary>
    /// 见过哪一种敌人放过哪个技能：世界状态里那一份（<see cref="Rules.Economy.WorldState.Sightings"/>），敌人每放一个就记一对，
    /// 角色信息面板照它写出见过的那几个。出征时与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给。
    /// </summary>
    /// <remarks>讨伐那一间屋不碰存档、不给它：那时用这一场自己的一份，什么都没见过，打完就没了。</remarks>
    public SkillSightings? Sightings { get; set; }

    /// <summary>
    /// 每个人练到了哪：世界状态里那一份（<see cref="Rules.Economy.WorldState.Growth"/>），上场的人照它定几级，打死敌人拿的击杀经验照它算。
    /// 出征时与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给，带了人进来却没给它，当场报错。
    /// </summary>
    /// <remarks>讨伐那一间屋不碰存档、不给它：那时谁都在角色定义上写的那一级。</remarks>
    public PartyGrowth? Growth { get; set; }

    /// <summary>
    /// 打死敌人掉的东西进谁的背包：世界状态里主角与每个学生的背包（<see cref="BattleLoot.For"/>）。出征时与 <see cref="Party"/> 一起
    /// 由换图那一方在挂上场景之前给，带了人进来却没给它，当场报错。
    /// </summary>
    /// <remarks>讨伐那一间屋不碰存档、不给它：那里打死敌人不掉东西。</remarks>
    public BattleLoot? Loot { get; set; }

    /// <summary>
    /// 物品图标：留在原地的包裹那一页上的格子画什么，与基地里那一份同一张表（基地那片地上配的物品图标）。
    /// 出征时与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给，带了人进来却没给它，当场报错。
    /// </summary>
    public ItemIconResolver? ItemIcons { get; set; }

    /// <summary>
    /// 出征时收场那一刻怎么结算这一趟：交收场与这一场里打死的敌人（<see cref="Battle.Kills"/>），交回这一趟的账；
    /// 与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给。
    /// </summary>
    /// <remarks>收场时只调一次，拿交回的账填结算那一屏。带了人进来却没给它，当场报错。</remarks>
    public Func<BattleOutcome, IReadOnlyList<Kill>, ExpeditionLedger>? Settle { get; set; }

    /// <summary>
    /// 这一趟那一条委托的特性（委托那一份配置里的标识）：画的那几种，左上角那一块第三格画它的图标（<see cref="TraitIcons"/>），
    /// 指着弹它的名字；平常不画。与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给。
    /// </summary>
    /// <remarks>
    /// 委托板上写「未知」的那几种，进了战斗区域就揭开（工作区根 desc/战斗规则.md 的「特性与传言」），所以这里写的是真的那一个。
    /// 带了人进来却没给它，当场报错；讨伐那一间屋没有委托，不给。
    /// </remarks>
    public string? TraitId { get; set; }

    /// <summary>
    /// 这一趟那一条委托（委托模板的标识）：右上角那块羊皮纸写它的任务目标。与 <see cref="Party"/> 一起由换图那一方在挂上场景之前给。
    /// </summary>
    /// <remarks>带了人进来却没给它，当场报错；讨伐那一间屋没有委托，不给。</remarks>
    public string? CommissionId { get; set; }

    /// <summary>
    /// 这一场结束了：分出胜负之后弹的那个窗或结算那一屏关上了（按了上面的按钮或返回键）。进出基地那一侧接它；没人接时重开一场。
    /// </summary>
    public event Action<BattleOutcome>? Finished;

    /// <summary>
    /// 这一块战斗区域装不装得下这一趟，一行一处；全对是空的。不在场景树上也核得了：换图那一方挂上之前先核，核不过就不出发。
    /// </summary>
    /// <remarks>判在 <see cref="BattleAreaCheck"/>，这里只把场景里摆的读出来交过去。</remarks>
    /// <param name="maxParty">这一条委托最多带几人：我方的格子要至少这么多。</param>
    /// <param name="party">这一趟带的人，照准备页上的先后。</param>
    public IReadOnlyList<string> AreaProblems(int maxParty, IReadOnlyList<string> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var spotNodes = Spots?.GetChildren().OfType<BattleSpot>().ToList() ?? [];
        List<AreaSpot> spots = [.. spotNodes.Select(s => new AreaSpot(s.Name.ToString(), s.CharacterId, s.Side, s.Target))];
        var heads = HeadIcons.OfType<HeadIcon>().Select(icon => icon.CharacterId).ToHashSet(StringComparer.Ordinal);
        var allyCells = AllyCells?.GetChildren().OfType<Marker2D>().ToList();
        var layout = new BattleAreaLayout(Entrance is not null, allyCells?.Count, spots, heads);
        bool SceneExists(string path) => ResourceLoader.Exists(path);

        // 状态的样子、两组特效与委托特性的图标挂上之后才核的话，出了错那一条委托已经离开委托板，所以也挪到出发这一下。
        var palette = ContentBootstrap.LoadPalette().Entries;
        var combat = CombatContent.Load(ContentBootstrap.BuildCatalog());
        // 即时提示那一行挂上之后才发现没接的话，那一条已经离开委托板，所以也挪到出发这一下。
        string[] noticeProblems = Notice is null
            ? [$"{nameof(Notice)} 没接上 —— 要本场景界面根下面的即时提示那一行（挂了 {nameof(InstantNoticeView)} 的节点），打死敌人拿到了什么写在它上面"]
            : [];
        List<string> problems =
        [
            .. BattleAreaCheck.Problems(layout, maxParty, party, SceneExists),
            .. noticeProblems,
            .. StartingStatusProblems(spotNodes),
            .. LooksProblems(palette),
            .. RecolorTableProblems(palette),
            .. BattleEffects.Problems(SkillEffects, StatusEffects, [.. combat.Skills.Keys]),
            .. TraitIconProblems(CommissionContent.Load(ContentBootstrap.BuildCatalog())),
        ];
        if (problems.Count > 0)
        {
            return problems;
        }

        // 照格子判的那几样，判的是挂上之后那一套（BattleRoom），只是挪到出发这一下：挂上之后才发现的话，那一条已经离开委托板。
        if (Floor?.TileSet is null || Walls is null)
        {
            return [$"地面那一层（{nameof(Floor)}，要带 Tile Set）或墙那一层（{nameof(Walls)}）没接上 —— 照格子判站位与入口要用这两层"];
        }

        // 包裹那一张要与地面的一格一样大，所以等地面那一层接上了才核。
        var parcelProblems = ParcelIconProblems(Floor.TileSet.TileSize);
        if (parcelProblems.Count > 0)
        {
            return parcelProblems;
        }

        var targets = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var id in party.Distinct())
        {
            var actor = GD.Load<PackedScene>(BattleAreaCheck.ActorSceneOf(id)).Instantiate();
            if (actor is BattleSpot spot)
            {
                targets[id] = spot.Target;
            }
            else
            {
                problems.Add($"带去的「{id}」那一份站位场景（{BattleAreaCheck.ActorSceneOf(id)}）的根节点没挂 {nameof(BattleSpot)}");
            }

            actor.Free();
        }

        if (problems.Count > 0)
        {
            return problems;
        }

        var floor = Floor;
        var floorFromRoot = RelativeTransform(floor).AffineInverse();
        GridCell CellAt(Node2D node) =>
            ToCell(floor.LocalToMap((floorFromRoot * RelativeTransform(node).Origin) - new Vector2(0, floor.TileSet.TileSize.Y / 2f)));

        var cells = new BattleAreaCells(
            floor.GetUsedCells().Select(ToCell).ToHashSet(),
            Walls.GetUsedCells().Select(ToCell).ToHashSet(),
            [.. spotNodes.Select(CellAt)],
            Entrance is { } entrance ? CellAt(entrance) : null,
            [.. allyCells!.Select(CellAt)]);
        return BattleAreaCheck.RoomProblems(layout, cells, maxParty, party, SceneExists, id => targets[id], combat.Characters);
    }

    /// <summary>这个节点相对本节点（场景根）的变换。挂上之前引擎算不出全局坐标，所以沿着父节点一层层乘上来。</summary>
    /// <remarks>挂上之后两种算法得同一个格：挂上时本节点就是这一块的根，全局坐标里多出来的那一截两边都乘到。</remarks>
    private Transform2D RelativeTransform(Node2D node)
    {
        var transform = node.Transform;
        for (var parent = node.GetParent(); parent is not null && parent != this; parent = parent.GetParent())
        {
            if (parent is Node2D canvas)
            {
                transform = canvas.Transform * transform;
            }
        }

        return transform;
    }

    public override void _Ready()
    {
        // 先停掉每帧回调与输入，全部核过了再开，理由同 BaseCellCursor：_Ready 抛出之后引擎照旧每帧调它。
        SetProcess(false);
        SetProcessUnhandledInput(false);

        _router = Router ?? throw Missing(nameof(Router), $"输入门面（挂了 {nameof(InputRouter)} 的节点）");
        _ui = UI ?? throw Missing(nameof(UI), $"界面根（挂了 {nameof(UIRoot)} 的节点）");
        _hud = Hud ?? throw Missing(nameof(Hud), $"出手顺序与技能栏（挂了 {nameof(BattleHud)} 的节点）");

        // 出征带了人进来就是战斗区域：收场先结算、弹结算那一屏，用不上胜负那个窗。
        if (Party is not null)
        {
            _settle = Settle ?? throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给收场时怎么结算（{nameof(Settle)}）—— "
                    + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            if (BasicAttacks is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给每个人带的兵器攻击（{nameof(BasicAttacks)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }

            if (TraitId is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给这一条委托的特性（{nameof(TraitId)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }

            // 不给的话上场的人都照角色定义上那一级，打死敌人拿的击杀经验与面板上写的几级都悄悄错了。
            if (Growth is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给每个人练到了哪（{nameof(Growth)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }

            if (CommissionId is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给这一条委托是哪一条（{nameof(CommissionId)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }

            // 不给的话打死敌人什么都不掉，而那不报错。
            if (Loot is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给打死敌人掉的东西进谁的背包（{nameof(Loot)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }

            _notice = Notice ?? throw Missing(nameof(Notice), $"即时提示那一行（挂了 {nameof(InstantNoticeView)} 的节点），打死敌人拿到了什么写在它上面");

            // 不给的话留在原地的包裹那一页画不出格子上的图。
            if (ItemIcons is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）是出征带人进来的，却没给物品图标（{nameof(ItemIcons)}）—— "
                        + $"换图那一方挂上之前要与 {nameof(Party)} 一起给");
            }
        }
        else
        {
            _outcome = Outcome ?? throw Missing(nameof(Outcome), $"胜负那个窗（挂了 {nameof(BattleOutcomeDialog)} 的节点）");
        }

        _floor = Floor ?? throw Missing(nameof(Floor), "地面那一层（一个 TileMapLayer）");
        var walls = Walls ?? throw Missing(nameof(Walls), "墙那一层（一个 TileMapLayer）");
        _board = Board ?? throw Missing(nameof(Board), $"格子上的记号那一层（挂了 {nameof(BattleBoard)} 的节点）");
        var spots = Spots ?? throw Missing(nameof(Spots), $"站位都摆在下面的那个节点（下面一个站位挂一个 {nameof(BattleSpot)}）");
        var camera = Camera ?? throw Missing(nameof(Camera), "镜头（一个 Camera2D）");
        var owner = $"{nameof(BattleStage)}（节点 {Name}）";
        var art = UIArtGuard.Require(Art, owner);
        var motion = GaugeMotion.Require(Motion, owner);
        var palette = ContentBootstrap.LoadPalette().Entries;
        _looks = RequireLooks(owner, palette);

        // 特效与人一起照脚底排前后（BattleSpot.Spawn），站位那一层不开 Y Sort 的话，画在身前还是身后就不作数了，而那不报错。
        if (!spots.YSortEnabled)
        {
            throw new InvalidOperationException(
                $"{owner}的 {nameof(Spots)}（节点 {spots.Name}）没开 Y Sort Enabled —— 人与特效照脚底排前后，在它的检查器里勾上");
        }

        RequireUnderUI((nameof(Hud), _hud));
        if (_outcome is not null)
        {
            RequireUnderUI((nameof(Outcome), _outcome));
        }

        RequireAligned(walls);

        // 包裹只在出征时留下：那时那一张要接上、与地面的一格一样大，还没画就画一个描边的占位框。
        if (Party is not null)
        {
            var tile = _floor.TileSet.TileSize;
            var parcelProblems = ParcelIconProblems(tile);
            if (parcelProblems.Count > 0)
            {
                throw new InvalidOperationException(
                    $"{owner}的包裹那一张配得不对：\n{string.Join("\n", parcelProblems)}");
            }

            var parcelIcon = ParcelIcon!;
            _parcelPicture = parcelIcon.NotDrawnYet ? NotDrawnYetArt.Box(tile) : parcelIcon.Picture!;
            if (parcelIcon.NotDrawnYet)
            {
                GD.Print("[素材] 留在原地的包裹那一张还是「暂无」，画一个描边的占位框");
            }
        }

        var catalog = ContentBootstrap.BuildCatalog();
        _text = ContentBootstrap.LoadText(catalog);
        var content = CombatContent.Load(catalog);
        _config = content.Config;
        _effects = BattleEffects.Require(owner, SkillEffects, StatusEffects, [.. content.Skills.Keys]);

        // 技能、状态的名字与说明框的字也一起核：单独跑这个场景时不经过启动那一次核对。
        var missingText = _text.MissingKeys(
            [
                .. BattleScreenText.TextKeys, .. ExpeditionResultPage.TextKeys, .. content.TextKeys, .. SkillInfoBox.TextKeys,
                .. BattleLogText.TextKeys, .. CharacterInfoBox.TextKeys, .. LootText.TextKeys, .. ParcelPage.TextKeys,
            ]);
        if (missingText.Count > 0)
        {
            GD.PushError($"[战斗] 文本表 {GameLanguage.TextTablePath} 里缺 {missingText.Count} 条，界面上会显成缺文本的占位：{string.Join("、", missingText)}");
        }

        if (Party is { } party)
        {
            PlaceParty(spots, party);
        }
        else if (AllyCells is not null)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）是一块战斗区域：我方由出征带来、站上 {nameof(AllyCells)} 那几格，单独跑这个场景时没人带来 —— "
                    + "从酒馆的委托板接一条出在这里的委托，点出发进来");
        }

        var room = ReadRoom(walls, spots, content);
        IndexPictures(room, content);
        // 寒冷、诅咒、露出破绽换色：每个人的图照对照表各做一份，图上有表里没有的颜色一次全报。
        var recolor = StatusRecolor.Load(catalog, palette);
        List<string> recolorProblems = [.. _spots.SelectMany(spot => spot.UseRecolor(recolor))];
        if (recolorProblems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{owner}的战斗图换色有 {recolorProblems.Count} 处不对：\n{string.Join("\n", recolorProblems)}");
        }

        foreach (var spot in _spots)
        {
            spot.UseLooks(_looks, palette);
        }

        // 出征时上场的人照世界里他练到的那一级，打死敌人掉的进世界里各人的背包；讨伐那一间屋不碰存档，谁都在角色定义上写的那一级，
        // 打死敌人不掉东西。
        _battle = Battle.Start(room, content, Random.Shared.NextDouble, Growth ?? new PartyGrowth(), Loot);
        foreach (var combatant in _battle.Combatants)
        {
            // 开打时照「玩家直接操作主角」登记；之后谁由玩家操作只看登记表。
            _controllers.Assign(KeyOf(combatant), combatant.IsProtagonist ? PlayerControl : AiControl);
        }

        // 像素主题没有一处替整个场景装，这里不装的话，出手顺序、技能栏与那个窗上的字退回引擎默认字体，而那不报错。
        var theme = PixelTheme.Install(art, out _);
        _hud.Theme = theme;
        _outcome?.Theme = theme;

        // 角色信息面板先登记：同一层里后登记的画在上面，面板上右键技能弹的说明框要压在面板上。
        _characterInfo = new CharacterInfoDialog(_ui, art, theme);
        _ui.Register(CharacterInfoDialog.Surface, _characterInfo);
        _skillInfo = new SkillInfoDialog(_ui, art, theme);
        _ui.Register(SkillInfoDialog.Surface, _skillInfo);
        _sightings = Sightings ?? new SkillSightings();
        if (Sightings is null)
        {
            GD.Print("[战斗] 这一场不接存档：见过哪种敌人放过哪个技能，只记在这一场里");
        }
        _logPage = new BattleLogDialog(_ui, art, theme, _text[BattleLogText.TitleKey]);
        _ui.Register(BattleLogDialog.Surface, _logPage);

        if (_settle is not null)
        {
            _commissions = CommissionContent.Load(catalog);
            _characters = content.Characters;
            _result = new ExpeditionResultPanel(art, _text, _ui, theme);
            _ui.Register(ExpeditionResultPanel.Surface, _result);
            _parcelPage = new CargoBoxPanel(art, _text, ParcelPageSource(ContentBootstrap.LoadPalette()), theme);
            _ui.Register(ParcelSurface, _parcelPage);
            _bagPanel = new BattleBagPanel(
                art, _text, BagPageSource(ContentBootstrap.LoadConfig(catalog), ContentBootstrap.LoadPalette()), _ui, theme, _router,
                () => string.Format(CultureInfo.InvariantCulture, _text[BattleScreenText.BagTitleKey], _text[_battle.Current.Character.DisplayNameKey]));
            _ui.Register(BattleBagPanel.Surface, _bagPanel);
            var trait = _commissions.Config.Traits.FirstOrDefault(t => t.Id == TraitId) ?? throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）这一条委托的特性「{TraitId}」不在委托那一份配置里（{CommissionConfig.ContentPath}）");
            var traitProblems = TraitIconProblems(_commissions);
            if (traitProblems.Count > 0)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）的委托特性图标有 {traitProblems.Count} 处配得不对：\n{string.Join("\n", traitProblems)}");
            }

            // 不画的特性（平常）不给那一格：左上角那一块换成第三个空格填上了的那一张，与讨伐那一间屋一样。
            if (trait.ShownInBattle)
            {
                var traitName = _text[trait.NameKey];
                var traitIcon = TraitIcons.First(icon => icon.TraitId == trait.Id);
                _traitIcon = new InfoPanelIcon(
                    traitIcon.NotDrawnYet ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(traitName)) : ItemPicture.Drawn(traitIcon.Icon!),
                    string.Format(CultureInfo.InvariantCulture, _text[BattleScreenText.TraitKey], traitName));
            }
            var template = _commissions.Templates.GetValueOrDefault(CommissionId!) ?? throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）这一条委托「{CommissionId}」不在委托模板里");
            _goalText = _text[template.ObjectiveKey];
        }

        if (_battle.HasObjective)
        {
            _targetFlag = ItemPicture.Drawn(HudPlace.Piece(art.HudObjective, "hud/objective"));
            _blackoutSeconds = MapConfig.Load(catalog).DefeatBlackoutSeconds;
            _withdrawConfirm = new ConfirmDialog(WithdrawSurface, _ui, theme);
            _ui.Register(WithdrawSurface, _withdrawConfirm);
        }

        _world = new WorldSpaceUI(_ui, art, motion) { Name = "WorldSpaceUI" };
        AddChild(_world);
        foreach (var combatant in _battle.Combatants)
        {
            var spot = _spots[combatant.Index];
            spot.GlobalPosition = FeetOf(combatant.Cell);

            // 开打时朝对方那一边；之后横着挪才转身（BattleSpot）。
            spot.Face(BattleFacings.AtStart(
                combatant.Cell.X, [.. _battle.Combatants.Where(c => c.Side != combatant.Side).Select(c => c.Cell.X)]));
            _bars.Add(_world.AttachGauges(spot, HealthOf(combatant), ManaOf(combatant)));
            _marks.Add(_world.AttachHeadMarks(spot));
        }

        _board.Bind(_floor, art, _battle.Entrance, _parcelPicture);
        SetUpCamera(camera, walls);

        _hud.SkillPressed += OnSkillPressed;
        _hud.SkillInfoRequested += OnSkillInfoRequested;
        _hud.LogPressed += OnLogPressed;
        _hud.BagPressed += OnBagPressed;
        _hud.ResetMovePressed += OnResetMovePressed;
        _hud.EndTurnPressed += OnEndTurnPressed;
        _hud.WithdrawPressed += OnWithdrawPressed;
        _hud.BarsToggled += OnBarsToggled;
        _hud.SpeedPressed += OnSpeedPressed;
        _characterInfo.SkillInfoRequested += OnInspectedSkillInfoRequested;

        // 头顶的条藏不藏、几倍速都是玩家级偏好：上一次怎么设的，这一场开打照旧。
        _barsHidden = PreferenceStore.Current.HideOverheadBars;
        ShowBarsToggle();
        _speed = BattleSpeeds.FromFactor(PreferenceStore.Current.BattleSpeed);
        ApplySpeed();
        if (_outcome is not null)
        {
            _outcome.CloseRequested += OnOutcomeClosed;
        }

        _subscribed = true;

        GD.Print("[战斗] 开打：", room.Floor.Count, " 格地面、", room.Walls.Count, " 格墙，", _battle.Combatants.Count, " 人上场",
                 _battle.Entrance is { } entrance ? $"，入口在 {entrance}，要清的目标 {_battle.TargetsLeft} 个" : "");

        // 开打那一刻记下的（第一轮开头、轮到的第一个人）大多没有要播的；他开打时挂着掉血的，回合开始那一下照样播。
        // 播完收拾画面（Next 里的 Refresh）。
        EnqueueCatchUp(_battle.Log.Count);
        Play();
        SetProcess(true);
        SetProcessUnhandledInput(true);
    }

    public override void _ExitTree()
    {
        if (_subscribed)
        {
            _hud.SkillPressed -= OnSkillPressed;
            _hud.SkillInfoRequested -= OnSkillInfoRequested;
            _hud.LogPressed -= OnLogPressed;
        _hud.BagPressed -= OnBagPressed;
            _hud.ResetMovePressed -= OnResetMovePressed;
            _hud.EndTurnPressed -= OnEndTurnPressed;
            _hud.WithdrawPressed -= OnWithdrawPressed;
            _hud.BarsToggled -= OnBarsToggled;
            _hud.SpeedPressed -= OnSpeedPressed;
            _characterInfo.SkillInfoRequested -= OnInspectedSkillInfoRequested;
            if (_outcome is not null)
            {
                _outcome.CloseRequested -= OnOutcomeClosed;
            }

            _subscribed = false;
        }
    }

    public override void _Process(double delta)
    {
        // 镜头每一帧都走，播着的时候也走：播的那几样要等它滑到了才接着播。
        AdvanceCamera(delta);

        // 身边冒的小点跟着战斗时钟：本节点跟着世界停，日志那一页开着时它不走；倍速乘上去。
        _lookClock += delta * BattleSpeeds.Factor(_speed);
        foreach (var spot in _spots)
        {
            spot.LookTime = _lookClock;
        }

        // 技能栏每一格左上角的数字键跟着玩家最后用的设备换：用手柄时不写。
        _hud.ShowSlotKeys(InputHints.ShowsSlotKeys(_router.Device));
        if (_playing)
        {
            return;
        }

        if (_battle.Outcome is { } outcome)
        {
            if (!_outcomeShown)
            {
                if (BlackedOutLongEnough(outcome, delta))
                {
                    ShowOutcome(outcome);
                }
            }
            else if (_shown is not { } shown || !_ui.Navigation.IsOpen(shown))
            {
                Finish(outcome);
            }

            return;
        }

        if (!IsPlayerTurn)
        {
            PlayAiTurn();
            return;
        }

        var hovered = HoveredCell();
        if (hovered != _hovered)
        {
            _hovered = hovered;
            ShowBoard();

            // 范围不只一个人的技能，指着谁决定了头顶写数的是哪几个人，所以换了一格要重写。
            if (_aiming is { Area: not SkillArea.Single })
            {
                ShowAims();
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_playing || _battle.Outcome is not null || !IsPlayerTurn)
        {
            return;
        }

        if (_aiming is not null && _router.IsPressedBy("ui_cancel", @event))
        {
            GetViewport().SetInputAsHandled();
            _aiming = null;
            Refresh();
            return;
        }

        // 数字键跟点技能栏上那一格一样（工作区根 desc/战斗规则.md 的「技能栏与操作」）：进瞄准，再点目标才放出去；
        // 那一格灰着或没有那一格，按了没反应。
        for (var i = 0; i < InputActions.SkillSlots.Count; i++)
        {
            if (_router.IsPressedBy(InputActions.SkillSlots[i], @event))
            {
                GetViewport().SetInputAsHandled();
                if (_hud.CanPressSkill(i))
                {
                    OnSkillPressed(i);
                }

                return;
            }
        }

        // 按住中键拖：挪的是视口里的逻辑像素。拉近只在播的时候，能拖时镜头没拉近，一个逻辑像素就是一个世界像素；
        // 鼠标往右拖，看到的往右边挪过来，镜头往左走。
        if (@event is InputEventMouseMotion motion && _router.IsPressed(InputActions.BattleCameraDrag))
        {
            GetViewport().SetInputAsHandled();
            _camera.DragBy(-motion.Relative.X, -motion.Relative.Y);
            return;
        }

        // 按下中键那一下不挪，拖起来才挪；吃掉它，免得落到别处。
        if (_router.IsPressedBy(InputActions.BattleCameraDrag, @event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_router.IsPressedBy(InputActions.BattleCameraHome, @event))
        {
            GetViewport().SetInputAsHandled();
            _camera.CenterOn(CellRect(_battle.Current.Cell));
            return;
        }

        if (_router.IsPressedBy(InputActions.BattleInspect, @event))
        {
            GetViewport().SetInputAsHandled();
            TryInspect(CellUnderMouse());
            return;
        }

        if (!_router.IsPressedBy(InputActions.BattleSelect, @event))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        var cell = CellUnderMouse();
        if (_aiming is { } skill)
        {
            TryCast(skill, cell);
        }
        else if (!TryTakeOver(cell) && !TryOpenParcel(cell))
        {
            TryMove(cell);
        }
    }

    /// <summary>轮到的那个人由玩家操作：看登记表。</summary>
    private bool IsPlayerTurn => _controllers.Require(KeyOf(_battle.Current)).Kind == ActorControllerKind.LocalPlayer;

    private void TryMove(GridCell cell)
    {
        var walker = _battle.Current;
        if (_battle.MoveTo(cell) is not { } path)
        {
            return;
        }

        // 走完了行动力、这一回合当场结束的，轮到下一个人的那几条记在走路后面。拖开了的镜头这一下放开，跟着他走。
        var logged = _battle.Log.Count;
        _camera.Release();
        Enqueue(done => Walk(walker, path, done));
        EnqueueCatchUp(logged);
        Play();
    }

    /// <summary>点的是一名站着的学生：在烬的回合里就接管他这一轮。点上了学生就算这一下用掉了，接没接管上都不再当成走路。</summary>
    private bool TryTakeOver(GridCell cell)
    {
        if (StudentAt(cell) is not { } student)
        {
            return false;
        }

        if (_battle.TakeOver(student))
        {
            _controllers.Assign(KeyOf(student), PlayerControl);
            _takenOverByPlayer = student;
            Refresh();
        }

        return true;
    }

    /// <summary>这一格上站着的那名学生；没有是 <c>null</c>。</summary>
    private Combatant? StudentAt(GridCell cell) =>
        _battle.Combatants.FirstOrDefault(c => c.Cell == cell && c.Side == CombatSide.Ally && !c.IsProtagonist && !c.IsDown);

    /// <summary>
    /// 点的是轮到的那个人够得着的那一格包裹：是他的、这一回合还没做过占回合的事，就打开留在原地的包裹那一页，看到的是他自己的背包；
    /// 拿不了就屏上一行说为什么。点上了够得着的包裹就算这一下用掉了，不再当成走路；够不着的照旧当成走路（工作区根 desc/战斗规则.md 的「地上不放东西」：挨着点开）。
    /// </summary>
    private bool TryOpenParcel(GridCell cell)
    {
        if (ReachableParcel(cell) is not { } parcel)
        {
            return false;
        }

        if (_battle.RefusalToTake(parcel) is { } refusal)
        {
            var line = ParcelPage.RefusalLine(refusal, parcel, _text);
            _notice!.Show(line);
            GD.Print("[战斗] ", parcel.Cell, " 那个包裹打不开：", line);
            return true;
        }

        _openParcel = parcel;
        _parcelPage!.Refresh();
        _ui.Open(ParcelSurface);
        GD.Print("[战斗] 打开 ", parcel.Cell, " 那个包裹，里面 ", parcel.Stacks.Count, " 堆，看到的是 ", parcel.Owner.Character.Id, " 的背包");
        return true;
    }

    /// <summary>点这一格时说的是哪一个包裹，只算轮到的那个人够得着的：站在那一格上或挨着它。够不着、那一格没有包裹是 <c>null</c>。</summary>
    private Parcel? ReachableParcel(GridCell cell) =>
        _battle.ParcelAt(cell) is { } parcel && GridDistance.Between(_battle.Current.Cell, cell) <= 1 ? parcel : null;

    /// <summary>留在原地的包裹那一页从哪读、拿过去找谁：现在打开的那一个包裹，拿进它主人的背包，拿一下就是规则层那一道命令。</summary>
    private TakePageSource ParcelPageSource(Palette palette) => new(
        _text[ParcelPage.TitleKey],
        _text[ParcelPage.BoxKey],
        () => _openParcel is { } parcel ? ParcelPage.BagLabel(parcel, _text) : "",
        () => _text[ParcelPage.HintKey],
        () => _openParcel?.Stacks ?? [],
        () => BagOf(_openParcel ?? throw new InvalidOperationException("包裹那一页要画背包，却没有打开的包裹")),
        TakeFromOpenParcel,
        Loot!.Items,
        ItemIcons!,
        palette,
        line => _notice!.Show(line),
        () => { });

    /// <summary>
    /// 讨伐里那一页背包从哪读：轮到的那个人的背包，钱是主角的；丢东西、挪格不占回合，开宝箱经规则层那一道命令（<see cref="Battle.OpenChest"/>），
    /// 那一件用掉了「打开」就暗着。
    /// </summary>
    private BagPageSource BagPageSource(GameConfig config, Palette palette) => new(
        () => Loot!.BagOf(_battle.Current.Character.Id) ?? throw new InvalidOperationException(
            $"{_battle.Current} 没有背包：讨伐里那一页背包只在轮到我方的人时打得开"),
        () => Loot!.World!.Wallet.Copper,
        config.BackpackGridBounds,
        ItemIcons!,
        palette,
        line => _notice!.Show(line),
        () => { },
        new BagChests(Loot!.Chests, () => _battle.CanOpenChest, OpenChestFromBag, AnnounceOpened: false));

    /// <summary>点了「背包」：轮到玩家操作的人、没在播、还没分出胜负，就打开他的背包。</summary>
    private void OnBagPressed()
    {
        if (_bagPanel is null || _playing || _battle.Outcome is not null || !IsPlayerTurn)
        {
            return;
        }

        _bagPanel.Refresh();
        _ui.Open(BattleBagPanel.Surface);
        GD.Print("[战斗] 打开 ", _battle.Current.Character.Id, " 的背包");
    }

    /// <summary>在讨伐里那一页背包上点了「打开」：开成了就用掉了那一件，这一帧末尾关上那一页，日志追上，画面照新的局面收拾。</summary>
    private ChestOpenResult OpenChestFromBag(BagPlace place)
    {
        var result = _battle.OpenChest(place);
        if (result.Opened)
        {
            Callable.From(AfterChestOpened).CallDeferred();
        }

        return result;
    }

    /// <summary>开过宝箱之后：关上那一页背包，日志追上，接着播。行动力用光、这一回合结束了的，下一个人的回合照常开始。</summary>
    private void AfterChestOpened()
    {
        _ui.Close(BattleBagPanel.Surface);
        EnqueueCatchUp(_battle.Log.Count);
        Play();
    }

    /// <summary>这个包裹的主人的背包：出征时每个人都有一个，开打时核过。</summary>
    private Bag BagOf(Parcel parcel) => Loot!.BagOf(parcel.Owner.Character.Id) ?? throw new InvalidOperationException(
        $"{parcel.Owner} 有包裹却没有背包：开打时核过我方每个人都有一个");

    /// <summary>
    /// 在包裹那一页上拿一堆：照规则层那一道命令拿（<see cref="Battle.TakeFromParcel"/>）。拿不过去交回屏上那一行，那一页开着、手上照旧拿着；
    /// 拿过去了，一回合只拿得了这一次：这一帧末尾关上那一页，日志追上（屏上那一行写拿了什么），画面照新的局面收拾。
    /// </summary>
    private string? TakeFromOpenParcel(int stack, BagPlace place)
    {
        var parcel = _openParcel ?? throw new InvalidOperationException("包裹那一页上拿了一堆，却没有打开的包裹");
        var moving = parcel.Stacks[stack];
        var bag = BagOf(parcel);
        var result = _battle.TakeFromParcel(parcel, stack, place);
        if (ParcelPage.TakeLine(result, parcel, bag, moving, _text) is { } line)
        {
            return line;
        }

        Callable.From(AfterParcelTake).CallDeferred();
        return null;
    }

    /// <summary>拿过之后：关上那一页，日志追上，接着播。拿完行动力用光、这一回合结束了的，下一个人的回合照常开始。</summary>
    private void AfterParcelTake()
    {
        _ui.Close(ParcelSurface);
        _openParcel = null;
        EnqueueCatchUp(_battle.Log.Count);
        Play();
    }

    private void TryCast(SkillDefinition skill, GridCell cell)
    {
        var target = _battle.Combatants.FirstOrDefault(c => c.Cell == cell && c.OccupiesCell);
        if (target is null || _battle.RefusalFor(skill, target) is not null)
        {
            return;
        }

        var actor = _battle.Current;
        var use = _battle.UseSkill(skill, target);
        var logged = _battle.Log.Count;
        _aiming = null;
        _world.ClearAims();
        _camera.Release();
        Enqueue(done => FrameThen(CastFocus(actor, target, use), () => PlayCast(actor, skill, target, use, done)));
        EnqueueCatchUp(logged);
        Play();
    }

    private void OnSkillPressed(int index)
    {
        if (_playing || _battle.Outcome is not null || !IsPlayerTurn || index < 0 || index >= _battle.Current.Skills.Count)
        {
            return;
        }

        // 再点一次瞄着的那个照旧瞄着：取消瞄准只有返回那一个键（工作区根 desc/按键操作.md 的「讨伐时」）。
        _aiming = _battle.Current.Skills[index];
        Refresh();
    }

    /// <summary>
    /// 右键了技能栏上第几个技能：弹它的说明框，数照轮到的那个人此刻的属性算。只写技能自己的事，放不放得了看技能栏那一格。
    /// 瞄着的技能照旧瞄着。
    /// </summary>
    /// <remarks>
    /// 播放中不弹：那时技能栏还是播放前那一份，轮到的人可能已经换了，第几个对不上。收了场也不弹，那时弹的是收场那一屏。
    /// </remarks>
    private void OnSkillInfoRequested(int index)
    {
        if (_playing || _battle.Outcome is not null || index < 0 || index >= _battle.Current.Skills.Count)
        {
            return;
        }

        var user = _battle.Current;
        var skill = user.Skills[index];
        _skillInfo.Open(SkillInfoBox.For(skill, user.Attributes, _config, _text), _skillPictures[skill.Id]);
    }

    /// <summary>
    /// 右键了一格：站着人（倒下的我方也算）就弹他的角色信息面板。自己人的技能全写，敌人的只写见过他放的（<see cref="CharacterInfoBox"/>）。
    /// 瞄着的技能照旧瞄着。
    /// </summary>
    /// <remarks>只在轮到玩家操作、不在播放时收得到（<see cref="_UnhandledInput"/>）：播着的时候局面已经走到前头，面板上的数会先说出来。</remarks>
    private void TryInspect(GridCell cell)
    {
        if (_battle.Combatants.FirstOrDefault(c => c.Cell == cell && c.OccupiesCell) is not { } who)
        {
            return;
        }

        _inspected = who;
        var info = CharacterInfoBox.For(who, _config, _text, _sightings);
        _characterInfo.Open(
            info,
            _headPictures[who.Character.Id],
            [.. info.Skills.Select(s => s.SkillId is { } id ? _skillPictures[id] : _unknownPicture)]);
    }

    /// <summary>角色信息面板上右键了一个认得的技能：弹它的说明框，叠在面板上面，数照那个人此刻的属性算。</summary>
    private void OnInspectedSkillInfoRequested(string skillId)
    {
        if (_inspected is not { } who || who.Skills.FirstOrDefault(s => s.Id == skillId) is not { } skill)
        {
            return;
        }

        _skillInfo.Open(SkillInfoBox.For(skill, who.Attributes, _config, _text), _skillPictures[skill.Id]);
    }

    /// <summary>点了日志：写屏上已经播到的那几条。播着的时候也打得开，开着时世界停着，播放跟着停；收了场不开，那时弹的是收场那一屏。</summary>
    private void OnLogPressed()
    {
        if (_outcomeShown)
        {
            return;
        }

        _logPage.Open(BattleLogText.Lines(_battle.Log.Take(_logShown), _text));
    }

    /// <summary>
    /// 点了左下角那个开关：每个人头顶的血条与蓝条一起藏起或显示，记进玩家级偏好，下一场、下一次进游戏照旧。播着的时候也点得了。
    /// </summary>
    /// <remarks>
    /// 只换条显不显示，不重画别的：敌人出手播着时重画一遍，条会提前落到这一下打完的长度。显示回来照屏上那个人在不在：
    /// 倒下了、离了场的那几个，条照旧不画。
    /// </remarks>
    private void OnBarsToggled(bool hidden)
    {
        _barsHidden = hidden;
        PreferenceStore.Update(PreferenceStore.Current with { HideOverheadBars = hidden });
        ShowBarsToggle();
        for (var i = 0; i < _bars.Count; i++)
        {
            _bars[i].Visible = !hidden && _spots[i].Visible;
        }
    }

    /// <summary>左下角那个开关换成现在这样：藏着是按下去那一张，指着弹的那一句写点了会怎样。</summary>
    private void ShowBarsToggle() =>
        _hud.ShowBarsToggle(_barsHidden, _text[_barsHidden ? BattleScreenText.ShowBarsKey : BattleScreenText.HideBarsKey]);

    /// <summary>
    /// 点了倍速按钮：换下一档，记进玩家级偏好，下一场、下一次进游戏照旧。播着的时候也点得了，正在播的那一下当场跟着快慢。
    /// </summary>
    private void OnSpeedPressed()
    {
        _speed = BattleSpeeds.Next(_speed);
        PreferenceStore.Update(PreferenceStore.Current with { BattleSpeed = BattleSpeeds.Factor(_speed) });
        ApplySpeed();
    }

    /// <summary>
    /// 照现在这一档：每个人跳着走、冲一下与闪白，新冒的伤害数字都按倍数快；倍速按钮换成这一档的图，指着弹的那一句写现在几倍、点了换成几倍。
    /// 两回合之间那一停、几下之间那一隔与镜头在用到时照 <see cref="_speed"/> 算。
    /// </summary>
    private void ApplySpeed()
    {
        foreach (var spot in _spots)
        {
            spot.PlaybackSpeed = _speed;
        }

        _world.PlaybackSpeed = _speed;
        _hud.ShowSpeed(_speed, string.Format(
            CultureInfo.InvariantCulture, _text[BattleScreenText.SpeedHintKey],
            _text[BattleSpeeds.NameKeyOf(_speed)], _text[BattleSpeeds.NameKeyOf(BattleSpeeds.Next(_speed))]));
    }

    private void OnEndTurnPressed()
    {
        if (_playing || _battle.Outcome is not null || !IsPlayerTurn)
        {
            return;
        }

        _aiming = null;
        _battle.EndTurn();

        // 到期的状态、下一轮开头、下一个人的自然恢复当场就是屏上这样；中毒与下一个人回合开始那几下掉血排成生效那一下播，
        // 播完收拾画面。
        EnqueueCatchUp(_battle.Log.Count);
        Play();
    }

    /// <summary>
    /// 点了移动重置：退回这一回合开始那一格，当场放过去、不跳着走回去。正瞄着的技能照旧瞄着，打得着谁照新的那一格重算。
    /// 按钮灰着时点不到，这里照样再判一次，理由同点技能。
    /// </summary>
    private void OnResetMovePressed()
    {
        if (_playing || !IsPlayerTurn || _battle.ResetMove() is not { } cell)
        {
            return;
        }

        _spots[_battle.Current.Index].PlaceAt(FeetOf(cell));
        Refresh();
    }

    /// <summary>点了撤离：目标没清完先问一句，清完了直接撤。按钮灰着时点不到，这里照样再判一次，理由同点技能。</summary>
    private void OnWithdrawPressed()
    {
        if (_playing || !IsPlayerTurn || _battle.RefusalToWithdraw() is not null)
        {
            return;
        }

        _aiming = null;
        if (_battle.TargetsLeft > 0)
        {
            // 那一问开着时世界停着，局面不会变；取消了什么都没发生，这一回合那一件也还在。
            _withdrawConfirm!.Ask(
                _text[BattleScreenText.WithdrawConfirmKey], _text[BattleScreenText.WithdrawYesKey], _text[BattleScreenText.WithdrawNoKey],
                Withdraw);
            Refresh();
            return;
        }

        Withdraw();
    }

    /// <summary>撤离：全队一起出去，这一场就此收场，下一帧弹收场那个窗。</summary>
    private void Withdraw()
    {
        var left = _battle.TargetsLeft;
        if (_battle.Withdraw() is { } refusal)
        {
            // 点的那一下判过撤得了，那一问开着时世界停着，走到这里就是哪里漏了一种情形。
            throw new InvalidOperationException($"撤离被拒（{refusal}），可点撤离那一下判的是撤得了");
        }

        GD.Print("[战斗] 主角在入口撤离，要清的目标还剩 ", left, " 个");
        Refresh();
    }

    /// <summary>
    /// 没人操作的那个人打一回合：规则层一下算完，这里照它交回的每一步播，每播完一步日志才写到那一步，播完停一下才轮到下一个。
    /// 他结束回合时记下的那几条（到期的状态、下一个人的自然恢复）停完了才算播到；放完一下就用完了这一回合的，
    /// 那几条记在那一步里（<see cref="AiStep.Logged"/>），跟着那一下播完就算播到，仍在下一个人出手之前。
    /// </summary>
    private void PlayAiTurn()
    {
        // 轮到他时镜头已经开始往他那里滑（Refresh 里框的）：滑到了，挪过的话再停一下，他才动手。
        var settle = _cameraMovedForTurn;
        Enqueue(done => AfterCamera(settle ? () => Pause(BattleFeel.CameraSettleSeconds, done) : done));
        foreach (var step in BattleAi.PlayTurn(_battle))
        {
            switch (step)
            {
                case AiWalk walk:
                    Enqueue(done => Walk(walk.Actor, walk.Path, done));
                    break;
                case AiCast cast:
                    Enqueue(done =>
                    {
                        Sight(cast.Actor, cast.Skill);
                        FrameThen(
                            CastFocus(cast.Actor, cast.Target, cast.Use),
                            () => PlayCast(cast.Actor, cast.Skill, cast.Target, cast.Use, done));
                    });
                    break;
                default:
                    throw new InvalidOperationException($"没见过的一步：{step}");
            }

            // 播完这一步，技能栏上方那一行才写到这一步做完还剩几点，理由同日志（AiStep.ActionPointsLeft）。
            // 敌人那一回合那一行藏着，不写。
            if (step.Actor.Side != CombatSide.Enemy)
            {
                var line = ActionPointsLine(step.Actor, step.ActionPointsLeft);
                Enqueue(done =>
                {
                    _hud.ShowActionPoints(line);
                    done();
                });
            }

            EnqueueCatchUp(step.Logged);
        }

        var logged = _battle.Log.Count;
        Enqueue(done => Pause(BattleFeel.TurnPauseSeconds, done));
        EnqueueCatchUp(logged);
        Play();
    }

    /// <summary>跳着走那一段：走着的时候镜头每一帧框他（<see cref="AdvanceCamera"/>），走完才算播完。</summary>
    private void Walk(Combatant walker, IReadOnlyList<GridCell> path, Action done)
    {
        var spot = _spots[walker.Index];
        _walking = spot;
        spot.WalkAlong([.. path.Select(FeetOf)], () =>
        {
            _walking = null;
            done();
        });
    }

    /// <summary>放一下之前，镜头框住放的人与挨打或受益的每一个人；有一头在外面就滑过去，滑到了才冲。</summary>
    private void FrameThen(IReadOnlyList<WorldRect> focus, Action then)
    {
        _camera.Frame(focus);
        AfterCamera(then);
    }

    /// <summary>镜头没在滑就当场接着播；在滑就等它滑到（<see cref="AdvanceCamera"/> 每一帧看一次）。</summary>
    private void AfterCamera(Action then)
    {
        if (_afterCamera is not null)
        {
            throw new InvalidOperationException("已经有一样在等镜头滑到：播放是一样接一样的，同时等两样是哪里排错了");
        }

        if (_camera.IsGliding)
        {
            _afterCamera = then;
            return;
        }

        then();
    }

    /// <summary>停这么久（一倍速时的秒数，按倍速缩短）再接着播。</summary>
    private void Pause(double seconds, Action done) =>
        GetTree().CreateTimer(BattleSpeeds.Scale(_speed, seconds), processAlways: false).Timeout += done;

    /// <summary>放一下要框住的那几格：放的人、点的那个人、挨打的每一个人、受益的那一个。</summary>
    private List<WorldRect> CastFocus(Combatant actor, Combatant target, SkillUse use)
    {
        List<WorldRect> focus = [CellRect(actor.Cell), CellRect(target.Cell), .. use.Strikes.Select(s => CellRect(s.Target.Cell))];
        if (use.Aid is { } aid)
        {
            focus.Add(CellRect(aid.Target.Cell));
        }

        return focus;
    }

    /// <summary>
    /// 播放一次施放：对对面的人放的技能朝点的那个人冲一下，冲到头时被打到的每个人各冒第一下的数；
    /// 打几下的，同一个人头顶后面那几下隔 <see cref="BattleFeel.StrikeGapSeconds"/> 一个接一个冒。每冒一下，命中的闪白，
    /// 血条掉到那一下打完剩的，屏障挡完的那一下屏障的特效收起。冲回来了、最后一下也冒完了才算播完。
    /// 对自己或自己人放的技能不冲：治疗与屏障当场在点的那个人身上冒数、换条、挂上屏障的特效，技能栏上方那一行照轮到的人身上的重画
    /// （设计仓 production/像素绘制原则.md 的「战斗表现」：用在自己身上的不冲）。放技能的人的蓝条等播完收拾画面时跟上。
    /// 这个技能配了特效的，在点的那个人身上播一遍（对对面的人放的，冲到头时播），播完也才算播完。
    /// </summary>
    /// <remarks>
    /// 播完之前不交回去：交回去之后画面照规则层的局面收拾，血条一下跳到最后那个数，还没冒的那几下就对不上了。
    /// </remarks>
    private void PlayCast(Combatant actor, SkillDefinition skill, Combatant target, SkillUse use, Action done)
    {
        var effect = _effects.SkillEffectOf(skill.Id);
        if (target.Side == actor.Side)
        {
            if (use.Aid is { } aid)
            {
                ShowAid(aid);
            }

            ShowStatusLine();
            if (effect is null)
            {
                done();
            }
            else
            {
                _spots[target.Index].PlaySkillEffect(effect, done);
            }

            return;
        }

        // 冲回来与最后一下冒完（配了特效的再加上特效播完），几样都到了才算播完；一下都不打的，冲到头就算冒完了。
        var waiting = effect is null ? 2 : 3;
        void Finished()
        {
            if (--waiting == 0)
            {
                done();
            }
        }

        _spots[actor.Index].Lunge(_spots[target.Index].GlobalPosition, contact: () =>
        {
            if (effect is not null)
            {
                _spots[target.Index].PlaySkillEffect(effect, Finished);
            }

            if (use.Strikes.Count == 0)
            {
                Finished();
                return;
            }

            // 按每个人挨的第几下分成几拨：第一拨冲到头时冒，后面每一拨隔一会儿冒。
            var waves = use.Strikes
                .GroupBy(s => s.Target.Index)
                .SelectMany(each => each.Select((strike, nth) => (Strike: strike, Nth: nth)))
                .GroupBy(s => s.Nth, s => s.Strike)
                .OrderBy(wave => wave.Key)
                .ToList();
            foreach (var wave in waves)
            {
                var strikes = wave.ToList();
                var isLast = wave.Key == waves[^1].Key;
                void Pop()
                {
                    strikes.ForEach(ShowStrike);
                    if (isLast)
                    {
                        Finished();
                    }
                }

                if (wave.Key == 0)
                {
                    Pop();
                }
                else
                {
                    Pause(wave.Key * BattleFeel.StrikeGapSeconds, Pop);
                }
            }
        }, Finished);
    }

    /// <summary>
    /// 屏上开始播一个人放这个技能：是敌人就记下见过这一种人放它（<see cref="SkillSightings"/>），他的角色信息面板从此写出它。
    /// 记在播的这一刻、不在规则层算的那一刻：算完了屏上还没播，玩家还没看见。
    /// </summary>
    private void Sight(Combatant actor, SkillDefinition skill)
    {
        if (actor.Side == CombatSide.Enemy && _sightings.Saw(actor.Character.Id, skill.Id))
        {
            GD.Print("[战斗] 头一回见「", actor.Character.Id, "」放「", skill.Id, "」，角色信息面板上从此写出它");
        }
    }

    /// <summary>
    /// 冒一下：命中的闪白，头顶冒这一下扣掉的 HP，屏障挡下了一截的在上面一行再冒「挡 N」（整下都挡住的只冒它）；
    /// 血条掉到这一下打完剩的。这一下挡完了屏障，屏障的特效当场收；人倒下了身上的状态特效全收。
    /// </summary>
    private void ShowStrike(StrikeOn on)
    {
        var spot = _spots[on.Target.Index];
        if (on.Strike.Hit)
        {
            spot.Flash();
        }

        DamagePopup[] popups =
        [
            .. new[]
            {
                DamagePopup.For(on.Strike, _text[BattleScreenText.MissKey]),
                DamagePopup.ForBlocked(on.Strike, _text[BattleScreenText.BlocksKey]),
            }.OfType<DamagePopup>(),
        ];
        for (var row = 0; row < popups.Length; row++)
        {
            _world.PopDamage(spot, popups[row], row);
        }

        _bars[on.Target.Index].SetHealth(new GaugeLevel(on.HpAfter, on.Target.Panel.HpMax));
        if (on.HpAfter <= 0)
        {
            spot.DropStatusEffects();
        }
        else
        {
            HoldBarrierEffect(spot, on.BarrierAfter > 0);
        }
    }

    /// <summary>屏障的特效播不播：配了才播。播到挡下的那一下、挂上屏障的那一下时照那一刻设，不等收拾画面。</summary>
    private void HoldBarrierEffect(BattleSpot spot, bool held)
    {
        if (_effects.Statuses.TryGetValue(CombatStatusIds.Barrier, out var look))
        {
            spot.HoldStatusEffect(CombatStatusIds.Barrier, look, held);
        }
    }

    /// <summary>
    /// 照规则层此刻的局面摆这个人身上的状态特效与身边冒的小点：挂着哪个、配了特效的就播；配了样子的照挂上的先后轮流冒，
    /// 几层照他身上的；倒下了全收。
    /// </summary>
    private void ShowStatusEffects(Combatant who)
    {
        var spot = _spots[who.Index];
        if (who.IsDown)
        {
            spot.DropStatusEffects();
            return;
        }

        foreach (var (statusId, look) in _effects.Statuses)
        {
            spot.HoldStatusEffect(statusId, look, who.AppliedInOrder.Contains(statusId));
        }

        spot.HoldLooks(
        [
            .. who.AppliedInOrder
                .Where(id => _looks.Of(id) is not null)
                .Select(id => (id, who.StackOf(id)?.Layers ?? 1)),
        ]);
    }

    /// <summary>状态的样子那一套哪几处不对，一处一行；没接上是一行。</summary>
    private IReadOnlyList<string> LooksProblems(IReadOnlyDictionary<string, PixelColor> palette) =>
        Looks is { } looks
            ? looks.Problems(palette)
            : [$"{nameof(Looks)} 没接上 —— 接 res://assets/self-drawn/battle_fx/status_looks.tres（状态在身上的样子那一套）"];

    /// <summary>寒冷、诅咒、露出破绽换色那张对照表读不读得出来：读不出来是一行，写着哪几处不对。</summary>
    private static IReadOnlyList<string> RecolorTableProblems(IReadOnlyDictionary<string, PixelColor> palette)
    {
        try
        {
            _ = StatusRecolor.Load(ContentBootstrap.BuildCatalog(), palette);
            return [];
        }
        catch (Exception problem) when (problem is IOException or InvalidDataException)
        {
            return [problem.Message];
        }
    }

    /// <summary>接上状态的样子那一套：哪里不对当场抛，一次列全。</summary>
    private StatusLooks RequireLooks(string owner, IReadOnlyDictionary<string, PixelColor> palette)
    {
        var problems = LooksProblems(palette);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"{owner}状态的样子有 {problems.Count} 处配得不对：\n{string.Join("\n", problems)}");
        }

        GD.Print("[素材] 状态的样子配了 ", Looks!.Looks.Length, " 种，另有回 HP、回 MP 那一阵");
        return Looks;
    }

    /// <summary>治疗与挂屏障的那一下：回了 HP 冒治疗的数，两根条换成回完的，挂着屏障就播屏障的特效。</summary>
    private void ShowAid(AidOn aid)
    {
        var spot = _spots[aid.Target.Index];
        if (DamagePopup.ForAid(aid) is { } heal)
        {
            _world.PopDamage(spot, heal);
        }

        _bars[aid.Target.Index].Set(
            new GaugeLevel(aid.HpAfter, aid.Target.Panel.HpMax), new GaugeLevel(aid.MpAfter, aid.Target.Panel.MpMax));
        HoldBarrierEffect(spot, aid.Barrier > 0);
    }

    private void Enqueue(Action<Action> play) => _plays.Enqueue(play);

    /// <summary>排在前面那一样播完时，日志接着播到第 <paramref name="logged"/> 条为止（<see cref="PlayLogUntil"/>）。</summary>
    private void EnqueueCatchUp(int logged) => Enqueue(done => PlayLogUntil(logged, done));

    /// <summary>
    /// 屏上追上日志的第 <paramref name="logged"/> 条为止，追完调 <paramref name="done"/>：日志那一页从此写得到这几条。
    /// 每一次自然恢复，那个人头顶冒治疗的数、身上冒一小阵光点（<see cref="BattleSpot.BurstRegen"/>），当场就冒；
    /// 掉血那几种同一个人连着的那几下是同一刻生效的，排成生效那一下（<see cref="PlayTrigger"/>）播完，再往下追。
    /// 拿到了什么、放不下留在原地的是什么，追的头一下就一起写上即时提示那几行，一样一行（<see cref="LootText.NoticesOf"/>）。
    /// </summary>
    /// <remarks>
    /// 自然恢复与回合开始那几下掉血记在轮到他的那一刻，而那一刻排在上一个人那一回合播完之后、他出手之前，
    /// 所以都在他出手之前出来，敌人的回合也一样。拿到了什么记在打死的那一下后面，追它的时候那一下已经播完了。
    /// </remarks>
    private void PlayLogUntil(int logged, Action done)
    {
        if (_lootNoticedUntil < logged)
        {
            var lines = LootText.NoticesOf(_battle.Log.Skip(_lootNoticedUntil).Take(logged - _lootNoticedUntil), _text);
            _lootNoticedUntil = logged;
            if (lines.Count > 0)
            {
                // 一批一起出：一样一行往上摞，新的一批顶掉旧的。挨个出的话后一行顶掉前一行，只看得到最后那一样。
                (_notice ?? throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）这一场拿到了东西，却没有即时提示那一行：拿得到东西的只有出征，出征时它是必接的"))
                    .Show(string.Join('\n', lines));
            }
        }

        for (; _logShown < logged; _logShown++)
        {
            switch (_battle.Log[_logShown])
            {
                case BattleEvent.Regenerated regen:
                    var spot = _spots[regen.Who.Index];
                    if (DamagePopup.ForRegen(regen) is { } heal)
                    {
                        _world.PopDamage(spot, heal);
                    }

                    spot.BurstRegen(regen.Hp > 0, regen.Mp > 0);
                    break;
                case BattleEvent.StatusDrained first:
                    List<BattleEvent.StatusDrained> together = [first];
                    while (_logShown + together.Count < logged
                        && _battle.Log[_logShown + together.Count] is BattleEvent.StatusDrained next && next.Holder == first.Holder)
                    {
                        together.Add(next);
                    }

                    _logShown += together.Count;
                    PlayTrigger(together, () => PlayLogUntil(logged, done));
                    return;
            }
        }

        done();
    }

    /// <summary>
    /// 生效那一下：镜头跟到他身上、拉近（几下里有一下是重的就照重的拉），在他身子正中一张接一张出触发图，每出一张冒那一下的数、
    /// 条往下落；都出完了停一会儿（重的停得久），拉回原来的大小（工作区根 desc/战斗规则.md 的「状态在身上的样子」），
    /// 再停一会儿才接着播：两个人的生效那一下挨着、镜头又不用挪时，不停的话看不出中间拉回过。
    /// </summary>
    /// <remarks>
    /// 不震屏。拉近一步到位，不渐变：渐变的那几帧一个游戏像素占的不是整数个屏幕像素，像素会歪。
    /// 拉近时镜头对准触发图正中，照拉近后看得到的那么大钳进地图（<see cref="BattleCamera.CloseUpCenter"/>），拉回时回到拉近前那一处。
    /// </remarks>
    private void PlayTrigger(IReadOnlyList<BattleEvent.StatusDrained> together, Action done)
    {
        var who = together[0].Holder;
        var heavy = together.Any(d => StatusTrigger.IsHeavy(StatusTrigger.TierOf(Math.Max(1, d.Layers))));
        _camera.CenterOn(CellRect(who.Cell));
        AfterCamera(() =>
        {
            var zoom = StatusTrigger.ZoomFor(StretchScale(), heavy);
            var (x, y) = _camera.CloseUpCenter(TriggerRect(_spots[who.Index]), zoom);
            _closeUp = new Vector2(x, y);
            _cameraNode.Zoom = new Vector2((float)zoom, (float)zoom);
            _cameraNode.GlobalPosition = _closeUp.Value;
            ShowTriggers(together, 0, () => Pause(heavy ? _looks.HeavyHoldSeconds : _looks.LightHoldSeconds, () =>
            {
                _closeUp = null;
                _cameraNode.Zoom = Vector2.One;
                _cameraNode.GlobalPosition = new Vector2(_camera.CenterX, _camera.CenterY);
                Pause(_looks.ReturnHoldSeconds, done);
            }));
        });
    }

    /// <summary>他身上那张触发图占的那一块，世界像素：正中是他身子正中，脚底往上头顶高度的一半，与 <see cref="ShowTriggers"/> 摆的一致。</summary>
    private static WorldRect TriggerRect(BattleSpot spot)
    {
        var feet = spot.GlobalPosition.Round();
        const int half = StatusTrigger.PictureSize / 2;
        return new WorldRect((int)feet.X - half, (int)feet.Y - (spot.HeadHeightWorldPx / 2) - half,
                             StatusTrigger.PictureSize, StatusTrigger.PictureSize);
    }

    /// <summary>出第 <paramref name="index"/> 张触发图：弹出、停住、淡掉，同时冒那一下的数、条往下落；淡完了出下一张，都出完调 <paramref name="done"/>。</summary>
    private void ShowTriggers(IReadOnlyList<BattleEvent.StatusDrained> together, int index, Action done)
    {
        if (index >= together.Count)
        {
            done();
            return;
        }

        var drained = together[index];
        var spot = _spots[drained.Holder.Index];
        ShowDrain(drained);
        var art = _looks.TriggerOf(drained.StatusId)!;

        // 摆在站位那一层里，排前后时算在他脚底往下 1 像素，盖在他身上；图的正中是他身子正中。
        // 名字带第几张：上一张淡完才收、下一张同一帧加进来，重名的话引擎给它起一个认不出的名字。
        var picture = new Sprite2D
        {
            Name = $"{spot.Name}Trigger{index + 1}",
            Texture = art.PictureFor(StatusTrigger.TierOf(Math.Max(1, drained.Layers))),
            Centered = true,
            Position = spot.Position + new Vector2(0, 1),
            Offset = new Vector2(0, -(spot.HeadHeightWorldPx / 2) - 1),
            Modulate = new Color(1, 1, 1, 0),
        };
        spot.GetParent().AddChild(picture);
        var tween = picture.CreateTween();
        tween.TweenProperty(picture, "modulate:a", 1f, BattleSpeeds.Scale(_speed, _looks.TriggerPopSeconds));
        tween.TweenInterval(BattleSpeeds.Scale(_speed, _looks.TriggerShowSeconds));
        tween.TweenProperty(picture, "modulate:a", 0f, BattleSpeeds.Scale(_speed, _looks.TriggerFadeSeconds));
        tween.TweenCallback(Callable.From(() =>
        {
            picture.QueueFree();
            ShowTriggers(together, index + 1, done);
        }));
    }

    /// <summary>平时一个游戏像素在屏幕上占几个像素：窗口照工程那一份逻辑分辨率整数倍拉伸，至少 1。</summary>
    private int StretchScale()
    {
        var window = GetWindow().Size;
        var width = ProjectSettings.GetSetting("display/window/size/viewport_width").AsInt32();
        var height = ProjectSettings.GetSetting("display/window/size/viewport_height").AsInt32();
        return Math.Max(1, Math.Min(window.X / Math.Max(1, width), window.Y / Math.Max(1, height)));
    }

    /// <summary>
    /// 掉血的那一种生效的那一下：头顶冒扣掉的 HP，两根条落到这一下扣完剩的。条照这一条里记的数，不读此刻的局面：
    /// 同一刻扣好几下时，局面已经是最后那个数了。扣倒了身上的状态特效全收。
    /// </summary>
    private void ShowDrain(BattleEvent.StatusDrained drained)
    {
        var who = drained.Holder;
        _world.PopDamage(_spots[who.Index], DamagePopup.ForDrain(drained));
        _bars[who.Index].Set(new GaugeLevel(drained.HpAfter, who.Panel.HpMax), new GaugeLevel(drained.MpAfter, who.Panel.MpMax));
        if (drained.HpAfter == 0)
        {
            _spots[who.Index].DropStatusEffects();
        }
    }

    private void Play()
    {
        if (!_playing)
        {
            Next();
        }
    }

    /// <summary>播下一样；都播完了就收拾画面。</summary>
    private void Next()
    {
        if (_plays.TryDequeue(out var play))
        {
            _playing = true;
            _board.Show(BoardView.Empty);
            play(Next);
            return;
        }

        _playing = false;
        Refresh();
    }

    /// <summary>照规则层此刻的局面收拾画面。</summary>
    private void Refresh()
    {
        SyncTakeOver();
        FrameTurn();
        foreach (var combatant in _battle.Combatants)
        {
            var shown = combatant.OccupiesCell;
            _spots[combatant.Index].Visible = shown;
            _spots[combatant.Index].IsDown = combatant.IsDown;
            _bars[combatant.Index].Visible = shown && !_barsHidden;
            _marks[combatant.Index].Visible = shown;
            _bars[combatant.Index].Set(HealthOf(combatant), ManaOf(combatant));
            _marks[combatant.Index].Set(HeadMarksOf(combatant));
            ShowStatusEffects(combatant);
        }

        var playerTurn = !_playing && _battle.Outcome is null && IsPlayerTurn;
        if (!playerTurn)
        {
            _aiming = null;
        }

        _reach = playerTurn && _aiming is null ? _battle.Reach() : null;
        BattleObjectiveState? objective = _battle.HasObjective
            ? new BattleObjectiveState(
                GoalLine(),
                CanWithdraw: playerTurn && _battle.RefusalToWithdraw() is null,
                _text[BattleScreenText.WithdrawKey])
            : null;

        // 敌人那一回合技能栏连同它上方那一行一起藏起来：画出来就把没见过的技能先告诉了玩家（工作区根 desc/战斗规则.md 的「右键看说明」）。
        var current = _battle.Current;
        IReadOnlyList<SkillButtonState>? skills = current.Side == CombatSide.Enemy
            ? null
            : [.. current.Skills.Select(s => new SkillButtonState(
                _skillPictures[s.Id],
                _text[s.NameKey],
                Enabled: playerTurn && Usable(s),
                Aiming: s == _aiming,
                CooldownLeft: current.CooldownLeft(s)))];
        _hud.Show(
            [.. _battle.ToActThisRound(BattleScreenLayout.TurnOrderCapacity).Select(c => new TurnOrderEntry(
                _headPictures[c.Character.Id], Current: c == _battle.Current, TakenOver: c == _battle.TakenOver))],
            BattleScreenLayout.TurnOrderSlots(_battle.Order.Count),
            skills,
            new BattleButtonsState(
                _text[BattleScreenText.LogKey],
                _text[BattleScreenText.ResetMoveKey],
                CanResetMove: playerTurn && _battle.CanResetMove,
                _text[BattleScreenText.EndTurnKey],
                CanEndTurn: playerTurn,
                BagName: _bagPanel is null ? null : _text[BattleScreenText.BagKey],
                CanOpenBag: playerTurn && _bagPanel is not null),
            objective);
        _hud.ShowInfo(
            new InfoPanelIcon(
                _statusPictures[CombatStatusIds.Clear],
                string.Format(CultureInfo.InvariantCulture, _text[BattleScreenText.WeatherKey], _text[CombatStatusIds.NameKeyOf(CombatStatusIds.Clear)])),
            new InfoPanelIcon(_statusPictures[DayPhaseId], _text[CombatStatusIds.NameKeyOf(DayPhaseId)]),
            _traitIcon,
            string.Format(CultureInfo.InvariantCulture, _text[BattleLogText.RoundKey], _battle.Round));
        ShowStatusLine();

        ShowAims();
        _board.ShowParcels([.. _battle.Parcels.Select(p => p.Cell).Distinct()]);
        ShowBoard();
    }

    /// <summary>
    /// 这一场是白天还是黑夜：出征的白天黑夜（设计仓台账 GP-209）落地之前一直画白天。天气那一格一直画晴，理由同
    /// <see cref="CombatStatusIds.Clear"/>。
    /// </summary>
    private static string DayPhaseId => CombatStatusIds.Daytime;

    /// <summary>
    /// 委托特性的图标那一组哪几处不对，一处一行：委托那一份配置里画在左上角那一块的每一种都要有一份（平常不画，不用配），
    /// 不重，小图标那么大。
    /// </summary>
    private List<string> TraitIconProblems(CommissionContent commissions)
    {
        List<PictureEntry?> traits = [.. TraitIcons.Select(icon => icon?.ToEntry())];
        List<string> ids = [.. commissions.Config.Traits.Select(trait => trait.Id)];
        List<string> shown = [.. commissions.Config.Traits.Where(trait => trait.ShownInBattle).Select(trait => trait.Id)];
        return [.. PictureSetCheck.Problems(TraitSet, traits, ids, shown, new PixelSize(UIMetrics.IconSmall, UIMetrics.IconSmall))];
    }

    /// <summary>右上角任务目标那一句：委托的目标，加上清掉了几个、一共几个要清的目标。</summary>
    private string GoalLine()
    {
        var total = _battle.Combatants.Count(c => c.IsTarget);
        return string.Format(
            CultureInfo.InvariantCulture,
            _text[BattleScreenText.ObjectiveKey],
            _goalText ?? throw new InvalidOperationException("战斗区域里有要清的目标，却没有委托的任务目标：出征带人进来时就该给"),
            total - _battle.TargetsLeft,
            total);
    }

    /// <summary>
    /// 技能栏上方那一行画轮到的那个人的状态，跟技能栏是同一个人；鼠标指着谁都不换。别人身上挂着什么不在这一行
    /// （工作区根 desc/战斗规则.md 的「画面上一直显示的」）。先后与画几个照规则层（<see cref="CombatStatusIds.InDisplayOrder"/>、
    /// <see cref="BattleScreenLayout.StatusLineSplit"/>），挂多了末一格写还有几个。敌人那一回合那一行藏着，不画。
    /// </summary>
    private void ShowStatusLine()
    {
        var who = _battle.Current;
        if (who.Side == CombatSide.Enemy)
        {
            return;
        }

        var statuses = CombatStatusIds.InDisplayOrder(who.AppliedInOrder);
        var (icons, more) = BattleScreenLayout.StatusLineSplit(statuses.Count);
        _hud.ShowStatuses(
            ActionPointsLine(who, _battle.ActionPoints),
            [.. statuses.Take(icons).Select(id => _statusPictures[id])],
            more > 0 ? string.Format(CultureInfo.InvariantCulture, _text[BattleScreenText.StatusMoreKey], more) : null);
    }

    /// <summary>
    /// 技能栏上方那一行最左边那一句：他还剩几点行动力、每回合回满到几点（工作区根 desc/文本展示规则.md 的「讨伐那一屏上的字」）。
    /// </summary>
    private string ActionPointsLine(Combatant who, int left) =>
        string.Format(CultureInfo.InvariantCulture, _text[BattleScreenText.ActionPointsKey], left, who.FullActionPoints);

    /// <summary>
    /// 轮到下一个人了（或同一个人的下一回合）：拖开了的镜头放开，框他；他在中间那一块外面，镜头开始往他那里滑。
    /// 分出胜负之后不再挪。
    /// </summary>
    private void FrameTurn()
    {
        if (_battle.Outcome is not null)
        {
            return;
        }

        var current = _battle.Current;
        var turn = (current.Index, current.OwnTurns, _battle.Round);
        if (_framedTurn == turn)
        {
            return;
        }

        _framedTurn = turn;
        _camera.Release();
        _cameraMovedForTurn = _camera.Frame([CellRect(current.Cell)]);
    }

    /// <summary>上一轮接管的那名学生，这一轮规则层已经不算接管了：登记表里换回 AI。</summary>
    private void SyncTakeOver()
    {
        if (_takenOverByPlayer is { } student && _battle.TakenOver != student)
        {
            _controllers.Assign(KeyOf(student), AiControl);
            _takenOverByPlayer = null;
        }
    }

    /// <summary>
    /// 瞄准时打得着的每一个人头顶写命中几率与不暴击时一下的伤害，打几下的再写下数；范围不只一个人的技能，指着一个打得着的人时
    /// 只写点下去会被打到的那几个。治疗与挂屏障的，给得着的自己人头顶写这一下给多少；别的不打人的技能不写。
    /// 写谁、写什么判在 <see cref="AimText.Lines"/>。
    /// </summary>
    private void ShowAims()
    {
        _world.ClearAims();
        if (_aiming is not { } skill)
        {
            return;
        }

        foreach (var (target, text) in AimText.Lines(_battle, skill, _hovered, _text))
        {
            _world.ShowAim(_spots[target.Index], text, HeadMarksOf(target).Count > 0);
        }
    }

    private void ShowBoard()
    {
        if (_playing || _battle.Outcome is not null || !IsPlayerTurn)
        {
            _board.Show(BoardView.Empty);
            return;
        }

        var current = _battle.Current.Cell;
        if (_aiming is { } skill)
        {
            var targets = _battle.Combatants
                .Where(t => t.OccupiesCell && _battle.RefusalFor(skill, t) is null)
                .Select(t => t.Cell)
                .ToHashSet();
            _board.Show(BoardView.Empty with
            {
                Current = current,
                Targets = targets,
                Hovered = _hovered,
                HoveredUsable = _hovered is { } aimed && targets.Contains(aimed),
            });
            return;
        }

        // 指着够得着的包裹时点下去是打开它、不是走过去，所以不画那条路；拿得了才算点下去有用。站着学生的那一格照旧先算接管。
        var reach = _reach ??= _battle.Reach();
        var parcel = _hovered is { } spot && StudentAt(spot) is null ? ReachableParcel(spot) : null;
        IReadOnlyList<GridCell> path = parcel is null && _hovered is { } cell ? reach.PathTo(cell) ?? [] : [];
        _board.Show(BoardView.Empty with
        {
            Reachable = reach.WithRemaining,
            ReachableIfConverted = reach.OnlyByConverting,
            Path = path,
            Current = current,
            Hovered = _hovered,
            HoveredUsable = parcel is not null
                ? _battle.RefusalToTake(parcel) is null
                : path.Count > 0 || (_hovered is { } pointed && CanTakeOver(pointed)),
        });
    }

    private bool CanTakeOver(GridCell cell) =>
        _battle.Current.IsProtagonist && _battle.TakenOver is null
        && _battle.Combatants.Any(c => c.Cell == cell && c.Side == CombatSide.Ally && !c.IsProtagonist && !c.IsDown);

    /// <summary>
    /// 这个技能这时候点不点得了，判在规则层（<see cref="Battle.RefusalFor(SkillDefinition)"/>）：冷却中、MP 不够、占回合的那一件用掉了，
    /// 那一格都换成不可用那一张。点得了不等于对谁都放得出，打谁还要看距离。
    /// </summary>
    private bool Usable(SkillDefinition skill) => _battle.RefusalFor(skill) is null;

    /// <summary>
    /// 打输了的战斗区域先黑屏：头一回调到时盖上一整屏，盖满配置里那么久才交回 <c>true</c>；别的收场不黑屏，直接是 <c>true</c>。
    /// </summary>
    /// <remarks>
    /// 盖上的那一帧不算它停的，理由同加载页（<see cref="LoadingScreen"/>）：那一帧的时长落在它画出来之前。一下盖上、一下揭开，
    /// 不渐变：渐变出来的颜色不在色板里。盖在遮罩层上，也挡住鼠标，结算那一屏出来之前点不到底下。
    /// </remarks>
    private bool BlackedOutLongEnough(BattleOutcome outcome, double delta)
    {
        if (outcome != BattleOutcome.Defeat || !_battle.HasObjective)
        {
            return true;
        }

        if (_blackout is null)
        {
            _blackout = new ColorRect
            {
                Name = "Blackout",
                Color = PixelTheme.ToColor(HudPalette.Blackout),
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            _ui.LayerOf(UILayer.Curtain).AddChild(_blackout);
            _blackout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _blackoutLeft = _blackoutSeconds;
            GD.Print("[战斗] 打输了，先黑屏 ", _blackoutSeconds, " 秒");
            return false;
        }

        _blackoutLeft -= delta;
        if (_blackoutLeft > 0)
        {
            return false;
        }

        _blackout.QueueFree();
        return true;
    }

    /// <summary>分出胜负：战斗区域先结算这一趟、弹结算那一屏，讨伐那一间屋弹胜负那个窗。</summary>
    /// <remarks>
    /// 结算只调一次：先记下弹的是哪一个、再结算。结算抛出来时那一屏没开，下一帧照「关了」收场回家，不会每一帧再结算一次。
    /// </remarks>
    private void ShowOutcome(BattleOutcome outcome)
    {
        _outcomeShown = true;
        _board.Show(BoardView.Empty);
        GD.Print("[战斗] 分出胜负：", outcome, "，打了 ", _battle.Round, " 轮");
        if (_settle is { } settle)
        {
            _shown = ExpeditionResultPanel.Surface;
            _result!.Fill(settle(outcome, _battle.Kills), _commissions!, _characters!);
            _ui.Open(ExpeditionResultPanel.Surface);
            return;
        }

        var dialog = _outcome!;
        _shown = dialog.Surface;
        dialog.Fill(_text[BattleScreenText.TitleKeyOf(outcome, _battle.HasObjective)], _text[BattleScreenText.FinishKey]);
        _ui.Open(dialog.Surface);
        dialog.OnOpened();
    }

    /// <summary>按了那个窗上的按钮：只关窗。这一场在下一帧看到窗关了才结束，与按返回键关掉同一条路。</summary>
    private void OnOutcomeClosed() => _ui.Close(_outcome!.Surface);

    /// <summary>那个窗关了：这一场结束，只结束一次。</summary>
    private void Finish(BattleOutcome outcome)
    {
        SetProcess(false);
        SetProcessUnhandledInput(false);
        if (Finished is { } finished)
        {
            finished(outcome);
            return;
        }

        GD.Print("[战斗] 这一场结束了，没有人接着处理（直接跑的这一个场景），重开一场");
        GetTree().ReloadCurrentScene();
    }

    /// <summary>
    /// 出征带来的人站上我方那几格：照先后一人一格，排在站位那个节点的最前面，敏捷一样时先动；各带这一趟带的兵器攻击。
    /// </summary>
    /// <remarks>挂上之前换图那一方核过格子够、每个人都有站位场景与小头像（<see cref="AreaProblems"/>）。</remarks>
    private void PlaceParty(Node2D spots, IReadOnlyList<string> party)
    {
        var cells = AllyCells!.GetChildren().OfType<Marker2D>().ToList();
        for (var i = 0; i < party.Count; i++)
        {
            var carried = BasicAttacks!.TryGetValue(party[i], out var id)
                ? id
                : throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）带来的「{party[i]}」没写带哪一个兵器攻击 —— 准备页上点出发时每个人都记了一个");
            var spot = GD.Load<PackedScene>(BattleAreaCheck.ActorSceneOf(party[i])).Instantiate<BattleSpot>();
            spot.Side = CombatSide.Ally;
            spot.BasicAttackId = carried;
            spots.AddChild(spot);
            spots.MoveChild(spot, i);
            spot.GlobalPosition = cells[i].GlobalPosition;
        }
    }

    /// <summary>那一间屋：地面与墙从那两层读，站位从站位那个节点下面读，摆错的地方由 <see cref="BattleRoom"/> 一次全报。</summary>
    private BattleRoom ReadRoom(TileMapLayer walls, Node2D spots, CombatContent content)
    {
        var notSpots = new List<string>();
        foreach (var child in spots.GetChildren())
        {
            if (child is BattleSpot spot)
            {
                _spots.Add(spot);
            }
            else
            {
                notSpots.Add($"{nameof(Spots)} 下面的「{child.Name}」不是站位 —— 站位要挂 {nameof(BattleSpot)}，别的东西摆到场景里别处去");
            }
        }

        notSpots.AddRange(StartingStatusProblems(_spots));
        if (notSpots.Count > 0)
        {
            throw new InvalidOperationException($"{nameof(BattleStage)}（节点 {Name}）的站位摆得不对：\n{string.Join("\n", notSpots)}");
        }

        // 入口那一格与站位一样，照脚底算是哪一格。
        return BattleRoom.Create(
            _floor.GetUsedCells().Select(ToCell),
            walls.GetUsedCells().Select(ToCell),
            _spots.Select(s => new StartingPosition(
                CellOf(s.GlobalPosition),
                s.CharacterId,
                s.Side,
                s.Target,
                s.BasicAttackId,
                StartingStatusCheck.Applications([.. s.StartingStatuses.Select(status => status.ToEntry())]))),
            content.Characters,
            Entrance is { } entrance ? CellOf(entrance.GlobalPosition) : null);
    }

    /// <summary>每个站位配的开打时挂着的状态哪几条填得不对，一次全报（<see cref="StartingStatusCheck"/>）。</summary>
    private static IEnumerable<string> StartingStatusProblems(IEnumerable<BattleSpot> spots) =>
        spots.SelectMany(spot => StartingStatusCheck.Problems(
            spot.Name.ToString(), [.. spot.StartingStatuses.Select(status => status?.ToEntry())]));

    /// <summary>核状态小图标、小头像与技能图标那三组，加上没见过的技能画的那一张，一次全报；再记下每一样画什么。</summary>
    private void IndexPictures(BattleRoom room, CombatContent content)
    {
        var small = new PixelSize(UIMetrics.IconSmall, UIMetrics.IconSmall);

        // 状态图标表要配齐的那几样：技能栏上方那一行画的每一个，加上左上角那一块画的天气与白天黑夜。
        string[] statusPictureIds =
        [
            .. CombatStatusIds.Pictured.Order(StringComparer.Ordinal),
            .. CombatStatusIds.Ambient.Order(StringComparer.Ordinal),
        ];
        List<PictureEntry?> statuses = [.. StatusIcons.Select(icon => icon?.ToEntry())];
        List<PictureEntry?> heads = [.. HeadIcons.Select(icon => icon?.ToEntry())];
        List<PictureEntry?> skills = [.. SkillIcons.Select(icon => icon?.ToEntry())];
        var standing = room.Positions.Select(p => p.CharacterId).Distinct(StringComparer.Ordinal).ToList();
        List<string> knownSkills = [.. content.Skills.Keys];
        List<string> problems =
        [
            .. PictureSetCheck.Problems(StatusSet, statuses, statusPictureIds, statusPictureIds, small),
            .. PictureSetCheck.Problems(HeadSet, heads, [.. content.Characters.Keys], standing, small),
            .. PictureSetCheck.Problems(SkillSet, skills, knownSkills, knownSkills, small),
            .. UnknownSkillIcon is { } unknown
                ? PictureSetCheck.Problems(UnknownSet, [unknown.ToEntry(UnknownEntry)], [UnknownEntry], [UnknownEntry], small)
                : [$"{nameof(UnknownSkillIcon)} 没接上 —— 接 assets/self-drawn/icons/unknown.tres（还没画的勾着暂无）"],
        ];
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）的图有 {problems.Count} 处配得不对：\n{string.Join("\n", problems)}");
        }

        foreach (var icon in StatusIcons)
        {
            _statusPictures[icon.StatusId] = icon.NotDrawnYet
                ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[CombatStatusIds.NameKeyOf(icon.StatusId)]))
                : ItemPicture.Drawn(icon.Icon!);
        }

        foreach (var icon in HeadIcons)
        {
            _headPictures[icon.CharacterId] = icon.NotDrawnYet
                ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[content.Characters[icon.CharacterId].DisplayNameKey]))
                : ItemPicture.Drawn(icon.Picture!);
        }

        foreach (var icon in SkillIcons)
        {
            _skillPictures[icon.SkillId] = icon.NotDrawnYet
                ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[content.Skills[icon.SkillId].NameKey]))
                : ItemPicture.Drawn(icon.Icon!);
        }

        var unknownIcon = UnknownSkillIcon!;
        _unknownPicture = unknownIcon.NotDrawnYet
            ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[CharacterInfoBox.UnknownSkillKey]))
            : ItemPicture.Drawn(unknownIcon.Icon!);
        if (unknownIcon.NotDrawnYet)
        {
            GD.Print("[素材] 没见过的技能画的那一张还是「暂无」，写「", _text[CharacterInfoBox.UnknownSkillKey], "」的第一个字");
        }

        PrintNotDrawnYet("状态小图标", PictureSetCheck.NotDrawnYet(statuses));
        PrintNotDrawnYet("小头像", PictureSetCheck.NotDrawnYet(heads));
        PrintNotDrawnYet("技能图标", PictureSetCheck.NotDrawnYet(skills));
    }

    /// <summary>包裹那一张接没接、配得对不对：要与地面的一格（<paramref name="tile"/>）一样大，还没画的勾暂无。全对是空的。</summary>
    private IReadOnlyList<string> ParcelIconProblems(Vector2I tile) => ParcelIcon is { } icon
        ? PictureSetCheck.Problems(ParcelSet, [icon.ToEntry(ParcelEntry)], [ParcelEntry], [ParcelEntry], new PixelSize(tile.X, tile.Y))
        : [$"{nameof(ParcelIcon)} 没接上 —— 接 assets/self-drawn/icons/parcel.tres（还没画的勾着暂无），留在原地的包裹画它"];

    private static void PrintNotDrawnYet(string what, IReadOnlyList<string> ids)
    {
        if (ids.Count > 0)
        {
            GD.Print("[素材] ", what, "还是「暂无」的 ", ids.Count, " 份：", string.Join("、", ids));
        }
    }

    /// <summary>头顶那一排记号画什么：要清的目标画那面小旗，别人什么都不画。死了的敌人那一排整个藏起来。</summary>
    private IReadOnlyList<ItemPicture> HeadMarksOf(Combatant combatant) =>
        combatant.IsTarget && _targetFlag is { } flag ? [flag] : [];

    /// <summary>头顶那根血条：还剩多少 HP、上限多少。</summary>
    private static GaugeLevel HealthOf(Combatant combatant) => new(combatant.Hp, combatant.Panel.HpMax);

    /// <summary>头顶那根蓝条：还剩多少 MP、上限多少。</summary>
    private static GaugeLevel ManaOf(Combatant combatant) => new(combatant.Mp, combatant.Panel.MpMax);

    /// <summary>那两层与记号那一层要格子一样大、摆在同一个位置上，不然格子对不上，而那不报错。</summary>
    private void RequireAligned(TileMapLayer walls)
    {
        var problems = new List<string>();
        if (_floor.TileSet is null || walls.TileSet is null)
        {
            problems.Add($"{nameof(Floor)} 与 {nameof(Walls)} 都要有 TileSet —— 没有图块表就刷不了格子");
        }
        else if (_floor.TileSet.TileSize != walls.TileSet.TileSize)
        {
            problems.Add($"{nameof(Floor)} 的格子是 {_floor.TileSet.TileSize}，{nameof(Walls)} 的是 {walls.TileSet.TileSize} —— 两层要一样大");
        }

        foreach (var (name, node) in new (string, Node2D)[] { (nameof(Walls), walls), (nameof(Board), _board) })
        {
            if (!node.GlobalTransform.IsEqualApprox(_floor.GlobalTransform))
            {
                problems.Add($"{name}（{node.Name}）与 {nameof(Floor)}（{_floor.Name}）没摆在同一个位置上 —— 格子会错开");
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"{nameof(BattleStage)}（节点 {Name}）的那一间屋摆得不对：\n{string.Join("\n", problems)}");
        }
    }

    private void RequireUnderUI(params (string Export, Node Node)[] nodes)
    {
        foreach (var (export, node) in nodes)
        {
            if (!_ui.IsAncestorOf(node))
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleStage)}（节点 {Name}）的 {export}（{node.Name}）不在界面根（{_ui.Name}）下面 —— "
                        + "把它摆成界面根的子节点，界面根才会把它挪到它那一层");
            }
        }
    }

    /// <summary>
    /// 镜头照那一张图（地面与墙合起来那一块）钳着，开打时对准第一个出手的人；一屏放得下整张图的那个方向一直对着正中。
    /// 平时不缩放，掉血的状态生效那一下临时拉近（<see cref="PlayTrigger"/>）。
    /// </summary>
    /// <remarks>
    /// 位置平滑、拖动边距关掉、锚在正中，理由同 <see cref="GameCamera"/>：镜头怎么滑由规则层算（<see cref="BattleCamera"/>），
    /// 引擎再平滑一遍会把整像素的位置抹成半个像素，拖动边距会让镜头中心不在屏幕正中，算出来的框就对不上。
    /// </remarks>
    private void SetUpCamera(Camera2D camera, TileMapLayer walls)
    {
        if (camera.Zoom != Vector2.One)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleStage)}（节点 {Name}）的镜头（{camera.Name}）Zoom 是 {camera.Zoom} —— 平时不缩放，填 (1, 1)；生效那一下由代码临时拉近");
        }

        camera.PositionSmoothingEnabled = false;
        camera.DragHorizontalEnabled = false;
        camera.DragVerticalEnabled = false;
        camera.AnchorMode = Camera2D.AnchorModeEnum.DragCenter;

        var cells = _floor.GetUsedRect().Merge(walls.GetUsedRect());
        var tile = _floor.TileSet.TileSize;
        var topLeft = _floor.ToGlobal((Vector2)(cells.Position * tile)).Round();
        var world = new WorldRect((int)topLeft.X, (int)topLeft.Y, cells.Size.X * tile.X, cells.Size.Y * tile.Y);
        var (width, height) = ViewportSize();
        _camera = new BattleCamera(world, tile.X, width, height);
        _camera.SnapTo(CellRect(_battle.Current.Cell));
        _cameraNode = camera;
        camera.GlobalPosition = new Vector2(_camera.CenterX, _camera.CenterY);
        camera.MakeCurrent();
    }

    /// <summary>
    /// 镜头走一帧：视口照窗口撑宽了跟着换；有人在走就框他；往要去的那一处滑一帧，抄进那个 Camera2D（生效那一下拉近时抄拉近那一处）；
    /// 滑到了，等着的那一样接着播。
    /// </summary>
    private void AdvanceCamera(double delta)
    {
        var (width, height) = ViewportSize();
        _camera.SetViewport(width, height);
        if (_walking is { } walker)
        {
            _camera.Frame([PersonRect(walker.GlobalPosition)]);
        }

        _camera.Advance(delta, _speed);
        _cameraNode.GlobalPosition = _closeUp ?? new Vector2(_camera.CenterX, _camera.CenterY);
        if (_afterCamera is { } then && !_camera.IsGliding)
        {
            _afterCamera = null;
            then();
        }
    }

    /// <summary>视口多大，逻辑像素：照窗口撑宽，宽不是定值（<see cref="CameraRig.SetLogicalViewport"/>）。往大取整，理由同那里。</summary>
    private (int Width, int Height) ViewportSize()
    {
        var size = GetViewport().GetVisibleRect().Size;
        return (Mathf.CeilToInt(size.X), Mathf.CeilToInt(size.Y));
    }

    /// <summary>那一格占的那一块，世界像素：镜头框人时框的就是他站的那一格。</summary>
    private WorldRect CellRect(GridCell cell) => PersonRect(FeetOf(cell));

    /// <summary>
    /// 脚底在这里的人占的那一格那么大一块，世界像素。走着的人脚底在两格之间，这一块跟着滑。
    /// 他画出来的身子与头顶的条比一格高，由镜头的中间那一块四边让出来的那几格兜着（<see cref="BattleFeel.CameraMarginCells"/>）。
    /// </summary>
    private WorldRect PersonRect(Vector2 feet)
    {
        var tile = _floor.TileSet.TileSize;
        var corner = (feet - new Vector2(tile.X / 2f, tile.Y)).Round();
        return new WorldRect((int)corner.X, (int)corner.Y, tile.X, tile.Y);
    }

    private GridCell? HoveredCell()
    {
        if (GetViewport().GuiGetHoveredControl() is { MouseFilter: not Control.MouseFilterEnum.Ignore })
        {
            return null;
        }

        var cell = CellUnderMouse();
        return _battle.Room.IsFloor(cell) ? cell : null;
    }

    private GridCell CellUnderMouse() => ToCell(_floor.LocalToMap(_floor.ToLocal(GetGlobalMousePosition())));

    /// <summary>一个站位的脚底落在哪一格：从脚底往上半格，就是那一格的正中。</summary>
    private GridCell CellOf(Vector2 feet) =>
        ToCell(_floor.LocalToMap(_floor.ToLocal(feet) - new Vector2(0, _floor.TileSet.TileSize.Y / 2f)));

    /// <summary>站在这一格的人画出来的脚底：那一格的下边正中，世界坐标。</summary>
    private Vector2 FeetOf(GridCell cell) =>
        _floor.ToGlobal(_floor.MapToLocal(new Vector2I(cell.X, cell.Y)) + new Vector2(0, _floor.TileSet.TileSize.Y / 2f));

    private static GridCell ToCell(Vector2I cell) => new(cell.X, cell.Y);

    /// <summary>控制器登记表里的键：同一份角色定义可以上场好几个，所以带上他的站位序号。</summary>
    private static string KeyOf(Combatant combatant) => $"{combatant.Character.Id}#{combatant.Index}";

    private InvalidOperationException Missing(string exportName, string what) =>
        new($"{nameof(BattleStage)}（节点 {Name}）的 {exportName} 没接上 —— 它要的是{what}");

    /// <summary>登记表里的控制器：这一场只看它是玩家还是 AI，自己不出主意。</summary>
    private sealed class Driver(ActorControllerKind kind) : IActorController
    {
        public ActorControllerKind Kind { get; } = kind;

        public ActorIntent Decide(in ActorView view) => new("idle");
    }
}
