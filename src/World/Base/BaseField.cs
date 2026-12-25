using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;
using Tinderhearth.World.Maps;

namespace Tinderhearth.World.Base;

/// <summary>
/// 一片地：把 <see cref="Plot"/> 那台状态机接到瓦片层和作物精灵上。
/// </summary>
/// <remarks>
/// 规则一行都不在这里。状态、流转、浇水、荒置退化全在 <see cref="Plot"/> 里（规则层，不引用
/// Godot，有单元测试盯着），那片地本身在规则层的世界状态里（<see cref="WorldState"/>）。本类只把引擎那一侧接到
/// 规则上：把瓦片层的格坐标对上那片地的一格；把对一格地做事的那一下翻译成一次状态机调用，床那一下翻译成一次睡觉；
/// 把状态画出来；读回与写下存档那个文件。规则出自设计仓 design/地块系统.md。
///
/// 对一格地做事那个键不在这里听：本场景那一个接交互键的节点听，按下、按着与松开交过来（<see cref="IMapGround"/>、<see cref="MapInteraction"/>）。
/// 床那一下是 F，与地不是同一个键（工作区根 desc/按键操作.md 的「在基地和城区里」）。
///
/// 一个键按当前格的状态派发，不是先选工具再用。六个状态各自恰好对应一个动作：未清理→清理、
/// 可耕→锄、已锄→播种、已播种→浇水、待收→收获、待清→清枯株（<see cref="PlotWorks"/>）。代价是实机试不到「对着可耕地
/// 按播种被拒」那条路，那条由 tests/Economy/PlotTests.cs 守着。开荒与锄地要按住，读条满了才做；播、浇、收、清枯株按下就做。
/// 一次按住做哪一样、读条走到哪、什么时候从头算，判在规则层的 <see cref="FieldWorkHold"/>，这里只把它翻成状态机调用、读条那一圈与即时提示。
///
/// 播哪一种作物取随身栏选中那一格，屏幕上的随身栏画的是背包上随身栏那一排；判定与扣种子在 <see cref="Planting.TryPlantFromBag"/>。
/// 种子在游戏菜单里向来福杂货店订，订的落进家旁边的货物箱，从那里拿进背包（<see cref="CargoBoxSpot"/>）。
/// </remarks>
public partial class BaseField : Node, IMapGround
{
    /// <summary>耕地那一层。代码往它上面刷，作者不要手刷。</summary>
    /// <remarks>
    /// 耕地是叠在天然地形之上的独立一层。分两层的好处是荒置退化时清掉这一层，底下那层自己就
    /// 露出来了，于是「这格原来是草还是裸土」不用存。
    ///
    /// 这一层走四边拼接，也就是引擎内置地形模式里的 Match Sides，16 张图。天然地形那一层走的是
    /// 双网格，两套不一样。分层依据见设计仓 production/场景绘制约定.md 的「地面分几层」一节。
    /// </remarks>
    [Export]
    public TileMapLayer? TilledLayer { get; set; }

    /// <summary>
    /// 作物精灵放进哪个节点。要接那个勾了 Y Sort Enabled 的节点本身，角色也得在它下面。
    /// </summary>
    /// <remarks>
    /// 俯视的前后遮挡按脚底的纵向位置排，引擎那一侧就是 <c>y_sort_enabled</c>。
    ///
    /// 不要另给作物开一个子容器：父节点开了 Y 排序而某个子节点没开时，那个子节点参与排序，但
    /// 它自己的孩子会按它那一个 y 位置整体渲染。所以把作物塞进一个单独的 <c>Node2D</c> 里，
    /// 整片作物会一起压在角色前面或后面，而引擎不报错，只表现为走到作物后面却压在它上面。
    /// </remarks>
    [Export]
    public Node2D? CropsContainer { get; set; }

    /// <summary>当前操作格。全部逐格动作都从它读要作用的格子。</summary>
    [Export]
    public BaseCellCursor? Cursor { get; set; }

    /// <summary>这一片地左上角那一格的格坐标。</summary>
    [Export]
    public Vector2I FieldOrigin { get; set; }

    /// <summary>这一片地有几格宽、几格高。两个方向都要至少 1。</summary>
    [Export]
    public Vector2I FieldSizeInCells { get; set; } = Vector2I.One;

    /// <summary>这一片地起始处在哪个状态。</summary>
    /// <remarks>
    /// 这不是兜底默认值，而是一个要由场景回答的问题：地图上哪几格是荒地、哪几格已经开垦过，
    /// 本来就是作者刷地图时决定的。
    ///
    /// <see cref="Plot"/> 只接受三个起步状态（未清理、可耕、已锄），带作物的状态必须经过播种。
    /// 开局没有锄好的地（工作区根 desc/经营规则.md 的「开局」），所以游戏里填 <see cref="PlotState.Uncleared"/>；
    /// <see cref="PlotState.Tilled"/> 只留给调试时跳过开荒与锄地。
    /// </remarks>
    [Export]
    public PlotState InitialState { get; set; } = PlotState.Uncleared;

    /// <summary>荒置退化天数：已锄的空格连着这么多天没作物就退回可耕。</summary>
    /// <remarks>
    /// 没有默认值，必须在检查器里填，而且要实机试：太短会罚出远门的玩家，太长则荒置这条规则
    /// 形同虚设。小于 1（没填就是 0）时启动当场报错。
    /// </remarks>
    [Export]
    public int FallowRevertDays { get; set; }

    /// <summary>浇满水时一次收几件。</summary>
    /// <remarks>
    /// 下面三个收获量都没有默认值，都要实机试。它们的形式校验在 <see cref="HarvestYieldRule"/> 里。
    /// </remarks>
    [Export]
    public int HarvestBaseCount { get; set; }

    /// <summary>一次没浇时的产量系数，必须大于零：一次没浇也不该颗粒无收。</summary>
    [Export]
    public double MinWaterFactor { get; set; }

    /// <summary>浇满时的产量系数，不得低于下限。</summary>
    [Export]
    public double MaxWaterFactor { get; set; }

    /// <summary>作物长成那一下掷变异的基础值，全库一个。</summary>
    /// <remarks>
    /// 这两个变异几率的量都没有默认值，要实机种过几季才定得下来。形式校验在 <see cref="MutationChanceRule"/> 里：
    /// 基础值必须大于零、不大于上限，上限必须小于 1。
    /// </remarks>
    [Export]
    public double MutationBaseChance { get; set; }

    /// <summary>加了事件与设备的修饰之后，变异几率最多到多少。必须小于 1。</summary>
    [Export]
    public double MutationChanceCap { get; set; }

    /// <summary>耕地那一层用的是 TileSet 里第几个地形集。</summary>
    [Export]
    public int TilledTerrainSet { get; set; }

    /// <summary>干耕地是那个地形集里的第几种地形。</summary>
    [Export]
    public int DryTerrain { get; set; }

    /// <summary>湿耕地是第几种地形。</summary>
    /// <remarks>
    /// 干湿两套图形状完全相同、只换色带，但它们是两种地形、各自做四边拼接。所以一格湿的被干的
    /// 围着时，它显示成「孤立一格」那一张湿的，这是对的，不是拼接错了。做成两种地形而不是整片
    /// 换色，是因为湿的必须逐格看得出来，否则玩家会重复浇或漏浇。
    /// </remarks>
    [Export]
    public int WetTerrain { get; set; }

    /// <summary>各种作物那几张图。一种作物一份，靠标识与作物定义配对。</summary>
    [Export]
    public CropArt[] CropArts { get; set; } = [];

    /// <summary>枯死之后停在地里的那一张，全部作物共用。清掉枯株之前玩家一直看着它。</summary>
    /// <remarks>
    /// 作者的作物图上只画了一份枯死，所以配在这里一处，不在每一份作物素材上各配一次。还没配就勾
    /// <see cref="WitheredNotDrawnYet"/>，枯株画占位框；两样都有或都没有，启动时与作物素材一起报（<see cref="CropArtCheck"/>）。
    /// </remarks>
    [Export]
    public Texture2D? WitheredTexture { get; set; }

