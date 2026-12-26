using System.Globalization;
using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>出手顺序那一队里的一个人：画什么、是不是轮到他、是不是被接管了。</summary>
/// <param name="Picture">他的小头像，或者还没画时写的那一个字。</param>
/// <param name="Current">现在轮到他。</param>
/// <param name="TakenOver">他这一轮被接管了，轮到他时由玩家操作。</param>
public sealed record TurnOrderEntry(ItemPicture Picture, bool Current, bool TakenOver);

/// <summary>技能栏上的一个技能：画什么、叫什么、点不点得了、是不是正在瞄准、还要冷却几回合。</summary>
/// <param name="Picture">这个技能的图标，或者还没画时写的那一个字。</param>
/// <param name="Name">它的名字：指着那一格停一会儿弹出来。</param>
/// <param name="Enabled">点得了：轮到玩家操作的人、没在冷却、MP 够付、占回合的话那一件还没用掉。放不了的都换成不可用那一张。</param>
/// <param name="Aiming">正在瞄准这个技能：那一格换成选中那一张。按 Esc（手柄是右面键）取消，再点一次照旧瞄着。</param>
/// <param name="CooldownLeft">
/// 还要冷却几回合，按这个人自己的回合数，这一回合也算（规则层 <c>Combatant.CooldownLeft</c>）；不在冷却是 0。
/// 大于 0 时那一格的图标压暗，上面正中写这个数。
/// </param>
public sealed record SkillButtonState(ItemPicture Picture, string Name, bool Enabled, bool Aiming, int CooldownLeft);

/// <summary>左下、右下那几个带字按钮：各写什么字，移动重置与结束回合点不点得了。</summary>
/// <param name="LogName">日志那一格的名字。它一直点得了。</param>
/// <param name="ResetMoveName">移动重置那一格的名字。</param>
/// <param name="CanResetMove">移动重置点得了：轮到玩家操作的人这一回合走过、还没用过技能。</param>
/// <param name="EndTurnName">结束回合那一格的名字。</param>
/// <param name="CanEndTurn">结束回合点得了：轮到玩家操作的人。</param>
/// <param name="BagName">背包那一格的名字，在日志右边；讨伐那一间屋没有背包，是 <c>null</c>，那一格不出来。</param>
/// <param name="CanOpenBag">背包点得了：轮到玩家操作的人、没在播、还没分出胜负。</param>
public sealed record BattleButtonsState(
    string LogName, string ResetMoveName, bool CanResetMove, string EndTurnName, bool CanEndTurn, string? BagName, bool CanOpenBag);

/// <summary>战斗区域里多出来的那两样：右上角那块羊皮纸写的那一句，右下角那一组里撤离那一格点不点得了、叫什么。</summary>
/// <param name="Goal">任务目标那一句，带着清掉了几个、一共几个；放不下一行就折成两行。</param>
/// <param name="CanWithdraw">撤离点得了：轮到玩家操作主角、他站在入口那一格、这一回合那一件还没用掉。</param>
/// <param name="WithdrawText">撤离那一格的名字。</param>
public sealed record BattleObjectiveState(string Goal, bool CanWithdraw, string WithdrawText);

/// <summary>左上角那一块里盖图标的一格：画什么，指着停一会儿弹的那一句。</summary>
/// <param name="Picture">那个小图标，或者还没画时写的那一个字。</param>
/// <param name="Name">指着它停一会儿弹出来的那一句，例如「特性：平常」。</param>
public sealed record InfoPanelIcon(ItemPicture Picture, string Name);