    /// <summary>「暂无」：共用的枯死那一张还没配。勾上它，<see cref="WitheredTexture"/> 留空，枯株画占位框。</summary>
    /// <remarks>要显式勾，理由与作物素材那一格相同：空着与漏填长得一样，而漏填不报错。</remarks>
    [Export]
    public bool WitheredNotDrawnYet { get; set; }

    /// <summary>每个物品的图标。一个物品一份，靠标识与物品定义配对；在册的每一个都要有。</summary>
    /// <remarks>
    /// 缺了、重了、尺寸与占地对不上，基地启动时一次全报（<see cref="ItemIconCheck"/>）。随身栏的格子画的就是它。
    /// </remarks>
    [Export]
    public ItemIcon[] ItemIcons { get; set; } = [];

    /// <summary>抬头显示右上角那一块季节格盖的那几张，一季一份，四季都要有（还没画的勾「暂无」）。城区里那一块也用这几张。</summary>
    /// <remarks>接的是 <c>assets/self-drawn/icons/season/</c> 下那四份；缺了、重了、尺寸不对，基地启动时一次全报。</remarks>
    [Export]
    public SeasonIcon[] SeasonIcons { get; set; } = [];

    /// <summary>随身栏那一条。播种时取它选中那一格里的东西。</summary>
    /// <remarks>
    /// 缺了当场报错。没有随身栏就没法知道玩家手上拿的是什么，那时播种只能退回写死一种作物。
    /// </remarks>
    [Export]
    public CarrySlotBarView? CarryBar { get; set; }

    /// <summary>即时提示那一行。一个动作被拒时，屏上由它说清是哪一种。</summary>
    /// <remarks>缺了当场报错：没有它，被拒的那一下在屏上就是没反应，而玩家会把没反应当成坏了。</remarks>
    [Export]
    public InstantNoticeView? Notice { get; set; }

    /// <summary>游戏菜单。背包那一页从这里读背包。</summary>
    /// <remarks>缺了当场报错：没有游戏菜单，基地里看不见背包，打开游戏菜单的键按下去也没反应，而那不报错。</remarks>
    [Export]
    public GameMenuPanel? GameMenu { get; set; }

    private TileMapLayer _tilled = null!;
    private Node2D _crops = null!;
    private BaseCellCursor _cursor = null!;
    private CarrySlotBarView _carry = null!;
    private InstantNoticeView _notice = null!;
    private GameMenuPanel _gameMenu = null!;
    private HarvestYieldRule _yield = null!;
    private MutationChanceRule _mutation = null!;
    private FieldWorkHold _hold = null!;

    // 上一帧人朝哪一向：这一帧转了身，读条从头算。
    private Vector2I _lastFacing;
    private int _bigItem;
    private CurrentWorld _world = null!;
    private DailySettlement _settlement = null!;
    private SaveShardRegistry _registry = null!;
    private SaveStore _store = null!;
    private TextCatalog _text = TextCatalog.Empty;
    private ItemCatalog _items = null!;
    private CommissionContent _commissions = null!;
    private CombatContent _combat = null!;
    private IReadOnlyList<CharacterDefinition> _students = null!;
    private EconomyConfig _economy = null!;
    private EnergyConfig _energy = null!;

    // 抬头显示那两块：就绪那一帧末尾才挂上去，之前是 null。
    private DayHud? _hud;

    /// <summary>现在算数的那一份世界。换图那一方走进别的图时把它交过去（<see cref="Maps.MapTravel"/>）；存档读不出来时还没有，是 <c>null</c>。</summary>
    internal CurrentWorld? World => _world;

    /// <summary>
    /// 家旁边的货物箱与星空补给队的收购那两页从哪读：世界、在册的物品、图标与色板，被拒、卖掉了出在同一条即时提示上，
    /// 动了背包之后随身栏跟着重画。那两样东西打开时取（<see cref="CargoBoxSpot"/>、<see cref="SupplyTeamSpot"/>）；
    /// 核过、存档也读回来之前还没有，是 <c>null</c>。
    /// </summary>
    internal GoodsPageSource? GoodsSource { get; private set; }

    /// <summary>开新档时的背包：空的，第一级的格数。存档默认值与读档时的格数上限都从它来。</summary>
    private Bag _newGameBag = null!;
    private readonly List<Bed> _beds = [];
    private SleepPresentation? _wake;
    private MapTravel? _travel;

    // 日内时钟：不满一分钟的那几秒攒在它里面；今天报过哪几个作息时刻记在世界里，所以换一份也不重报（DayClock）。
    private readonly DayClock _clock = new();

    // 核过、存档也读回来了：之后落到地上的按下、按着与松开才派发（见 IMapGround.PressOnCurrentCell）。
    private bool _checked;

    private readonly Dictionary<string, CropDefinition> _cropDefs = new(StringComparer.Ordinal);

    /// <summary>按种子那一样物品找作物：手上拿的是哪一份种子，播下去就是哪一种。</summary>
    private IReadOnlyDictionary<string, CropDefinition> _cropsBySeed = null!;
    private readonly Dictionary<string, CropArt> _cropArts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemIcon> _itemIcons = new(StringComparer.Ordinal);
    private readonly Dictionary<Season, ItemPicture> _seasonPictures = [];

    private static readonly PictureSet SeasonSet = new("季节", "Season Icons", "Season Id", "Icon");
    private readonly Dictionary<Vector2I, Sprite2D> _cropSprites = [];

    public override void _Ready()
    {
        // 先停掉调试键，落到地上的那一下也先不接，全部校验过了、存档也读回来了再开。_Ready 抛出之后引擎并不会停掉这个节点，
        // 点地那一下与调试键照样会来，而下面那几个字段还是 null —— 于是说清缺了什么的那一条会被成百条空引用刷走；
        // 存档读不出来之后再按推进一天那个调试键，也只会在那条报错下面多刷一条空引用。
        _checked = false;
        SetProcessUnhandledKeyInput(false);
        SetProcess(false);

        _tilled = TilledLayer ?? throw Missing(nameof(TilledLayer), "耕地那一层（叠在天然地形之上的 TileMapLayer）");
        _crops = CropsContainer ?? throw Missing(nameof(CropsContainer), "放作物精灵的那个节点");
        _cursor = Cursor ?? throw Missing(nameof(Cursor), $"当前操作格（挂了 {nameof(BaseCellCursor)} 的节点）");
        _carry = CarryBar ?? throw Missing(nameof(CarryBar), $"随身栏（挂了 {nameof(CarrySlotBarView)} 的节点）");
        _notice = Notice ?? throw Missing(nameof(Notice), $"即时提示那一行（挂了 {nameof(InstantNoticeView)} 的节点）");
        _gameMenu = GameMenu ?? throw Missing(nameof(GameMenu), $"游戏菜单（挂了 {nameof(GameMenuPanel)} 的节点）");

        // 点地那一下由本场景那一个接交互键的节点听，再交到这里。摆了那一组出口的图由它连同别的问题一起报缺了这个节点，
        // 还没摆出口的基地（照那几篇指南先锄地、再睡觉，最后才摆出口）只有这里报：没有它，点地、按 F 都没人接，而那不报错。
        var scene = Owner ?? this;
        var owned = scene.FindChildren("*", "", recursive: true, owned: true);
        if (!owned.OfType<MapExits>().Any() && !owned.OfType<MapInteraction>().Any())
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）所在的场景里没有接交互键的那个节点 —— {MapInteraction.HowToAdd}");
        }

        if (_tilled.TileSet is null)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）接的耕地层（{_tilled.Name}）还没有 TileSet");
        }

        // 框和实际作用的格必须落在同一套网格上。接成两层时它们可能差半格（双网格的显示层就是
        // 刻意偏半格的），引擎不报错，表现是框在这一格、锄的是旁边那一格。
        if (!ReferenceEquals(_cursor.GridLayer, _tilled))
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）接的耕地层是「{_tilled.Name}」，"
                    + $"而当前操作格算坐标用的是「{_cursor.GridLayer?.Name}」，两者必须是同一个节点。"
                    + "尤其不要接双网格的显示层，它往左上偏了半格");
        }

        if (FieldSizeInCells.X < 1 || FieldSizeInCells.Y < 1)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）的 {nameof(FieldSizeInCells)} 是 {FieldSizeInCells} —— "
                    + "两个方向都要至少 1 格，否则这一片地里一格都没有");
        }

        // 三个收获量的校验在 HarvestYieldRule 的构造函数里，所以这里构造一次就等于把它们验了。
        // 没填（全 0）会在这一行当场抛，不用等玩家第一次收获才发现。
        _yield = new HarvestYieldRule(HarvestBaseCount, MinWaterFactor, MaxWaterFactor);

        // 两个变异几率的量同理，没填（全 0）也在这一行当场抛。
        _mutation = new MutationChanceRule(MutationBaseChance, MutationChanceCap);

        if (FallowRevertDays < 1)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）的 {nameof(FallowRevertDays)} 是 {FallowRevertDays} —— "
                    + "荒置退化天数至少 1 天，要在检查器里填");
        }

        // 作物要指到在册的物品，所以物品先读；读法与启动时那一次核对是同一处（ContentBootstrap.LoadItems）。
        var catalog = ContentBootstrap.BuildCatalog();
        _text = ContentBootstrap.LoadText(catalog);
        _items = ContentBootstrap.LoadItems(catalog, _text);
        var config = ContentBootstrap.LoadConfig(catalog);
        _newGameBag = Bag.NewGame(config, _items, CarrySlotBar.SlotCount);

        // 开荒、锄地各按住多久从配置读，缺了这里当场抛（启动时那一次也读过）。
        _hold = new FieldWorkHold(FieldWorkConfig.Load(catalog));
        LoadCropDefinitions(catalog);
        _cropsBySeed = CropDefinition.BySeed(_cropDefs);
        _commissions = CommissionContent.Load(catalog);

        // 开新档时手里有多少钱、欠多少从配置读，缺了这里当场抛（启动时那一次也读过）。
        _economy = EconomyConfig.Load(catalog);

        // 熬了夜第二天精力上限压低几点从配置读，缺了这里当场抛（启动时那一次也读过）。
        _energy = EnergyConfig.Load(catalog);

        // 存档里记着每个人上一趟带的兵器攻击，读档时按讨伐那份内容认。
        _combat = CombatContent.Load(catalog);

        // 名册里的学生：委托板出到哪一档难度照他们的平均等级查。名册还没进世界状态，读开局那一份（启动时核过每一个都在册）。
        _students = [.. RosterConfig.Load(catalog).StartingStudentIds.Select(id => _combat.Characters[id])];
        _settlement = StandardSettlement.Create(
            _cropDefs, _commissions, _students, _economy, _energy, FallowRevertDays, RollMutation, WriteSave, PrintSummary);
        IndexCropArts();
        IndexItemIcons();
        IndexSeasonIcons();
        PrintNotDrawnYet();

        _carry.Icons = IconFor;
        LoadWorld();

        // 背包与钱每次打开现读：睡一觉之后世界状态换了一份，它们也跟着换。丢不掉那一下出在同一条即时提示上；
        // 背包页挪了随身栏那一排里的东西，屏幕上的随身栏跟着重画。页照背包各级里最大的那个画，没开的格子锁着。
        // 背包里的宝箱右键打开，开出来的进主角的背包；掷的那一串从现在那一份世界定下。宝箱定义与变异的几率启动时那一次也读过、核过。
        var palette = ContentBootstrap.LoadPalette();
        var chestDefinitions = ChestDefinition.LoadAll(catalog, _items);
        var loot = LootConfig.Load(catalog);
        var chests = new BagChests(
            chestDefinitions, () => true,
            place => ChestOpening.Open(_world.State, _world.State.Bag, place, chestDefinitions, loot), AnnounceOpened: true);
        _gameMenu.Bag = new BagPageSource(
            () => _world.State.Bag, () => _world.State.Wallet.Copper, config.BackpackGridBounds, IconFor, palette, _notice.Show,
            RefreshCarryBar, chests);

        // 订货那一页：货架是在册的每一种作物的种子；订的货落进世界里那个货物箱，订好了出在同一条即时提示上。
        _gameMenu.Order = new OrderPageSource(
            () => _world.State, GeneralStore.Shelf(_cropDefs.Values, _items), _items, IconFor, palette, _notice.Show);

        // 债务那一页：钱从现在那一份世界的钱包出，抵的是它记着的那份债；还了出在同一条即时提示上。
        _gameMenu.Debt = new DebtPageSource(() => _world.State, _economy, _notice.Show);

        // 属性那一页：主角与名册里的学生换着看，加的点记进现在那一份世界；只在基地里加得了，加完出在同一条即时提示上。
        _gameMenu.Attributes = new AttributesPageSource(
            () => _world.State, _combat, [_combat.Characters[CharacterDefinition.ProtagonistId], .. _students], () => _gameMenu.Context,
            _notice.Show);

        // 货物箱与收购那两页：读的也是现在那一份世界，拿进、卖掉的东西若在随身栏那一排，屏幕上的随身栏跟着重画。
        GoodsSource = new GoodsPageSource(() => _world.State, _items, IconFor, palette, _notice.Show, RefreshCarryBar);
        RefreshAll();

        // 床与醒来那一套各在自己的 _Ready 里登记过来，谁先谁后看场景树，所以等这一帧所有节点都就绪了再核。
        Callable.From(RequireWakeWhereBedsAre).CallDeferred();

        // 抬头显示那两块挂在界面根那一层上；界面根的各层在它自己的 _Ready 里才搭好，所以也推迟到这一帧末尾。
        Callable.From(MountHud).CallDeferred();

        _checked = true;
        SetProcessUnhandledKeyInput(true);
        SetProcess(true);
    }

    /// <summary>
    /// 日内时钟随现实走：每帧把这一帧的现实秒数交给它，走到的作息时刻当场处理（<see cref="DayClock"/>）；再照现在那一份世界重写抬头显示。
    /// </summary>
    /// <remarks>
    /// 开着界面时世界暂停、本节点不跑；讨伐与城区里基地整棵摘下，也不跑：时钟在这几段里都停着。睡下到醒来那一段与到点自语那一下
    /// （<see cref="SleepPresentation.InputClosed"/>）不暂停世界，这里自己挡。城区里的时钟在那张图那一组出口上（<see cref="MapExits"/>）。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (_wake?.InputClosed != true)
        {
            Reached(_clock.Advance(_world.State, delta));
        }

        RefreshHud();
    }

    /// <summary>走到了这几个作息时刻：22:00 与 25:00 即时提示那一行各说一句，25:30 到点强制结束。</summary>
    private void Reached(IReadOnlyList<DayMoment> moments)
    {
        foreach (var moment in moments)
        {
            if (moment == DayMoment.ForcedEnd)
            {
                ForcedEnd();
                continue;
            }

            var line = DayNotices.NoticeFor(moment, _text)
                ?? throw new InvalidOperationException($"作息时刻「{moment}」没有即时提示那一句");
            _notice.Show(line);
            GD.Print("[时钟] ", line);
        }
    }

    /// <summary>
    /// 25:30 到点强制结束：主角头顶冒一个气泡说一句，停一会儿暗下去；整屏盖住之后他站到床前，这一天照强制结束推进，
    /// 之后与睡下去一模一样，只多算一次熬夜（设计仓 design/每日结算系统.md 的「入口」一节）。
    /// </summary>
    /// <remarks>
    /// 正按住开荒、锄地读条时到点，这一下作废：说那一句时输入那道闸已经关上，接交互键的那个节点见闸关着就把读条撤了
    /// （<see cref="MapInteraction"/>），不做也不扣精力。没摆醒来那一套的基地当场推进，结果只打在输出面板上，与 <see cref="Sleep"/> 一样。
    /// </remarks>
    private void ForcedEnd()
    {
        GD.Print("[时钟] 到点了，这一天强制结束");
        if (_wake is null)
        {
            StandAtBed();
            EndDay(DayEndSource.ForcedEnd);
            return;
        }

        var player = _cursor.Player ?? throw new InvalidOperationException(
            $"{nameof(BaseField)}（节点 {Name}）的当前操作格没接主角 —— 到点那一句要冒在他头顶");
        var line = DayNotices.ForcedEndLine(_text, Random.Shared.Next(DayNotices.ForcedEndLineKeys.Count));
        _wake.BeginForcedEnd(player, player.HeadOffsetY, line, StandAtBed, () => EndDay(DayEndSource.ForcedEnd), _text, _store.Path);
    }

    /// <summary>
    /// 人在城区里到点、已经被换图那一方带回基地站在回家点上（<see cref="MapTravel"/>）：画面还盖着，照强制结束推进一天，
    /// 再揭开、弹摘要，与在基地里到点的后半段一样。
    /// </summary>
    internal void ForcedEndArrivedHome()
    {
        GD.Print("[时钟] 在城区里到点，回到基地，这一天强制结束");
        if (_wake is null)
        {
            EndDay(DayEndSource.ForcedEnd);
            return;
        }

        _wake.BeginCovered(() => EndDay(DayEndSource.ForcedEnd), _text, _store.Path);
    }

    /// <summary>主角站到床前：到点强制结束、整屏盖住的那一刻。站在哪由换图那一方给，就是出征回来站的那个回家点（<see cref="MapTravel"/>）。</summary>
    private void StandAtBed()
    {
        if (_travel is null)
        {
            GD.PrintErr("[时钟] 这张图上没有换图那一方（挂了 ", nameof(MapTravel), " 的节点），到点之后主角留在原地");
            return;
        }

        _travel.StandAtHomePoint();
    }

    /// <summary>摆了床就必须有醒来那一套：没有的话睡下去既没有淡出淡入，也没有摘要弹窗。</summary>
    private void RequireWakeWhereBedsAre()
    {
        if (_beds.Count > 0 && _wake is null)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）这片地摆了床（{string.Join("、", _beds.Select(b => b.Name))}），"
                    + $"却没有醒来那一套（挂了 {nameof(SleepPresentation)} 的节点）—— 睡下去之后没有淡出淡入，也没有摘要弹窗");
        }
    }

    /// <summary>
    /// 对一格地做事那个键按下去了（鼠标左键、手柄左面键），由接交互键的那个节点交过来：照当前操作格那一格的状态定这一次做哪一样，
    /// 播、浇、收、清枯株当场做，开荒、锄地开始读条。
    /// </summary>
    /// <remarks>核过、存档也读回来之前什么都不做：那时世界还没有，派发下去只会刷一串空引用。之后的按着与松开同理。</remarks>
    void IMapGround.PressOnCurrentCell()
    {
        if (!_checked)
        {
            return;
        }

        // 鼠标点着人身边另一向的那一格时，人先转过去：做哪一格就朝着哪一格。要在记下朝向之前转，不然下一帧会被当成转了身。
        _cursor.TurnPlayerToCell();
        var target = CurrentTarget();
        if (target.Work is null)
        {
            // 不在这一片地里：地上没有可做的，屏上不写。打这一行只是给开发期看的。
            GD.Print("[地块] ", _cursor.Cell, " 不在这一片地里");
        }

        // 精力用光了，要扣精力的那几样不做也不读条；清枯株不扣，照做（HandWork）。
        if (target.Work is { } work && !HandWork.HasEnergyFor(work, _world.State, Protagonist, _energy))
        {
            var line = _text[BaseNotices.NoEnergyKey];
            _notice.Show(line);
            GD.Print("[地块] ", target.Cell, " ", work, " 做不了：", line);
            return;
        }

        _lastFacing = _cursor.PlayerFacing;
        Apply(_hold.Press(target));
    }

    /// <summary>那个键还按着：读条往前走一帧；人走着、转了身，或者当前操作格换了，从头算（<see cref="FieldWorkHold"/>）。</summary>
    void IMapGround.HoldOnCurrentCell(double deltaSeconds)
    {
        if (!_checked || !_hold.Holding)
        {
            return;
        }

        // 按着时把指针挪到人身边另一向的那一格，人跟着转过去，读条从头算（转了身）。
        _cursor.TurnPlayerToCell();
        var facing = _cursor.PlayerFacing;
        var moved = _cursor.PlayerWalking || facing != _lastFacing;
        _lastFacing = facing;
        Apply(_hold.Hold(CurrentTarget(), moved, deltaSeconds));
    }

    /// <summary>那个键松开了：按的是开荒或锄地、一格都没做成，即时提示那一行写要按住。</summary>
    void IMapGround.ReleaseOnCurrentCell()
    {
        if (!_checked || !_hold.Holding)
        {
            return;
        }

        Apply(_hold.Release());
    }

    /// <summary>这一次按住作废：不做、不提示，那一圈藏起来。</summary>
    void IMapGround.CancelHold()
    {
        if (!_checked)
        {
            return;
        }

        _hold.Cancel();
        _cursor.ShowHold(null);
    }

    /// <summary>一张床把自己登记到这片地上，由床在它的 _Ready 里核过之后调，摘下再挂回时在它进树时再调一次。</summary>
    /// <remarks>床与这片地谁先 _Ready 取决于它们在场景树里的先后，所以这里只记下来，不读这片地的任何状态。</remarks>
    internal void RegisterBed(Bed bed)
    {
        if (!_beds.Contains(bed))
        {
            _beds.Add(bed);
        }
    }

    /// <summary>床离开场景树时把自己撤掉。</summary>
    internal void UnregisterBed(Bed bed) => _beds.Remove(bed);

    /// <summary>醒来那一套把自己登记到这片地上，由它在自己的 _Ready 里核过之后调，摘下再挂回时在它进树时再调一次。一片地只认一套。</summary>
    internal void RegisterWake(SleepPresentation wake)
    {
        if (_wake is not null && !ReferenceEquals(_wake, wake))
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）接了两套醒来的表现（{_wake.Name} 与 {wake.Name}）—— 一片地只摆一套");
        }

        _wake = wake;
    }

    /// <summary>醒来那一套离开场景树时把自己撤掉。</summary>
    internal void UnregisterWake(SleepPresentation wake)
    {
        if (ReferenceEquals(_wake, wake))
        {
            _wake = null;
        }
    }

    /// <summary>换图那一方把自己登记到这片地上：到点强制结束时主角站到它那个回家点上。摘下再挂回时它进树时再调一次。一片地只认一个。</summary>
    internal void RegisterTravel(MapTravel travel)
    {
        if (_travel is not null && !ReferenceEquals(_travel, travel))
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）接了两个换图的（{_travel.Name} 与 {travel.Name}）—— 一张图只摆一个");
        }

        _travel = travel;
    }

    /// <summary>换图那一方离开场景树时把自己撤掉。</summary>
    internal void UnregisterTravel(MapTravel travel)
    {
        if (ReferenceEquals(_travel, travel))
        {
            _travel = null;
        }
    }

    /// <summary>开发期的调试键：推进一天、给一笔钱、放一件大东西、时刻往后推一小时。哪个键登在 <see cref="DebugKeys"/>。</summary>
    /// <remarks>
    /// 直接读按键、不走 <c>InputMap</c>，理由在 <see cref="DebugKeys"/>；键从那一处取，冲突测试才看得见它们。
    ///
    /// 推进一天与床走同一条路（<see cref="Sleep"/>），所以摆了醒来那一套时它也淡出淡入、也弹摘要。
    /// 睡下到醒来那一段里这几个键都不响应：它们不经输入门面，门面上那道闸挡不住它们，只能在这里挡。
    /// </remarks>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || _wake?.InputClosed == true)
        {
            return;
        }

        if (InputMapInstaller.IsDebugKey(key, DebugKeys.BaseEndDay))
        {
            Sleep();
        }
        else if (InputMapInstaller.IsDebugKey(key, DebugKeys.BaseGiveMoney))
        {
            GiveMoney();
        }
        else if (InputMapInstaller.IsDebugKey(key, DebugKeys.BaseGiveBigItem))
        {
            GiveBigItem();
        }
        else if (InputMapInstaller.IsDebugKey(key, DebugKeys.BaseSkipHour))
        {
            SkipHour();
        }
    }

    /// <summary>开发期的调试键：时刻往后推一小时，当作现实过了一分钟交给日内时钟，走到的作息时刻照样报；推到 25:30 为止。</summary>
    /// <remarks>实机验 22:00、25:00 与 25:30 那几刻不用干等十几分钟。它与另几个键一样直接读按键、不进输入映射。</remarks>
    private void SkipHour()
    {
        var reached = _clock.Advance(_world.State, ClockTime.MinutesPerHour * DayClock.RealSecondsPerMinute);
        GD.Print("[时钟] 调试键往后推了一小时，现在 ", ClockDisplay.Of(_world.State.Time), "（", _world.State.Time, "）");
        Reached(reached);
    }

    /// <summary>
    /// 开发期的调试键：往背包里放下一件大东西，占不止一格的那几样轮着给，有品质的星数也轮着给，一次一件（<see cref="BigItemSamples"/>）。
    /// </summary>
    /// <remarks>
    /// 作者要在背包页里看大图、试挪大块、看几颗星，现在没有别的路子拿到大东西与星数不同的东西。它与另两个键一样直接读按键、不进输入映射。
    /// 放不下就一件不放，屏上那一行说清是满了还是放不下这么大的，这一件也不往后挪 —— 腾出位置再按，给的还是这一件。
    /// </remarks>
    private void GiveBigItem()
    {
        var cycle = BigItemSamples.Cycle(_items);
        if (cycle == 0)
        {
            GD.Print("[背包] 在册的物品里没有占不止一格的东西，这个键没东西可给");
            return;
        }

        var (itemId, stars, count) = BigItemSamples.Sample(_items, _bigItem);
        var what = stars is { } n ? $"{itemId}（{n} 星）" : itemId;
        var bag = _world.State.Bag;
        if (!bag.TryAdd(itemId, stars, count))
        {
            // 放不下时背包一件没变，这时问的就是这一次为什么放不下。
            var refusal = bag.RefusalFor(itemId, stars, count)
                ?? throw new InvalidOperationException($"背包放不下 {itemId}，却答不出为什么放不下");
            var line = BaseNotices.ForBigItem(refusal, _text);
            _notice.Show(line);
            GD.Print("[背包] 一圈 ", cycle, " 件里的第 ", _bigItem + 1, " 件大东西 ", what, " 没放进背包：", line);
            return;
        }

        // 大东西进不了随身栏那一排，屏幕上的随身栏不用重画。
        GD.Print("[背包] 一圈 ", cycle, " 件里的第 ", _bigItem + 1, " 件大东西 ", what, " 放进了背包");
        _bigItem = BigItemSamples.Next(_bigItem, cycle);
    }

    /// <summary>开发期的调试键：往主角的钱包里加一笔钱，加多少在经济那一份配置里（<see cref="EconomyConfig.DebugGrantCopper"/>）。</summary>
    /// <remarks>
    /// 作者实机时不用种一轮就买得起每一样种子；种子照旧要订、从家旁边的货物箱拿。它与推进一天那个键一样直接读按键、不进输入映射，理由同上。
    /// 钱写在背包页上，屏上不另出一行：按完打开背包页看。
    /// </remarks>
    private void GiveMoney()
    {
        var wallet = _world.State.Wallet;
        wallet.Add(_economy.DebugGrantCopper);
        GD.Print("[钱] 调试键给了 ", MoneyText.Of(_economy.DebugGrantCopper, _text), "，现在有 ", MoneyText.Of(wallet.Copper, _text));
    }

    /// <summary>上床：先问一句「现在是几点，需要休息吗」，确认了才睡下去（<see cref="Sleep"/>），取消就接着玩。床调它。</summary>
    /// <remarks>
    /// 不小心按到床，不该白白丢掉这一天剩下的时间。问话开着时世界暂停，时钟也停着。推进一天那个调试键不问，直接睡。
    /// 没摆醒来那一套的基地没有窗可开，照旧当场睡下去。
    /// </remarks>
    internal void AskToSleep()
    {
        if (_wake is null)
        {
            Sleep();
            return;
        }

        var question = DayNotices.BedQuestion(_world.State.Time, _text);
        _wake.AskToSleep(question, _text[DayNotices.BedYesKey], _text[DayNotices.BedNoKey], Sleep);
    }

    /// <summary>睡下去：床（问过之后）与推进一天那个调试键都调它，别处调不到。</summary>
    /// <remarks>
    /// 推进一天没有第二条路，调试键也走这一条（设计仓 design/每日结算系统.md 的「入口」一节）：
    /// 另开一条的话，调试推的那天没走完整串，而那种不一致在排缺陷时会把人带到错的方向。
    ///
    /// 摆了醒来那一套（<see cref="SleepPresentation"/>）就由它走淡出、结算、淡入、弹窗；没摆就当场结算，
    /// 结果只打在输出面板上。后一种是作物素材表那份实机清单搭出来的基地，那时还没有床。
    /// </remarks>
    internal void Sleep()
    {
        if (_wake is null)
        {
            EndDay(DayEndSource.Sleep);
            return;
        }

        _wake.Begin(() => EndDay(DayEndSource.Sleep), _text, _store.Path);
    }

    /// <summary>
    /// 推进一天：走每日结算那唯一的入口，然后重画，并把结果打在输出面板上。只由 <see cref="Sleep"/> 与到点强制结束
    /// （<see cref="ForcedEnd"/>）走到，来源各报各的。
    /// </summary>
    /// <remarks>没推进时世界一格没动，输出面板上说清停在哪一步、为什么；停在自动存档那一步时连存档路径一起写。</remarks>
    private SettlementOutcome EndDay(DayEndSource source)
    {
        var outcome = _settlement.EndDay(_world, source);
        if (!outcome.Advanced)
        {
            GD.PrintErr("[结算] 这一天没有推进：停在「", outcome.FailedStep, "」，", outcome.Reason,
                        outcome.FailedStep == SettlementSteps.AutoSave ? $"（存档 {_store.Path}）" : "");
            return outcome;
        }

        GD.Print("[结算] 推进到 ", WakeReport.DateText(_world.State.Date, _text));
        PrintBoard();
        RefreshAll();
        return outcome;
    }

    /// <summary>委托板上那几条与现在的冒险评级打在输出面板上，一条一行。</summary>
    /// <remarks>板在锈月酒馆里看；基地里游戏菜单上那一页还没有，归设计仓台账 UI-26，在那之前基地里从这里看板上补上了什么。</remarks>
    private void PrintBoard()
    {
        var state = _world.State;
        var rank = state.Rating.RankIn(_commissions.Config);
        GD.Print("[委托板] 现在 ", state.Time, "，冒险评级 ", _text[rank.NameKey], "（", state.Rating.Points, " 点），板上 ",
                 state.Commissions.Posted.Count, " 条");
        foreach (var posted in state.Commissions.Posted)
        {
            var template = CommissionBoard.TemplateOf(posted, _commissions);
            var cost = _commissions.CostOf(template);
            var trait = _commissions.Config.Traits.First(t => t.Id == posted.TraitId);
            GD.Print("[委托板]   ", _text[template.ObjectiveKey], "：", _text[_commissions.DifficultyOf(template).NameKey],
                     "，", template.MinParty, "–", template.MaxParty, " 人，", cost.Hours, " 小时、", cost.Energy,
                     " 点精力，押金 ", _commissions.DepositOf(template), " 铜币，特性", _text[trait.NameKey],
                     "，还剩 ", posted.DaysLeftOn(state.Date), " 天");
        }
    }

    /// <summary>写正式存档：拼成文本、原子替换那个文件，写成之后报出路径与各分片的字节数。</summary>
    /// <remarks>
    /// 写不成就抛：结算接住它，这一天不推进，那句话就是原因。
    ///
    /// 写进文件那一下必须是这一步里最后一件会失败的事：它之后再抛，盘上已经是新的一天，结算却当这一天没有推进。
    /// 所以各分片的字节数在写之前量好。
    /// </remarks>
    private void WriteSave(WorldState world)
    {
        var text = BaseSave.Write(_registry, world);
        var shards = SaveFile.ShardBytes(text);
        var total = _store.Write(text);
        GD.Print("[存档] 写成 ", _store.Path, "，共 ", total, " 字节（",
                 string.Join("、", shards.Select(s => $"{s.Id} {s.Bytes}")), "）");
    }

    /// <summary>醒来那一步交出来的摘要：完整明细逐格打在输出面板上，一格一行。</summary>
    /// <remarks>
    /// 完整明细的家是游戏菜单上那一页，那一页还没有，归设计仓台账 UI-20。简版弹窗读的也是这一份摘要，由醒来那一套弹。
    /// </remarks>
    private void PrintSummary(SettlementSummary summary)
    {
        foreach (var line in WakeReport.DetailLines(
            summary, _text, id => _cropDefs[id].NameKeyIn(_items), id => _commissions.Templates[id].ObjectiveKey))
        {
            GD.Print("[结算] ", line);
        }
    }

    /// <summary>掷一次变异，用系统随机数。几率读的是这一刻作用在地上的修饰。</summary>
    /// <remarks>
    /// 事件与设备那两路修饰还没有来源，归设计仓台账 GP-52 与 GP-28，所以现在交进去的是空的，几率就是基础值。
    /// </remarks>
    private bool RollMutation() => Random.Shared.NextDouble() < _mutation.ChanceWith([]);

    /// <summary>当前操作格这一刻是哪一格、要做哪一样；不在这一片地里时没有要做的。那一格一直挨着人（<see cref="WorkCell"/>）。</summary>
    private FieldWorkTarget CurrentTarget()
    {
        var cell = ToGridCell(_cursor.Cell);
        return _world.State.Plots.TryGet(cell, out var plot)
            ? new FieldWorkTarget(cell, PlotWorks.Of(plot.State))
            : new FieldWorkTarget(cell, null);
    }

    /// <summary>照规则层交回的那一步做：点一下的当场做，读满了的在那一格上开荒或锄地，没按住的写一句提示；再照读条走到哪画那一圈。</summary>
    private void Apply(FieldWorkStep step)
    {
        switch (step.Outcome)
        {
            case FieldWorkOutcome.Tap or FieldWorkOutcome.Done:
                Do(step.Cell, step.Work);
                break;
            case FieldWorkOutcome.Hint:
                var line = BaseNotices.ForHold(step.Work, _cursor.Device, _text);
                _notice.Show(line);
                GD.Print("[地块] ", step.Cell, " 没按住：", line);
                break;
        }

        _cursor.ShowHold(_hold.Reading ? _hold.Progress : null);
    }

    /// <summary>在这一格上做这一样。</summary>
    private void Do(GridCell cell, PlotWork work)
    {
        if (!_world.State.Plots.TryGet(cell, out var plot))
        {
            throw new InvalidOperationException($"要在 {cell} 上{work}，可那一格不在这一片地里 —— 规则层交回的格是当前操作格，应当已经核过");
        }

        var acted = work switch
        {
            PlotWork.Clear => plot.Clear(),
            PlotWork.Till => plot.Till(),
            PlotWork.Plant => PlantFromHand(plot, cell),
            PlotWork.Water => plot.Water(),
            PlotWork.Harvest => Harvest(plot, cell),
            PlotWork.ClearWithered => plot.ClearWithered(),
            _ => throw new ArgumentOutOfRangeException(nameof(work), work, "对一格地多了一样要做的事，这里没有接它"),
        };

        GD.Print("[地块] ", cell, " ", work, " → ", plot.State, acted ? "" : "（这一下没有效果）");

        if (acted)
        {
            // 扣在这一下做成的时候：被拒的那一下不扣，开荒、锄地读条满了才走到这里。不够就扣到 0 为止（HandWork）。
            var paid = HandWork.Pay(work, _world.State, Protagonist, _energy);
            GD.Print("[精力] ", work, " 扣了 ", paid, " 点，还剩 ", _world.State.EnergyLeftOf(Protagonist, _energy), " 点");
            RefreshAll();
        }
    }

    /// <summary>主角的角色定义：亲自干活扣的是他的精力，力量与体质从这里读。</summary>
    private CharacterDefinition Protagonist =>
        _combat.Characters.TryGetValue(CharacterDefinition.ProtagonistId, out var protagonist)
            ? protagonist
            : throw new InvalidOperationException(
                $"讨伐那一份内容里没有主角「{CharacterDefinition.ProtagonistId}」—— 亲自干活要扣他的精力");

    /// <summary>播一次：手上那一格是背包里的哪一格，就从那一格拿一颗种子去播。</summary>
    /// <remarks>
    /// 判定与扣种子在 <see cref="Planting.TryPlantFromBag"/>，被拒时写哪一句在 <see cref="BaseNotices"/>；本方法把那一句交给
    /// 即时提示，输出面板也打同一句，带上是哪一格。屏幕上的随身栏画的是背包上随身栏那一排，所以选中第几格就是那一排第几格。
    ///
    /// 三种原因要分得开（手上是空格、手上不是种子、这一格不许播）。合并成一句「不能播」之后，
    /// 玩家按下去没反应，而他不知道该换格子、换东西还是先锄地。
    /// </remarks>
    private bool PlantFromHand(Plot plot, GridCell cell)
    {
        var result = Planting.TryPlantFromBag(
            plot,
            _world.State.Bag,
            _carry.Bar.SelectedIndex,
            id => _cropsBySeed.TryGetValue(id, out var crop) ? crop : null);

        if (BaseNotices.ForSowing(result, _text) is string line)
        {
            _notice.Show(line);
            GD.Print("[地块] 播不了 ", cell, "：", line);
        }

        return result == PlantResult.Planted;
    }

    /// <summary>收一次：收成经生产那条管道进主角的背包，放不下那一株照旧待收。</summary>
    /// <remarks>
    /// 判在规则层（<see cref="Harvesting.ByProtagonist"/>），被拒时写哪一句在 <see cref="BaseNotices"/>。不要在这里绕过它直接往背包里放：
    /// 产出入库只有管道那一处，多一个入口，「放不下那一株还在」就只在其中一处成立。
    /// </remarks>
    private bool Harvest(Plot plot, GridCell cell)
    {
        var crop = CropOf(plot) ?? throw new InvalidOperationException(
            $"这一格是 {plot.State}、作物标识是 {plot.CropId}，但找不到那份作物定义");

        var attempt = Harvesting.ByProtagonist(plot, crop, _yield, _world.State.Bag);
        if (BaseNotices.ForHarvest(attempt.Status, _text) is string line)
        {
            _notice.Show(line);
            GD.Print("[地块] 收不了 ", cell, "：", line);
        }

        if (attempt is { Status: HarvestStatus.Stored, Delivery: { } delivery })
        {
            var goods = delivery.Goods;
            GD.Print("[地块] 收上来 ", goods.Count, " 件 ", goods.ItemId, "（", goods.Stars, " 星），进了背包");
        }

        return attempt.Status == HarvestStatus.Stored;
    }

    /// <summary>这一格里那种作物的定义；空地为 <c>null</c>。</summary>
    private CropDefinition? CropOf(Plot plot) =>
        plot.CropId is string id && _cropDefs.TryGetValue(id, out var crop) ? crop : null;

    /// <summary>读全部作物定义。怎么读、什么算坏与启动时那一次核对是同一处（<see cref="CropDefinition.LoadAll"/>）。</summary>
    private void LoadCropDefinitions(ContentCatalog catalog)
    {
        foreach (var (id, crop) in CropDefinition.LoadAll(catalog, _items))
        {
            _cropDefs[id] = crop;
        }
    }

    /// <summary>核全部作物素材，再按标识索引起来。有一处不对就抛，全部问题一次列出来。</summary>
    /// <remarks>判在规则层（<see cref="CropArtCheck"/>），这里只把每一份配了什么交过去。</remarks>
    private void IndexCropArts()
    {
        var problems = CropArtCheck.Problems(
            _cropDefs.Values,
            _items,
            [.. CropArts.Select(art => art?.ToEntry())],
            new WitheredArtEntry(WitheredTexture is not null, WitheredNotDrawnYet));
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）的作物素材有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        foreach (var art in CropArts)
        {
            _cropArts[art.CropId] = art;
        }
    }

    /// <summary>核全部物品图标，再按标识索引起来。有一处不对就抛，全部问题一次列出来。</summary>
    /// <remarks>
    /// 判在规则层（<see cref="ItemIconCheck"/>），这里只把每一份配了什么交过去。启动时就核，不等画到那一格：
    /// 缺图在格子里的样子是空着，而玩家分不清「这一格没东西」和「这一格有东西但没图」。
    /// </remarks>
    private void IndexItemIcons()
    {
        var problems = ItemIconCheck.Problems(_items, [.. ItemIcons.Select(icon => icon?.ToEntry())], UIMetrics.BaseUnit);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）的物品图标有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        foreach (var icon in ItemIcons)
        {
            _itemIcons[icon.ItemId] = icon;
        }
    }

    /// <summary>核季节图标那一组，一次全报；再记下每一季画什么，还没画的写那一季名字的第一个字。</summary>
    private void IndexSeasonIcons()
    {
        var problems = PictureSetCheck.Problems(
            SeasonSet, [.. SeasonIcons.Select(icon => icon?.ToEntry())], DayPanelView.SeasonIds, DayPanelView.SeasonIds,
            new PixelSize(UIMetrics.IconSmall, UIMetrics.IconSmall));
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"{nameof(BaseField)}（节点 {Name}）的季节图标有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }

        foreach (var season in Calendar.SeasonOrder)
        {
            var icon = SeasonIcons.Single(i => i.SeasonId == DayPanelView.SeasonIdOf(season));
            _seasonPictures[season] = icon.NotDrawnYet
                ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[WakeReport.SeasonKey(season)]))
                : ItemPicture.Drawn(icon.Icon!);
        }
    }

    /// <summary>右上角那一块季节格每一季画什么：基地启动时核过的那四份。城区里那一块经换图那一方取这一份。</summary>
    internal IReadOnlyDictionary<Season, ItemPicture> SeasonPictures => _seasonPictures;

    /// <summary>一样东西在格子里画什么。背包里的每一样都在册，在册的每一样都核过有图标资源，所以按标识直接取。</summary>
    /// <remarks>
    /// 图还是「暂无」的那一样写它名字的第一个字（<see cref="IconPlaceholder"/>），名字从文本表取，与背包页下面那一行同一处。
    /// 没勾暂无的那一份，载入时核过图标配了，所以这里不再判缺。
    /// </remarks>
    private ItemPicture IconFor(string itemId)
    {
        var icon = _itemIcons[itemId];
        return icon.NotDrawnYet
            ? ItemPicture.NotDrawnYet(IconPlaceholder.TextFor(_text[_items.Items[itemId].NameKey]))
            : ItemPicture.Drawn(icon.Icon!);
    }

    /// <summary>启动日志列出还剩哪几份是「暂无」：一组一行，一份都没有的那一组不打。</summary>
    /// <remarks>打的是标识，不是名字：要找的是检查器里那一份资源，资源上写的是标识。</remarks>
    private void PrintNotDrawnYet()
    {
        var icons = ItemIconCheck.NotDrawnYet([.. ItemIcons.Select(icon => icon?.ToEntry())]);
        if (icons.Count > 0)
        {
            GD.Print("[素材] 物品图标还是「暂无」的 ", icons.Count, " 份：", string.Join("、", icons));
        }

        var arts = CropArtCheck.NotDrawnYet([.. CropArts.Select(art => art?.ToEntry())]);
        if (arts.Count > 0)
        {
            GD.Print("[素材] 作物素材还是「暂无」的 ", arts.Count, " 份：", string.Join("、", arts));
        }

        if (WitheredNotDrawnYet)
        {
            GD.Print("[素材] 共用的枯死那一张还是「暂无」（", nameof(WitheredNotDrawnYet), "）");
        }
    }

    /// <summary>随身栏照背包上随身栏那一排重画：屏幕上的随身栏自己不存东西，背包变了它就跟着变。</summary>
    /// <remarks>选中第几格不跟着内容走，那由 <see cref="CarrySlotBar.Fill"/> 保证。品质跟着那一堆走，画哪一张图标看它。</remarks>
    private void RefreshCarryBar()
    {
        _carry.Bar.Fill([.. _world.State.Bag.Carry
            .Select(s => s is { } stack ? new CarrySlot(stack.ItemId, stack.Count, stack.Stars) : CarrySlot.Empty)]);
        _carry.OnContentChanged();
    }

    /// <summary>有存档就读回，没有就开新档：日期是开局那一天，地按检查器里那几格铺出来。</summary>
    /// <remarks>
    /// 存档在、却读不出来或被拒时当场报错，不开新档：开了新档，下一次睡觉就会把那份存档盖掉，而它多半只是改过一次
    /// 场景里那片地、或者装少了一个 mod。判在规则层（<see cref="BaseSave"/>），这里只把文件读进来、把报错写上路径。
    /// </remarks>
    private void LoadWorld()
    {
        var sceneField = PlotGrid.Rectangle(ToGridCell(FieldOrigin), FieldSizeInCells.X, FieldSizeInCells.Y, InitialState);

        // 世界种子每次进基地掷一个：开新档用它，读一份还没有种子那一片的旧存档时也补它；读到有种子的存档就用存档里那一个。
        var newGame = WorldState.NewGame(sceneField, _newGameBag.Clone(), _commissions, _economy, Random.Shared.Next(), _students);
        _registry = new SaveShardRegistry();
        WorldShards.Register(_registry, newGame);
        _store = new SaveStore(ModPaths.ResolveUserPath(ModPaths.SaveRoot));

        string? text;
        WorldState world;
        try
        {
            text = _store.ReadOrNull();
            world = BaseSave.LoadOrNew(text, _registry, _cropDefs, _commissions, _combat, newGame);
        }
        catch (Exception e) when (e is SaveRejectedException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"存档 {_store.Path} 读不出来，没有开新档（开了新档，下一次睡觉就会把它盖掉）：{e.Message}", e);
        }

        _world = new CurrentWorld(world);
        GD.Print(text is null ? "[存档] 还没有存档，按开局那一天开新档：" : "[存档] 读回存档：", _store.Path,
                 "，", WakeReport.DateText(world.Date, _text));
        PrintBoard();
    }

    /// <summary>整片重画。</summary>
    /// <remarks>
    /// 整片刷而不是只刷改动过的那一格，因为四边拼接要看邻居：改一格会连带改它四周那几张图，
    /// 而「哪几格要跟着重拼」算错了不报错，只表现为边缘拼错。一小块地才几十格，不值得优化。
    /// </remarks>
    private void RefreshAll()
    {
        RefreshTilledSoil();
        RefreshCropSprites();
        RefreshCarryBar();
        RefreshHud();
    }

    /// <summary>
    /// 把抬头显示那两块挂到界面根那一层上：左下精力那一块（<see cref="BaseHud"/>），右上角季节、时刻与钱那一块（<see cref="DayPanelHud"/>）。
    /// 由代码搭，排法在 <see cref="HudLayout"/>；面板开着时那一层整层藏起来，归界面根管。
    /// </summary>
    /// <remarks>
    /// 图与字体从随身栏接的那一份素材资源取（两边接的是同一份 <c>ui_art.tres</c>），界面根从随身栏往上找：
    /// 随身栏由界面根挪到了抬头显示那一层，它的祖先就是界面根。这样不用作者多接两格。
    /// </remarks>
    private void MountHud()
    {
        var art = UIArtGuard.Require(_carry.Art, $"{nameof(BaseField)}（节点 {Name}）借随身栏那一格");
        var ui = UIRoot.Above(_carry) ?? throw new InvalidOperationException(
            $"{nameof(BaseField)}（节点 {Name}）的随身栏（{_carry.Name}）不在界面根下面 —— 抬头显示那两块要挂在界面根上");
        _hud = new DayHud(ui, art, _text, _world.State, Protagonist, _energy, _seasonPictures);
    }

    /// <summary>抬头显示那两块照现在那一份世界重写：精力、季节与第几天、时刻、钱。还没挂上去时什么都不做。</summary>
    /// <remarks>
    /// 每帧调一次（<see cref="_Process"/>），另在重画整片时调：钱在几页里花、在出征里进出，那几处都不回头叫这里，
    /// 每帧照着现在那一份写最省事。两块各自比过，没变就不动。
    /// </remarks>
    private void RefreshHud() => _hud?.Refresh(_world.State, Protagonist, _energy);

    private void RefreshTilledSoil()
    {
        var dry = new Godot.Collections.Array<Vector2I>();
        var wet = new Godot.Collections.Array<Vector2I>();

        foreach (var (cell, plot) in _world.State.Plots.Cells)
        {
            if (!ShowsTilledSoil(plot.State))
            {
                continue;
            }

            (plot.WateredToday ? wet : dry).Add(ToTileCell(cell));
        }

        _tilled.Clear();
        if (dry.Count > 0)
        {
            _tilled.SetCellsTerrainConnect(dry, TilledTerrainSet, DryTerrain);
        }

        if (wet.Count > 0)
        {
            _tilled.SetCellsTerrainConnect(wet, TilledTerrainSet, WetTerrain);
        }
    }

    /// <summary>哪几个状态要画出耕地那一层。</summary>
    /// <remarks>
    /// 未清理和可耕都不画。可耕格就是普通的可建造格，把它画成犁开的土会让玩家把房子盖在犁沟上。
    /// </remarks>
    private static bool ShowsTilledSoil(PlotState state) => state
        is PlotState.Tilled or PlotState.Planted or PlotState.Harvestable or PlotState.Withered;

    private void RefreshCropSprites()
    {
        Vector2I tileSize = _tilled.TileSet.TileSize;

        foreach (var (gridCell, plot) in _world.State.Plots.Cells)
        {
            Vector2I cell = ToTileCell(gridCell);
            Texture2D? texture = TextureFor(plot);
            if (texture is null)
            {
                if (_cropSprites.Remove(cell, out var stale))
                {
                    stale.QueueFree();
                }

                continue;
            }

            if (!_cropSprites.TryGetValue(cell, out var sprite))
            {
                // Centered = false 是自己算图往哪画，这样「原点在接地那一行、图往上画」写在代码里看得见，
                // 不依赖引擎怎么摆中心点。
                sprite = new Sprite2D { Centered = false, Name = $"Crop{cell.X}_{cell.Y}" };
                _crops.AddChild(sprite);
                _cropSprites[cell] = sprite;
            }

            sprite.Texture = texture;
            sprite.Position = CropOriginIn(cell, tileSize);
            sprite.Offset = DrawnUpFromOrigin(texture);
        }
    }

    /// <summary>一株作物的原点：格子底边中点，取整。</summary>
    /// <remarks>
    /// Y 排序比的是节点位置、不看图画在哪，所以原点要落在作物接地的那一行，与角色的脚底原点同一个口径
    /// （设计仓 production/场景绘制约定.md 的「前后遮挡按脚底位置排序」一节）。原点放在图的左上角时，
    /// 人站进那一格的上半截，脚底比原点靠下，就压到了作物上面。
    ///
    /// 取整是因为像素图落在非整数位置上会被采样成错开一行或者抖动，而引擎不报错。
    /// </remarks>
    private Vector2 CropOriginIn(Vector2I cell, Vector2I tileSize)
    {
        Vector2 centerInField = _crops.ToLocal(_tilled.ToGlobal(_tilled.MapToLocal(cell)));
        return new Vector2(Mathf.Round(centerInField.X), Mathf.Round(centerInField.Y + (tileSize.Y / 2f)));
    }

    /// <summary>图相对原点画在哪：横向居中、底边贴着原点，往上画。</summary>
    /// <remarks>
    /// 图比一格高时它往上长出格子，这是对的，受约束的是它占住几格、不是那张图多大。图宽是奇数时居中会差
    /// 半像素，向下取整把它吃掉，图始终落在整像素上。
    /// </remarks>
    private static Vector2 DrawnUpFromOrigin(Texture2D texture) =>
        new(-Mathf.Floor(texture.GetWidth() / 2f), -texture.GetHeight());

    /// <summary>这一格现在该显示哪一张作物图；没有作物时为 <c>null</c>。</summary>
    /// <remarks>
    /// 枯株画共用的那一张（<see cref="WitheredTexture"/>），不看是哪一种作物，所以图还是「暂无」的作物枯了也画它。
    /// 那种作物的图还是「暂无」时，每个阶段与变异都画同一个占位框，一格那么大（<see cref="NotDrawnYetArt"/>）：
    /// 看得出这一格种着东西，看不出长到哪一步 —— 长到哪一步要等图配上。共用的枯死那一张还是暂无时，枯株也画这个框。
    /// </remarks>
    private Texture2D? TextureFor(Plot plot)
    {
        if (plot.CropId is not string id || !_cropArts.TryGetValue(id, out var art))
        {
            return null;
        }

        if (plot.State is PlotState.Withered)
        {
            return WitheredNotDrawnYet ? NotDrawnYetArt.Box(_tilled.TileSet.TileSize) : WitheredTexture;
        }

        if (art.NotDrawnYet)
        {
            return plot.State is PlotState.Planted or PlotState.Harvestable
                ? NotDrawnYetArt.Box(_tilled.TileSet.TileSize)
                : null;
        }

        return plot.State switch
        {
            // 变异那一株替成熟那一张；那一位只在待收时为真，所以只有这一行读它。不会变异的作物没有那一张：
            // 收成后来改成了不会变异、地里那一株却已经变了，收上来是原来那一种（Harvesting），所以照旧画成熟那一张。
            PlotState.Harvestable when plot.Mutated && art.MutatedRipeTexture is { } mutated => mutated,
            // 待收时 Stage 正好等于成熟那一阶段的序号，所以这两个状态读同一行。
            PlotState.Planted or PlotState.Harvestable => art.TextureForStage(plot.Stage),
            _ => null,
        };
    }

    private InvalidOperationException Missing(string exportName, string what) =>
        new($"{nameof(BaseField)}（节点 {Name}）的 {exportName} 没接上 —— 它要的是{what}");

    /// <summary>瓦片层的格坐标换成规则层那一片地的格坐标。两边一格对一格，只是类型不同。</summary>
    private static GridCell ToGridCell(Vector2I cell) => new(cell.X, cell.Y);

    /// <summary>规则层那一片地的一格换回瓦片层的格坐标。</summary>
    private static Vector2I ToTileCell(GridCell cell) => new(cell.X, cell.Y);
}