/// <summary>
/// 讨伐时屏上一直在的那几块：上面正中一排出手顺序的小头像；左上角是作者画的那一张，放天气、白天黑夜、委托特性与第几轮；
/// 下面正中是技能栏，它上方一行写一个人身上的状态；右下角是撤离、移动重置与结束回合，左下角是藏起头顶的条那个开关、倍速按钮与「日志」；
/// 战斗区域里另有右上角一块羊皮纸写任务目标。怎么排、多大在 <see cref="BattleScreenLayout"/>。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/战斗规则.md 的「画面上一直显示的」与「技能栏与操作」：出手顺序标出现在轮到谁；技能栏在屏幕下方一行，
/// 放着现在操作的人会的技能，左键点或按那一格左上角写的数字键，右键看说明（说明框归 <see cref="SkillInfoDialog"/>）。被接管的那一个在出手顺序里另标一个记号。
/// 「日志」点开这一场的战斗日志（<see cref="BattleLogDialog"/>）；它一直点得了，敌人出手播着的时候也点得了，点不点得开由接它的那一方判。
/// 「背包」在日志右边，打开轮到的那个人的背包（<see cref="BattleBagPanel"/>），只在战斗区域里有。
///
/// 技能栏是作者画的那一格，一格挨一格、不垫底：常态、鼠标指着、按下去（正在瞄准）、点不了各一整张，正在瞄准的那一格被指着时照旧是选中那一张。
/// 格子正中放图标，冷却中的图标压暗、上面写还要冷却几回合；名字不写在格子上，指着停一会儿时弹出来，跟游戏菜单的页签一个样子；
/// 停多久读项目设置里提示框那一项。敌人那一回合技能栏与它上方那一行都藏起来，不画敌人的技能（由接它的那一方判，<see cref="Show"/>）。
/// 日志、撤离、移动重置与结束回合是带字的按钮（全局主题里那一套，24 高），底边与技能栏对齐。
///
/// 左下角那个开关是作者画的三张（常态、悬停与焦点、按下）：点一下藏起每个人头顶的血条与蓝条，再点一下显示；藏着的时候它一直是按下去那一张。
/// 它上面不写字，指着停一会儿弹「隐藏」或「显示」那一句，跟技能格一样。藏不藏由接它的那一方记住（<see cref="BarsToggled"/>）。
/// 它右边的倍速按钮画着现在那一档，点一下换下一档，指着弹现在几倍、点了换成几倍；换成哪一档由接它的那一方定（<see cref="SpeedPressed"/>）。
/// 两样都一直点得了，敌人出手播着的时候也点得了。
///
/// 出手顺序是一队，只排这一轮还没动的人：最左边是轮到的人、他头上一个朝下的箭头，往右是这一轮接下来出手的；被接管的那一个脚下一个指针。
/// 一轮里队的宽不变、贴着左边排，动完一个后面的往左挪一格，轮到的人一直在同一个位置。谁在队里、宽几个人由接它的那一方照规则层给（<see cref="Show"/>）。
///
/// 状态那一行在技能栏上方，跟技能栏是同一个人：最左边写他还剩几点行动力，后面只画他挂着的状态，不画他是谁，挂多了末一格写「+N」
/// （<see cref="ShowStatuses"/>）；全部的与别人身上挂着什么，右键那个人看他的角色信息面板（<see cref="CharacterInfoDialog"/>）。
///
/// 左上角那一块是作者画的一整张（<c>hud/battle_info_panel</c>），原样摆：前面三个空格盖天气、白天黑夜与这一条委托的特性的图标，
/// 后面那一块羊皮纸写第几轮，几格在哪在 <see cref="BattleInfoPanelLayout"/>（<see cref="ShowInfo"/>）。三个图标格跟技能格一样，
/// 指着停一会儿弹它是什么。特性不画时（平常，讨伐那一间屋没有委托）换成第三个空格填上了的那一张（<c>hud/battle_info_panel_no_trait</c>），
/// 那一格什么都不放、不弹。
///
/// 战斗区域里（「完成标准」「撤离与退出」）：右上角一块羊皮纸（<c>kit/parchment</c>），写任务目标与清掉了几个，一直在；
/// 撤离那一格一直摆在右下那一组的头上，主角站到入口那一格、这一回合那一件还没用掉时才点得动，于是第一次打就看得出有这一下、要走到入口去。
/// 讨伐那一间屋没有这两样，整块藏起来。
///
/// 几块由代码照作者画的件拼：四个角各一块、技能栏居中。小头像、技能图标还没画时写名字的第一个字，
/// 与背包里没画的图标同一个写法（<see cref="IconPlaceholder"/>）。
///
/// 下面那三组各自挡鼠标：点在栏上、按钮上不会落到底下那一格，三组之间露出来的格子照旧点得到。按钮不拿焦点：这一份先做鼠标，
/// 键盘与手柄走格子光标另立一条（设计仓台账 UI-71）。
///
/// 按钮都是本节点自己建的子节点、跟着它一起释放，所以按下去的订阅随按钮走，不另解绑。本节点就绪之后会被界面根挪到常驻显示那一层，
/// 挪的时候离开再进一次树，在 _ExitTree 里解绑的话挪的那一下就解掉了（实测：无头跑一次，退出时引擎报解绑一个不存在的连接，
/// 就是挪的那一下已经解过）。
/// </remarks>
public sealed partial class BattleHud : Control, IPlacedUI
{
    // 技能栏每一格左上角写数字键的那一行迷你字叫什么：重建技能栏、换设备时照它找。
    private const string SlotKeyName = "Key";

    private readonly Dictionary<Control, string> _names = new();
    private UIArt _art = null!;

    // 技能栏的格子上写不写数字键：用手柄时不写，由 BattleStage 每帧给（ShowSlotKeys）。头一帧之前照键鼠写。
    private bool _slotKeysShown = true;
    private StyleBoxTexture _slotNormal = null!;
    private StyleBoxTexture _slotFocus = null!;
    private StyleBoxTexture _slotSelected = null!;
    private StyleBoxTexture _slotDisabled = null!;
    private Control _orderFrame = null!;
    private HBoxContainer _order = null!;
    private VBoxContainer _skillColumn = null!;
    private HBoxContainer _statusRow = null!;
    private Label _actionPoints = null!;
    private HBoxContainer _statuses = null!;
    private HBoxContainer _skills = null!;
    private Button _log = null!;
    private Button _bag = null!;
    private Button _withdraw = null!;
    private Button _resetMove = null!;
    private Button _endTurn = null!;
    private Button _barsToggle = null!;
    private Button _speedButton = null!;
    private PanelContainer _objective = null!;
    private Label _goal = null!;
    private Control _info = null!;
    private TextureRect _infoPicture = null!;
    private Texture2D _infoWithTrait = null!;
    private Texture2D _infoNoTrait = null!;
    private Control _weather = null!;
    private Control _dayPhase = null!;
    private Control _trait = null!;
    private ItemPicture? _weatherShown;
    private ItemPicture? _dayPhaseShown;
    private ItemPicture? _traitShown;
    private Label _round = null!;
    private PanelContainer _nameTag = null!;
    private Label _nameText = null!;
    private Godot.Timer _nameDelay = null!;
    private Control? _nameFor;

    /// <summary>素材资源。头像框、迷你记号、格子各态、借来的那几张图标与深色底从它取，缺了或缺格当场报错并一次列全。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>这两块挂在常驻显示那一层。</summary>
    public UILayer Layer => UILayer.Hud;

    /// <summary>点了技能栏上的第几个技能（从 0 数），照上一次 <see cref="Show"/> 给的先后。</summary>
    public event Action<int>? SkillPressed;

    /// <summary>技能栏第 <paramref name="index"/> 格（从 0 数）这会儿点不点得了：技能栏露着、有这一格、它没灰着。数字键照它，按了跟点一样。</summary>
    public bool CanPressSkill(int index) =>
        _skillColumn.Visible && index >= 0 && index < _skills.GetChildCount() && _skills.GetChild(index) is Button { Disabled: false };

    /// <summary>技能栏每一格左上角写不写数字键（<see cref="InputHints.ShowsSlotKeys"/>）。跟上一次一样就什么都不做，每帧给也不费事。</summary>
    public void ShowSlotKeys(bool shown)
    {
        if (shown == _slotKeysShown)
        {
            return;
        }

        _slotKeysShown = shown;
        foreach (var slot in _skills.GetChildren())
        {
            if (slot.GetNodeOrNull<MiniText>(SlotKeyName) is { } key)
            {
                key.Visible = shown;
            }
        }
    }

    /// <summary>
    /// 鼠标右键点了技能栏上的第几个技能（从 0 数）：要看它的说明（工作区根 desc/按键操作.md 的「讨伐时」）。这一回合放不了的也认，
    /// 说明照样看得了。
    /// </summary>
    public event Action<int>? SkillInfoRequested;

    /// <summary>点了日志。</summary>
    public event Action? LogPressed;

    /// <summary>点了「背包」：打开轮到的那个人的背包。点不点得了由 <see cref="BattleButtonsState.CanOpenBag"/> 定。</summary>
    public event Action? BagPressed;

    /// <summary>点了移动重置。</summary>
    public event Action? ResetMovePressed;

    /// <summary>点了结束回合。</summary>
    public event Action? EndTurnPressed;

    /// <summary>点了撤离。</summary>
    public event Action? WithdrawPressed;

    /// <summary>点了左下角那个开关：<c>true</c> 是要藏起头顶的条，<c>false</c> 是要显示。</summary>
    public event Action<bool>? BarsToggled;

    /// <summary>点了倍速按钮：要换下一档。换成哪一档、记不记住由接它的那一方定，再调 <see cref="ShowSpeed"/>。</summary>
    public event Action? SpeedPressed;

    public override void _Ready()
    {
        _art = UIArtGuard.Require(Art, $"{nameof(BattleHud)}（节点 {Name}）");
        MouseFilter = MouseFilterEnum.Ignore;

        // 上面正中：出手顺序那一队。外面一层照这一轮的人数定宽、横着居中，队贴着它的左边排：动完一个，后面的往左挪一格，
        // 轮到的人一直在同一个位置。宽在 Show 里设。
        _orderFrame = new Control { Name = "TurnOrderFrame", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_orderFrame);
        _orderFrame.AnchorLeft = 0.5f;
        _orderFrame.AnchorRight = 0.5f;
        _orderFrame.OffsetTop = UIMetrics.SafeMargin;
        _orderFrame.OffsetBottom = UIMetrics.SafeMargin + BattleScreenLayout.TurnOrderHeight;
        _order = new HBoxContainer { Name = "TurnOrder", MouseFilter = MouseFilterEnum.Ignore };
        _order.AddThemeConstantOverride("separation", BattleScreenLayout.TurnOrderGap);
        _orderFrame.AddChild(_order);
        _order.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _slotNormal = SlotBox(_art.HudSlotNormal, "hud/slot_normal");
        _slotFocus = SlotBox(_art.HudSlotFocus, "hud/slot_focus");
        _slotSelected = SlotBox(_art.HudSlotSelected, "hud/slot_selected");
        _slotDisabled = SlotBox(_art.HudSlotDisabled, "hud/slot_disabled");

        // 左下角：藏起头顶的条那个开关、倍速按钮，后面是日志。几样都是看的，不是打的，跟右下角那几个分在两头。
        var views = new HBoxContainer { Name = "Views", MouseFilter = MouseFilterEnum.Stop };
        views.AddThemeConstantOverride("separation", BattleScreenLayout.ButtonGap);
        AddChild(views);
        Pin(views, LayoutPreset.BottomLeft, GrowDirection.End, GrowDirection.Begin);
        _barsToggle = BarsToggle();
        views.AddChild(_barsToggle);
        _speedButton = SpeedButton();
        views.AddChild(_speedButton);
        _log = TextButton("Log");
        _log.Pressed += OnLogPressed;
        views.AddChild(_log);
        _bag = TextButton("Bag");
        _bag.Pressed += () => BagPressed?.Invoke();
        views.AddChild(_bag);

        // 下面正中：技能那一列，状态那一行在上，技能栏在下。整列挡鼠标，状态那一行的高度也算，点不到底下那一格。
        var column = new VBoxContainer { Name = "SkillColumn", MouseFilter = MouseFilterEnum.Stop };
        column.AddThemeConstantOverride("separation", BattleScreenLayout.StatusLineGap);
        AddChild(column);
        Pin(column, LayoutPreset.CenterBottom, GrowDirection.Both, GrowDirection.Begin);
        _skillColumn = column;

        // 状态那一行只占一个小图标那么高、不占宽：状态多了往右伸出去，不撑宽技能那一列，技能栏不跟着挪。
        // 最左边写还剩几点行动力，宽照字走；状态排在它后面，中间空一个组内间距，没挂状态时那一组藏起来、不留这一道空。
        var statusLine = new Control
        {
            Name = "StatusLine",
            CustomMinimumSize = new Vector2(0, UIMetrics.IconSmall),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(statusLine);
        _statusRow = new HBoxContainer { Name = "Row", MouseFilter = MouseFilterEnum.Ignore };
        _statusRow.AddThemeConstantOverride("separation", BattleScreenLayout.StatusGap);
        statusLine.AddChild(_statusRow);
        _actionPoints = new Label
        {
            Name = "ActionPoints",
            CustomMinimumSize = new Vector2(0, UIMetrics.IconSmall),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _statusRow.AddChild(_actionPoints);
        _statuses = new HBoxContainer { Name = "Statuses", MouseFilter = MouseFilterEnum.Ignore };
        _statuses.AddThemeConstantOverride("separation", BattleScreenLayout.StatusGap);
        _statusRow.AddChild(_statuses);

        _skills = new HBoxContainer { Name = "Skills", MouseFilter = MouseFilterEnum.Ignore };
        _skills.AddThemeConstantOverride("separation", 0);
        column.AddChild(_skills);

        // 右下角：撤离摆在那一组的头上，结束回合在最右边：结束回合在两种讨伐里都落在最右边，不跟着跳。
        var actions = new HBoxContainer { Name = "Actions", MouseFilter = MouseFilterEnum.Stop };
        actions.AddThemeConstantOverride("separation", BattleScreenLayout.ButtonGap);
        AddChild(actions);
        Pin(actions, LayoutPreset.BottomRight, GrowDirection.Begin, GrowDirection.Begin);
        _withdraw = TextButton("Withdraw");
        _withdraw.Visible = false;
        _withdraw.Pressed += OnWithdrawPressed;
        actions.AddChild(_withdraw);
        _resetMove = TextButton("ResetMove");
        _resetMove.Pressed += OnResetMovePressed;
        actions.AddChild(_resetMove);
        _endTurn = TextButton("EndTurn");
        _endTurn.Pressed += OnEndTurnPressed;
        actions.AddChild(_endTurn);

        // 左上角：作者画的那一整张，原样摆；三个空格里盖天气、白天黑夜与委托特性的图标，羊皮纸那一块写第几轮。
        // 外面套一层容器：贴角照这一块的最小尺寸摆，根是普通控件时整块跑到屏外（与 DayPanelHud 同一个理由）。
        // 整块搭好了再挂进树：字锚在那一格上，进树之前只设锚点，理由同 PlaceInside。
        var info = new MarginContainer
        {
            Name = "Info",
            CustomMinimumSize = new Vector2(BattleInfoPanelLayout.Width, BattleInfoPanelLayout.Height),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        // 两张一样大、格子在同一处，只差第三个空格；先摆不画特性的那一张，给了特性再换（ShowInfo）。
        _infoWithTrait = HudPlace.Piece(_art.HudBattleInfoPanel, "hud/battle_info_panel");
        _infoNoTrait = HudPlace.Piece(_art.HudBattleInfoPanelNoTrait, "hud/battle_info_panel_no_trait");
        var panel = HudPlace.Picture(_infoNoTrait, "hud/battle_info_panel_no_trait");
        info.AddChild(panel);
        _info = info;
        _infoPicture = panel;
        _weather = IconCell(panel, "Weather", BattleInfoPanelLayout.Weather);
        _dayPhase = IconCell(panel, "DayPhase", BattleInfoPanelLayout.DayPhase);
        _trait = IconCell(panel, "Trait", BattleInfoPanelLayout.Trait);
        _round = new Label
        {
            Name = "Text",
            ThemeTypeVariation = PixelTheme.PaperLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        Cell(panel, "Round", BattleInfoPanelLayout.Round).AddChild(_round);
        _round.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(info);
        Pin(info, LayoutPreset.TopLeft, GrowDirection.End, GrowDirection.End);

        // 右上角：一块羊皮纸写任务目标，放不下一行就折成两行。讨伐那一间屋没有委托，整块藏起来。
        _objective = new PanelContainer { Name = "Objective", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _objective.AddThemeStyleboxOverride(
            "panel", ParchmentBox.From(_art.KitParchment, BattleScreenLayout.ObjectivePadding, BattleScreenLayout.ObjectivePadding));
        AddChild(_objective);
        Pin(_objective, LayoutPreset.TopRight, GrowDirection.Begin, GrowDirection.End);
        _goal = ObjectiveLine("Goal");
        _goal.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _objective.AddChild(_goal);

        // 名字的小窗加在最后，画在格子上面；它不接鼠标，指针移到它身上也不算离开那一格。
        _nameTag = new PanelContainer
        {
            Name = "NameTag",
            ThemeTypeVariation = PixelTheme.GameMenuTabName,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _nameText = new Label { Name = "Text", ThemeTypeVariation = PixelTheme.PopupLabel, MouseFilter = MouseFilterEnum.Ignore };
        _nameTag.AddChild(_nameText);
        AddChild(_nameTag);

        _nameDelay = new Godot.Timer { Name = "NameDelay", OneShot = true, WaitTime = NameDelaySeconds() };
        _nameDelay.Timeout += ShowName;
        AddChild(_nameDelay);
    }

    /// <summary>格子的一态：作者画的那一张原尺寸铺满那一格，不留内容边距。</summary>
    private static StyleBoxTexture SlotBox(Texture2D? texture, string piece) =>
        new() { Texture = HudPlace.Piece(texture, piece) };

    /// <summary>
    /// 把一块钉在屏幕的一个角或下边正中，离屏幕边一个安全边距；它多大照它自己的最小尺寸，往 <paramref name="horizontal"/>、
    /// <paramref name="vertical"/> 那两个方向长，钉住的那条边不动。
    /// </summary>
    private static void Pin(Control block, LayoutPreset corner, GrowDirection horizontal, GrowDirection vertical)
    {
        block.SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, UIMetrics.SafeMargin);
        block.GrowHorizontal = horizontal;
        block.GrowVertical = vertical;
    }

    /// <summary>
    /// 右上角那块羊皮纸里的一行字：浅底上的正文色，<see cref="BattleScreenLayout.ObjectiveTextWidth"/> 那么宽，折行时一行一个字高、行与行之间不另空，
    /// 照 <see cref="BattleScreenLayout.ObjectiveSize"/> 算的那么高。
    /// </summary>
    private static Label ObjectiveLine(string name)
    {
        var label = new Label
        {
            Name = name,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            CustomMinimumSize = new Vector2(BattleScreenLayout.ObjectiveTextWidth, UIMetrics.LineHeight),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeConstantOverride("line_spacing", 0);
        return label;
    }

    /// <summary>
    /// 作者画的那一张上盖图标的一格：跟技能格一样，指着停一会儿弹它是什么（<see cref="ShowInfo"/> 给那一句）。这一格挡鼠标，
    /// 点在上面落不到底下那一格。
    /// </summary>
    private Control IconCell(Control panel, string name, HudRect rect)
    {
        var cell = Cell(panel, name, rect);
        cell.MouseFilter = MouseFilterEnum.Stop;
        cell.MouseEntered += () => ArmName(cell);
        cell.MouseExited += () => DisarmName(cell);
        return cell;
    }

    /// <summary>作者画的那一张上的一格：一个不画东西的方块，摆在那一格上。方块不是字，进树之前给它位置与大小不会被撑大。</summary>
    private static Control Cell(Control panel, string name, HudRect rect)
    {
        var cell = new Control
        {
            Name = name,
            Position = new Vector2(rect.X, rect.Y),
            Size = new Vector2(rect.Width, rect.Height),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        panel.AddChild(cell);
        return cell;
    }

    /// <summary>
    /// 左下角那个开关：作者画的三张，常态、悬停与焦点、按下；按下去（头顶的条藏着）的时候，被指着照旧是按下那一张。
    /// 上面不写字，名字在指着停一会儿时弹出来，跟技能格一样。
    /// </summary>
    private Button BarsToggle()
    {
        var button = NewButton("BarsToggle");
        button.ToggleMode = true;
        button.CustomMinimumSize = Vector2.One * BattleScreenLayout.ToggleSide;
        button.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var pressed = SlotBox(_art.HudBarsTogglePressed, "hud/bars_toggle_pressed");
        button.AddThemeStyleboxOverride("normal", SlotBox(_art.HudBarsToggleNormal, "hud/bars_toggle_normal"));
        button.AddThemeStyleboxOverride("hover", SlotBox(_art.HudBarsToggleFocus, "hud/bars_toggle_focus"));
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.MouseEntered += () => ArmName(button);
        button.MouseExited += () => DisarmName(button);
        button.ButtonDown += HideName;
        button.Toggled += hidden => BarsToggled?.Invoke(hidden);
        return button;
    }

    /// <summary>
    /// 开关右边的倍速按钮：画着现在那一档（作者画的三档，每档常态、悬停与焦点、按下三张，<see cref="ShowSpeed"/> 换），点一下换下一档。
    /// 上面不写字，名字在指着停一会儿时弹出来，跟那个开关一样。
    /// </summary>
    private Button SpeedButton()
    {
        var button = NewButton("Speed");
        button.CustomMinimumSize = Vector2.One * BattleScreenLayout.SpeedSide;
        button.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        button.MouseEntered += () => ArmName(button);
        button.MouseExited += () => DisarmName(button);
        button.ButtonDown += HideName;
        button.Pressed += () => SpeedPressed?.Invoke();
        return button;
    }

    /// <summary>那一档的三张：常态、悬停与焦点、按下。缺了当场报错，说清缺哪一张。</summary>
    private (StyleBoxTexture Normal, StyleBoxTexture Focus, StyleBoxTexture Pressed) SpeedBoxes(BattleSpeed speed) => speed switch
    {
        BattleSpeed.Normal => (
            SlotBox(_art.HudSpeed1Normal, "hud/speed1_normal"),
            SlotBox(_art.HudSpeed1Focus, "hud/speed1_focus"),
            SlotBox(_art.HudSpeed1Pressed, "hud/speed1_pressed")),
        BattleSpeed.Double => (
            SlotBox(_art.HudSpeed2Normal, "hud/speed2_normal"),
            SlotBox(_art.HudSpeed2Focus, "hud/speed2_focus"),
            SlotBox(_art.HudSpeed2Pressed, "hud/speed2_pressed")),
        BattleSpeed.Triple => (
            SlotBox(_art.HudSpeed3Normal, "hud/speed3_normal"),
            SlotBox(_art.HudSpeed3Focus, "hud/speed3_focus"),
            SlotBox(_art.HudSpeed3Pressed, "hud/speed3_pressed")),
        _ => throw new ArgumentOutOfRangeException(nameof(speed), speed, "没有这一档倍速"),
    };

    /// <summary>
    /// 左下角那个开关换成这一份：藏着就是按下去那一张；指着停一会儿弹的那一句写点了会怎样。只换样子，不发 <see cref="BarsToggled"/>。
    /// </summary>
    /// <param name="hidden">头顶的条现在藏着。</param>
    /// <param name="name">指着它弹的那一句：藏着时是「显示」那一句，显示着时是「藏起」那一句。</param>
    public void ShowBarsToggle(bool hidden, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _barsToggle.SetPressedNoSignal(hidden);
        _names[_barsToggle] = name;
    }

    /// <summary>倍速按钮换成这一档的那三张，指着弹的那一句换成 <paramref name="hint"/>（写现在几倍、点了换成几倍）。</summary>
    public void ShowSpeed(BattleSpeed speed, string hint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hint);
        var (normal, focus, pressed) = SpeedBoxes(speed);
        _speedButton.AddThemeStyleboxOverride("normal", normal);
        _speedButton.AddThemeStyleboxOverride("hover", focus);
        _speedButton.AddThemeStyleboxOverride("pressed", pressed);
        _speedButton.AddThemeStyleboxOverride("hover_pressed", pressed);
        _names[_speedButton] = hint;
    }

    /// <summary>
    /// 左上角那一块：空格里盖这一场的天气、白天黑夜与委托特性的图标（还没画的写名字的第一个字），指着停一会儿弹各自那一句；
    /// 羊皮纸那一块写第几轮。
    /// </summary>
    /// <param name="weather">天气那一格。</param>
    /// <param name="dayPhase">白天黑夜那一格。</param>
    /// <param name="trait">
    /// 委托特性那一格；不画特性时（平常，讨伐那一间屋没有委托）给 <c>null</c>，整块换成第三个空格填上了的那一张，那一格不放、不弹。
    /// </param>
    /// <param name="round">第几轮那一句。</param>
    public void ShowInfo(InfoPanelIcon weather, InfoPanelIcon dayPhase, InfoPanelIcon? trait, string round)
    {
        ArgumentNullException.ThrowIfNull(weather);
        ArgumentNullException.ThrowIfNull(dayPhase);
        ArgumentException.ThrowIfNullOrWhiteSpace(round);
        _infoPicture.Texture = trait is null ? _infoNoTrait : _infoWithTrait;

        // 空格是透明的，没画的那个字压在底下的画面上，取 HUD 的浅色正文，与状态那一行一样。一场里这几样不变，换了才重摆。
        _weatherShown = ShowIcon(_weather, weather, _weatherShown, "天气图标");
        _dayPhaseShown = ShowIcon(_dayPhase, dayPhase, _dayPhaseShown, "白天黑夜图标");
        _traitShown = ShowIcon(_trait, trait, _traitShown, "委托特性图标");
        _round.Text = round;
    }

    /// <summary>一个图标格换成这一份：图变了才重摆，指着弹的那一句跟着换；给 <c>null</c> 就清空、不弹。交回现在画着的那一张。</summary>
    private ItemPicture? ShowIcon(Control cell, InfoPanelIcon? icon, ItemPicture? shown, string what)
    {
        if (icon is null)
        {
            Clear(cell);
            _names.Remove(cell);
            if (_nameFor == cell)
            {
                HideName();
            }

            return null;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(icon.Name, nameof(icon));
        _names[cell] = icon.Name;
        if (icon.Picture != shown)
        {
            Clear(cell);
            PlaceInside(cell, icon.Picture, what, 0, placeholderStyle: null);
        }

        return icon.Picture;
    }

    /// <summary>
    /// 换成这一份：出手顺序照给的先后从左往右排，技能栏照给的先后排，按钮那几格叫什么、点不点得了；
    /// 战斗区域里再给右上角那一句与撤离那一格，讨伐那一间屋给 <c>null</c>，那两样藏起来。
    /// </summary>
    /// <param name="order">出手顺序那一队，最左边是轮到的人。</param>
    /// <param name="orderSlots">那一队这一轮占几个人那么宽（<see cref="BattleScreenLayout.TurnOrderSlots"/>），不少于给的人数。</param>
    /// <param name="skills">技能栏上的技能；敌人那一回合给 <c>null</c>，技能栏连同它上方那一行状态一起藏起来。</param>
    /// <param name="buttons">按钮那几格。</param>
    /// <param name="objective">战斗区域里右上角那一句与撤离那一格；讨伐那一间屋是 <c>null</c>。</param>
    public void Show(
        IReadOnlyList<TurnOrderEntry> order,
        int orderSlots,
        IReadOnlyList<SkillButtonState>? skills,
        BattleButtonsState buttons,
        BattleObjectiveState? objective)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(buttons);
        if (orderSlots < Math.Max(1, order.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(orderSlots), orderSlots, $"出手顺序那一队有 {order.Count} 个人，宽却只给了 {orderSlots} 个人的");
        }

        // 宽一律是偶数（36 × 人数 − 4），左右各一半，不落半个像素。
        var orderWidth = BattleScreenLayout.TurnOrderWidth(orderSlots);
        _orderFrame.OffsetLeft = -orderWidth / 2;
        _orderFrame.OffsetRight = orderWidth / 2;

        // 技能那几格要重建，指着的那一格没了，名字跟着收；按钮那几格照旧在，名字照旧弹。
        if (_nameFor is { } pointed && pointed.GetParent() == _skills)
        {
            HideName();
        }

        Clear(_order);
        foreach (var entry in order)
        {
            _order.AddChild(Portrait(entry));
        }

        foreach (var old in _skills.GetChildren().OfType<Button>())
        {
            _names.Remove(old);
        }

        Clear(_skills);
        _skillColumn.Visible = skills is not null;
        for (var i = 0; i < (skills?.Count ?? 0); i++)
        {
            _skills.AddChild(SkillSlot(i, skills![i]));
        }

        _log.Text = buttons.LogName;
        _bag.Visible = buttons.BagName is not null;
        _bag.Text = buttons.BagName ?? "";
        _bag.Disabled = !buttons.CanOpenBag;
        _resetMove.Text = buttons.ResetMoveName;
        _resetMove.Disabled = !buttons.CanResetMove;
        _endTurn.Text = buttons.EndTurnName;
        _endTurn.Disabled = !buttons.CanEndTurn;

        _objective.Visible = objective is not null;
        _withdraw.Visible = objective is not null;
        if (objective is { } shown)
        {
            _goal.Text = shown.Goal;
            _withdraw.Text = shown.WithdrawText;
            _withdraw.Disabled = !shown.CanWithdraw;
        }
    }

    /// <summary>
    /// 技能栏上方那一行换成轮到的那个人的：最左边写他还剩几点行动力，后面照给的先后画他挂着的状态，不画他是谁；挂多了，末一格写「+N」，
    /// 全部的只在角色信息面板上看（画几个、写不写由 <see cref="BattleScreenLayout.StatusLineSplit"/> 定）。没挂状态时只有行动力那一句。
    /// </summary>
    /// <param name="actionPoints">行动力那一句，例如「行动力 3/5」。</param>
    /// <param name="statuses">要画的那几个状态，每一样一张图或一个字。</param>
    /// <param name="more">末一格写的那一句；没挂多是 <c>null</c>，那一格不出来。</param>
    public void ShowStatuses(string actionPoints, IReadOnlyList<ItemPicture> statuses, string? more)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        var most = more is null ? BattleScreenLayout.MaxStatusesShown : BattleScreenLayout.MaxStatusesShown - 1;
        if (statuses.Count > most)
        {
            throw new ArgumentException($"状态那一行最多画 {most} 个图标，给了 {statuses.Count} 个", nameof(statuses));
        }

        Clear(_statuses);
        foreach (var status in statuses)
        {
            _statuses.AddChild(SmallPicture(status, "状态小图标"));
        }

        if (more is not null)
        {
            _statuses.AddChild(MoreCell(more));
        }

        _statuses.Visible = statuses.Count > 0 || more is not null;
        ShowActionPoints(actionPoints);
    }

    /// <summary>
    /// 只换行动力那一句，状态照旧：没人操作的那个人一步一步播的时候用，播完一步写到那一步做完还剩几点
    /// （规则层这时候已经算完了整个回合，规则层 <c>AiStep.ActionPointsLeft</c>）。
    /// </summary>
    /// <param name="actionPoints">行动力那一句，例如「行动力 3/5」。</param>
    public void ShowActionPoints(string actionPoints)
    {
        ArgumentException.ThrowIfNullOrEmpty(actionPoints);
        _actionPoints.Text = actionPoints;
        _statuses.ResetSize();
        _statusRow.ResetSize();
    }

    /// <summary>
    /// 技能栏上的一格：常态、鼠标指着、正在瞄准、这一回合放不了各一整张；正在瞄准的那一格被指着时照旧是选中那一张。
    /// 图标放在格子正中那一块（<see cref="UIMetrics.BarCellInset"/> 起、一个小图标那么大），还没画的写名字的第一个字；
    /// 冷却中的图标照画、压暗到 <see cref="HudPalette.CooldownBrightness"/>，上面正中写还要冷却几回合。
    /// </summary>
    private Button SkillSlot(int index, SkillButtonState state)
    {
        if (state.CooldownLeft < 0 || (state.CooldownLeft > 0 && state.Enabled))
        {
            throw new ArgumentOutOfRangeException(
                nameof(state), $"技能「{state.Name}」还要冷却 {state.CooldownLeft} 回合，点不点得了却给了 {state.Enabled}");
        }

        var button = Slot($"Skill{index}");
        button.ToggleMode = true;
        button.ButtonPressed = state.Aiming;
        button.Disabled = !state.Enabled;
        _names[button] = state.Name;

        // 格子中间是空的，没画的那个字与冷却的回合数压在底下的画面上，取 HUD 的浅色正文，与随身栏一样。
        var picture = PlaceInside(button, state.Picture, "技能图标", UIMetrics.BarCellInset, placeholderStyle: null);
        if (state.CooldownLeft > 0)
        {
            // 图标乘一个暗的灰，颜色照旧、只是暗下去；回合数后加，画在图标上面。
            picture.Modulate = new Color(HudPalette.CooldownBrightness, HudPalette.CooldownBrightness, HudPalette.CooldownBrightness);
            PlaceText(
                button, "Cooldown", state.CooldownLeft.ToString(CultureInfo.InvariantCulture), UIMetrics.BarCellInset, style: null);
        }

        // 左上角写这一格的数字键，与随身栏同一个写法；用手柄时不写（ShowSlotKeys），一页以外的那几格没有键、不写。
        if (InputHints.SlotKeyLabel(InputActions.SkillSlots, index) is { } key)
        {
            var label = new MiniText(_art, MiniText.Corner.TopLeft) { Name = SlotKeyName, Text = key, Visible = _slotKeysShown };
            button.AddChild(label);
            label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, HudLayout.BarCellCornerInset);
        }

        button.Pressed += () => SkillPressed?.Invoke(index);

        // 按钮只认左键（引擎默认的那一键），右键另接：不可用的按钮照样发 gui_input，于是这一回合放不了的技能也看得了说明。
        button.GuiInput += input => OnSkillButtonInput(index, button, input);
        return button;
    }

    /// <summary>日志、撤离、移动重置、结束回合那几个按钮之一：带字的按钮，用全局主题里那一套（<see cref="ButtonLayout"/>），底边与技能栏对齐。</summary>
    private static Button TextButton(string name)
    {
        var button = NewButton(name);
        button.CustomMinimumSize = new Vector2(0, ButtonLayout.Height);
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        return button;
    }

    /// <summary>
    /// 一格：作者画的那一格各态挂上去，一格那么大；指着停一会儿弹它的名字，按下去就收。
    /// </summary>
    private Button Slot(string name)
    {
        var button = NewButton(name);
        button.CustomMinimumSize = Vector2.One * UIMetrics.BarCell;
        button.AddThemeStyleboxOverride("normal", _slotNormal);
        button.AddThemeStyleboxOverride("hover", _slotFocus);
        button.AddThemeStyleboxOverride("pressed", _slotSelected);
        button.AddThemeStyleboxOverride("hover_pressed", _slotSelected);
        button.AddThemeStyleboxOverride("disabled", _slotDisabled);
        button.MouseEntered += () => ArmName(button);
        button.MouseExited += () => DisarmName(button);
        button.ButtonDown += HideName;
        return button;
    }

    /// <summary>出手顺序里的一个人：上面一个记号的位置（轮到他时画朝下的箭头），中间头像框，下面一个记号的位置（被接管时画那个指针）。</summary>
    /// <remarks>记号不画时也留着那一格，于是一排头像的高低不跟着跳。</remarks>
    private Control Portrait(TurnOrderEntry entry)
    {
        var column = new VBoxContainer { Name = "Entry", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        column.AddChild(Marker(entry.Current ? _art.KitMiniDown : null, "kit/mini_down"));

        var frame = new Control
        {
            Name = "Frame",
            CustomMinimumSize = Vector2.One * HudLayout.PortraitSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddChild(HudPlace.Picture(_art.HudPortraitFrame?.Texture, "hud/portrait_frame"));

        // 头像框中间是浅色的底，没画的那个字取浅底上的正文色（ContrastTests 那张表里有这一对）。
        PlaceInside(frame, entry.Picture, "小头像", HudLayout.PortraitInset, PixelTheme.PaperLabel);

        column.AddChild(frame);
        column.AddChild(Marker(entry.TakenOver ? _art.KitMiniCursor : null, "kit/mini_cursor"));
        return column;
    }

    /// <summary>状态那一行里的一样：一个小图标那么大，画了的原样画，没画的写那个字。字压在底下的画面上，取 HUD 的浅色正文。</summary>
    private static Control SmallPicture(ItemPicture picture, string what)
    {
        var box = new Control
        {
            Name = "Picture",
            CustomMinimumSize = Vector2.One * UIMetrics.IconSmall,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        PlaceInside(box, picture, what, 0, placeholderStyle: null);
        return box;
    }

    /// <summary>状态那一行挂多了，末一格写「+N」：一个小图标那么高、<see cref="BattleScreenLayout.StatusMoreWidth"/> 宽，字居中，取 HUD 的浅色正文。</summary>
    /// <remarks>字锚在那一格上，不设 Position 与 Size，理由同 <see cref="PlaceInside"/>。</remarks>
    private static Control MoreCell(string text)
    {
        var box = new Control
        {
            Name = "More",
            CustomMinimumSize = new Vector2(BattleScreenLayout.StatusMoreWidth, UIMetrics.IconSmall),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var label = new Label
        {
            Name = "Text",
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        box.AddChild(label);
        label.SetAnchorsPreset(LayoutPreset.FullRect);
        return box;
    }

    /// <summary>
    /// 在 <paramref name="box"/> 里四周各让 <paramref name="inset"/> 的那一块放图：画了的原尺寸放进去，还没画的写名字的第一个字、居中。
    /// </summary>
    /// <param name="box">那一格或那个框。</param>
    /// <param name="picture">画什么。</param>
    /// <param name="what">图是哪一种，取不到时报错用。</param>
    /// <param name="inset">那一块离四边多远。</param>
    /// <param name="placeholderStyle">那个字用主题里哪一种字（类型变体名）；给 <c>null</c> 用 HUD 的浅色正文。</param>
    /// <remarks>
    /// 图与字都锚在那一块上，不给字设 Position 与 Size。字还没进树时引擎照默认主题的 16 号字算它的最小尺寸，设下去的 16×16
    /// 被撑成 16×23 并留在偏移里，进树换成 12 号字也缩不回来，那个字就往下偏 3 像素（实测）。随身栏也是锚上去的。
    /// </remarks>
    /// <returns>图或字挂在上面的那一块：要压暗就设它的 Modulate，图与字一起暗。</returns>
    private static Control PlaceInside(Control box, ItemPicture picture, string what, int inset, string? placeholderStyle) =>
        picture.Texture is { } texture
            ? Attach(box, inset, HudPlace.Picture(texture, what))
            : PlaceText(box, "Placeholder", picture.Placeholder!, inset, placeholderStyle);

    /// <summary>在 <paramref name="box"/> 里四周各让 <paramref name="inset"/> 的那一块正中写一串字，锚法同 <see cref="PlaceInside"/>。</summary>
    /// <param name="box">那一格或那个框。</param>
    /// <param name="name">那一行字的节点名。</param>
    /// <param name="text">写什么。</param>
    /// <param name="inset">那一块离四边多远。</param>
    /// <param name="style">用主题里哪一种字（类型变体名）；给 <c>null</c> 用 HUD 的浅色正文。</param>
    /// <returns>字挂在上面的那一块。</returns>
    private static Control PlaceText(Control box, string name, string text, int inset, string? style)
    {
        var label = new Label
        {
            Name = name,
            Text = text,
            ThemeTypeVariation = style ?? "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        return Attach(box, inset, label);
    }

    /// <summary>
    /// 一块空控件先挂上那一样、字锚满它，再铺进 <paramref name="box"/>、四周各让 <paramref name="inset"/>。
    /// 先挂后铺：<paramref name="box"/> 已经在树里时，对进了树的字调设锚点那一下会保住它原来那个 0×0 的矩形（实测：左上角写第几轮那一格一个字都不露）。
    /// </summary>
    private static Control Attach(Control box, int inset, Control content)
    {
        var inner = new Control { Name = "Inner", MouseFilter = MouseFilterEnum.Ignore };
        inner.AddChild(content);
        if (content is Label)
        {
            content.SetAnchorsPreset(LayoutPreset.FullRect);
        }

        box.AddChild(inner);
        inner.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, inset);
        return inner;
    }

    /// <summary>一个迷你记号那么大的一格，画这一张；不画时空着。</summary>
    private static Control Marker(Texture2D? texture, string piece)
    {
        var slot = new CenterContainer
        {
            Name = "Marker",
            CustomMinimumSize = new Vector2(HudLayout.PortraitSize, UIMetrics.Mini),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (texture is not null)
        {
            slot.AddChild(HudPlace.Picture(texture, piece));
        }

        return slot;
    }

    private static Button NewButton(string name)
    {
        var button = new Button { Name = name, FocusMode = FocusModeEnum.None, ActionMode = BaseButton.ActionModeEnum.Release };
        CursorSkin.ApplyButtonShape(button);
        return button;
    }

    private static void Clear(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>鼠标停到一格上：先把名字换好，计时，停满了再弹（<see cref="ShowName"/>）。这一格没有名字就不弹。</summary>
    private void ArmName(Control cell)
    {
        if (!_names.TryGetValue(cell, out var name))
        {
            return;
        }

        _nameFor = cell;
        _nameText.Text = name;
        _nameTag.Visible = false;
        _nameDelay.Start();
    }

    /// <summary>鼠标离开一格。只收它自己那一份。</summary>
    private void DisarmName(Control cell)
    {
        if (_nameFor == cell)
        {
            HideName();
        }
    }

    private void HideName()
    {
        _nameDelay.Stop();
        _nameTag.Visible = false;
        _nameFor = null;
    }

    /// <summary>
    /// 停满了：小窗贴在那一格上面，左边与它对齐；放不下就往左挪，不出屏幕的安全边距。
    /// 左上角那一块的几格上面放不下，贴在那一整块下面，不压它的边框。
    /// </summary>
    private void ShowName()
    {
        if (_nameFor is not { } cell || !IsInstanceValid(cell) || !cell.IsVisibleInTree())
        {
            return;
        }

        _nameTag.Visible = true;
        _nameTag.ResetSize();
        var at = cell.GlobalPosition - GlobalPosition;
        var right = GetViewportRect().Size.X - UIMetrics.SafeMargin - _nameTag.Size.X;
        var x = Math.Max(UIMetrics.SafeMargin, Math.Min(at.X, right));
        var y = _info.IsAncestorOf(cell)
            ? _info.GetGlobalRect().End.Y - GlobalPosition.Y + UIMetrics.ItemGap
            : at.Y - _nameTag.Size.Y - UIMetrics.ItemGap;
        _nameTag.Position = new Vector2(x, y);
    }

    /// <summary>停多久才弹：读项目设置里提示框那一项（<c>gui/timers/tooltip_delay_sec</c>），与游戏菜单的页签一样长。</summary>
    private static double NameDelaySeconds() =>
        ProjectSettings.GetSetting("gui/timers/tooltip_delay_sec").AsDouble();

    /// <summary>右键按下去就要说明；那一下吃掉，落不到栏下面去。</summary>
    private void OnSkillButtonInput(int index, Button button, InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            button.AcceptEvent();
            HideName();
            SkillInfoRequested?.Invoke(index);
        }
    }

    private void OnLogPressed() => LogPressed?.Invoke();

    private void OnResetMovePressed() => ResetMovePressed?.Invoke();

    private void OnEndTurnPressed() => EndTurnPressed?.Invoke();

    private void OnWithdrawPressed() => WithdrawPressed?.Invoke();
}
