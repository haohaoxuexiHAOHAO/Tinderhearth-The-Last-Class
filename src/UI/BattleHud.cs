using System.Globalization;
using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>出手顺序那一排里的一个人：画什么、是不是轮到他、是不是被接管了。</summary>
/// <param name="Picture">他的小头像，或者还没画时写的那一个字。</param>
/// <param name="Current">现在轮到他。</param>
/// <param name="TakenOver">他这一轮被接管了，轮到他时由玩家操作。</param>
public sealed record TurnOrderEntry(ItemPicture Picture, bool Current, bool TakenOver);

/// <summary>技能栏上的一个技能：画什么、叫什么、点不点得了、是不是正在瞄准。</summary>
/// <param name="Picture">这个技能的图标，或者还没画时写的那一个字。</param>
/// <param name="Name">它的名字：指着那一格停一会儿弹出来。</param>
/// <param name="Enabled">点得了：轮到玩家操作的人、没在冷却、MP 够付、占回合的话那一件还没用掉。几种放不了的都是同一个样子。</param>
/// <param name="Aiming">正在瞄准这个技能：那一格换成选中那一张。按 Esc（手柄是右面键）取消，再点一次照旧瞄着。</param>
public sealed record SkillButtonState(ItemPicture Picture, string Name, bool Enabled, bool Aiming);

/// <summary>技能栏两边那几格按钮：各叫什么（指着停一会儿弹出来），移动重置与结束回合点不点得了。</summary>
/// <param name="LogName">日志那一格的名字。它一直点得了。</param>
/// <param name="ResetMoveName">移动重置那一格的名字。</param>
/// <param name="CanResetMove">移动重置点得了：轮到玩家操作的人这一回合走过、还没用过技能。</param>
/// <param name="EndTurnName">结束回合那一格的名字。</param>
/// <param name="CanEndTurn">结束回合点得了：轮到玩家操作的人。</param>
public sealed record BattleButtonsState(string LogName, string ResetMoveName, bool CanResetMove, string EndTurnName, bool CanEndTurn);

/// <summary>战斗区域里多出来的那两样：左上角要清的目标还剩几个，技能栏右边那一组里撤离那一格点不点得了、叫什么。</summary>
/// <param name="TargetsLeft">要清的目标还剩几个。</param>
/// <param name="CanWithdraw">撤离点得了：轮到玩家操作主角、他站在入口那一格、这一回合那一件还没用掉。</param>
/// <param name="WithdrawText">撤离那一格的名字。</param>
public sealed record BattleObjectiveState(int TargetsLeft, bool CanWithdraw, string WithdrawText);

/// <summary>
/// 讨伐时屏上一直在的那几块：上面一排出手顺序的小头像；下面一排格子：日志、技能栏、撤离、移动重置与结束回合，
/// 技能栏上方一行写一个人身上的状态；战斗区域里另有左上角目标还剩几个。怎么排、多大在 <see cref="BattleScreenLayout"/>。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/战斗规则.md 的「画面上一直显示的」与「技能栏与操作」：出手顺序标出现在轮到谁；技能栏在屏幕下方一行，
/// 放着现在操作的人会的技能，技能格不绑键，左键点，右键看说明（说明框归 <see cref="SkillInfoDialog"/>）。被接管的那一个在出手顺序里另标一个记号。
/// 「日志」摆在下面那一排的最左边，点开这一场的战斗日志（<see cref="BattleLogDialog"/>）；它一直点得了，敌人出手播着的时候也点得了，
/// 点不点得开由接它的那一方判。
///
/// 下面那一排全是作者画的那一格，技能与按钮一样大，一格挨一格、不垫底，组与组之间空一道：常态、鼠标指着、按下去（正在瞄准）、
/// 点不了各一整张，正在瞄准的那一格被指着时照旧是选中那一张。格子正中放图标；按钮那几格的图标先借作者画好的件
/// （日志借图鉴页签的书，撤离借入口那一格的记号，移动重置借刷新，结束回合借跳过），画了专门的再换。
/// 格子上不写字，名字在指着停一会儿时弹出来，跟游戏菜单的页签一个样子；停多久读项目设置里提示框那一项。
///
/// 状态那一行在技能栏上方，跟技能栏是同一个人：开头是他的小头像，后面是他挂着的状态（<see cref="ShowStatuses"/>）。
/// 别人身上挂着什么不在这一行，desc 里是右键那个人看（工作区根 desc/战斗规则.md 的「右键看说明」），那一半还没做（设计仓台账 UI-77）。
///
/// 战斗区域里（「完成标准」「撤离与退出」）：左上角一面小旗加一个数，写要清的目标还剩几个，一直在；撤离那一格一直摆在右边那一组的头上，
/// 主角站到入口那一格、这一回合那一件还没用掉时才点得动，于是第一次打就看得出有这一下、要走到入口去。小旗借的是作者画的任务目标那一张
/// （<c>hud/objective</c>），要清的目标头顶画的也是它。讨伐那一间屋没有这两样，整块藏起来。
///
/// 几块由代码照作者画的件拼，没有参考图，是先排的那一版：作者实机看了再改。小头像、技能图标还没画时写名字的第一个字，
/// 与背包里没画的图标同一个写法（<see cref="IconPlaceholder"/>）。
///
/// 下面那一排挡鼠标：点在栏上不会落到底下那一格。按钮不拿焦点：这一份先做鼠标，键盘与手柄走格子光标另立一条（设计仓台账 UI-71）。
///
/// 按钮都是本节点自己建的子节点、跟着它一起释放，所以按下去的订阅随按钮走，不另解绑。本节点就绪之后会被界面根挪到常驻显示那一层，
/// 挪的时候离开再进一次树，在 _ExitTree 里解绑的话挪的那一下就解掉了（实测：无头跑一次，退出时引擎报解绑一个不存在的连接，
/// 就是挪的那一下已经解过）。
/// </remarks>
public sealed partial class BattleHud : Control, IPlacedUI
{
    private readonly Dictionary<Button, string> _names = new();
    private UIArt _art = null!;
    private StyleBoxTexture _slotNormal = null!;
    private StyleBoxTexture _slotFocus = null!;
    private StyleBoxTexture _slotSelected = null!;
    private StyleBoxTexture _slotDisabled = null!;
    private HBoxContainer _order = null!;
    private HBoxContainer _statuses = null!;
    private HBoxContainer _skills = null!;
    private Button _log = null!;
    private Button _withdraw = null!;
    private Button _resetMove = null!;
    private Button _endTurn = null!;
    private PanelContainer _objective = null!;
    private Label _targetsLeft = null!;
    private PanelContainer _nameTag = null!;
    private Label _nameText = null!;
    private Godot.Timer _nameDelay = null!;
    private Button? _nameFor;

    /// <summary>素材资源。头像框、迷你记号、格子各态、借来的那几张图标与深色底从它取，缺了或缺格当场报错并一次列全。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>这两块挂在常驻显示那一层。</summary>
    public UILayer Layer => UILayer.Hud;

    /// <summary>点了技能栏上的第几个技能（从 0 数），照上一次 <see cref="Show"/> 给的先后。</summary>
    public event Action<int>? SkillPressed;

    /// <summary>
    /// 鼠标右键点了技能栏上的第几个技能（从 0 数）：要看它的说明（工作区根 desc/按键操作.md 的「讨伐时」）。这一回合放不了的也认，
    /// 放不了的才最要说清为什么。
    /// </summary>
    public event Action<int>? SkillInfoRequested;

    /// <summary>点了日志。</summary>
    public event Action? LogPressed;

    /// <summary>点了移动重置。</summary>
    public event Action? ResetMovePressed;

    /// <summary>点了结束回合。</summary>
    public event Action? EndTurnPressed;

    /// <summary>点了撤离。</summary>
    public event Action? WithdrawPressed;

    public override void _Ready()
    {
        _art = UIArtGuard.Require(Art, $"{nameof(BattleHud)}（节点 {Name}）");
        MouseFilter = MouseFilterEnum.Ignore;

        _order = new HBoxContainer { Name = "TurnOrder", MouseFilter = MouseFilterEnum.Ignore };
        _order.AddThemeConstantOverride("separation", BattleScreenLayout.TurnOrderGap);
        AddChild(_order);
        _order.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize);
        _order.GrowHorizontal = GrowDirection.Both;
        _order.OffsetTop = UIMetrics.SafeMargin;

        _slotNormal = SlotBox(_art.HudSlotNormal, "hud/slot_normal");
        _slotFocus = SlotBox(_art.HudSlotFocus, "hud/slot_focus");
        _slotSelected = SlotBox(_art.HudSlotSelected, "hud/slot_selected");
        _slotDisabled = SlotBox(_art.HudSlotDisabled, "hud/slot_disabled");

        // 下面那一排：日志那一格、技能那一列（状态那一行在上，技能栏在下）、右边那一组按钮，底边对齐。
        // 整排挡鼠标，组与组之间那一段也算，点不到底下那一格。
        var row = new HBoxContainer { Name = "Bottom", MouseFilter = MouseFilterEnum.Stop };
        row.AddThemeConstantOverride("separation", BattleScreenLayout.BottomGap);
        AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize);
        row.GrowHorizontal = GrowDirection.Both;
        row.GrowVertical = GrowDirection.Begin;
        row.OffsetBottom = -UIMetrics.SafeMargin;

        // 日志摆在最左边：技能多几个少几个，它都在那一排的头上；结束回合照旧在最右边。
        _log = ButtonSlot("Log", _art.TabCodex, "tab/codex");
        _log.Pressed += OnLogPressed;
        _log.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        row.AddChild(_log);

        var column = new VBoxContainer { Name = "SkillColumn", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        column.AddThemeConstantOverride("separation", BattleScreenLayout.StatusLineGap);
        row.AddChild(column);

        // 状态那一行只占一个小图标那么高、不占宽：状态多了往右伸出去，不撑宽技能那一列，技能栏不跟着挪。
        var statusLine = new Control
        {
            Name = "StatusLine",
            CustomMinimumSize = new Vector2(0, UIMetrics.IconSmall),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(statusLine);
        _statuses = new HBoxContainer { Name = "Statuses", MouseFilter = MouseFilterEnum.Ignore };
        _statuses.AddThemeConstantOverride("separation", BattleScreenLayout.StatusGap);
        statusLine.AddChild(_statuses);

        _skills = new HBoxContainer { Name = "Skills", MouseFilter = MouseFilterEnum.Ignore };
        _skills.AddThemeConstantOverride("separation", 0);
        column.AddChild(_skills);

        // 撤离摆在那一组的头上，结束回合在最右边：结束回合在两种讨伐里都落在最右边，不跟着跳。
        var actions = new HBoxContainer { Name = "Actions", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        actions.AddThemeConstantOverride("separation", 0);
        row.AddChild(actions);
        _withdraw = ButtonSlot("Withdraw", _art.WorldPlaceDoor, "world/place_door");
        _withdraw.Visible = false;
        _withdraw.Pressed += OnWithdrawPressed;
        actions.AddChild(_withdraw);
        _resetMove = ButtonSlot("ResetMove", _art.KitButtonIconRefresh, "kit/button_icon_refresh");
        _resetMove.Pressed += OnResetMovePressed;
        actions.AddChild(_resetMove);
        _endTurn = ButtonSlot("EndTurn", _art.KitButtonIconSkip, "kit/button_icon_skip");
        _endTurn.Pressed += OnEndTurnPressed;
        actions.AddChild(_endTurn);

        _objective = new PanelContainer { Name = "Objective", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _objective.AddThemeStyleboxOverride("panel", PixelTheme.Box(_art.KitFrameThinDark, HudLayout.FrameInset, HudLayout.FrameInset));
        AddChild(_objective);
        _objective.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft, LayoutPresetMode.Minsize);
        _objective.OffsetLeft = UIMetrics.SafeMargin;
        _objective.OffsetTop = UIMetrics.SafeMargin;

        var line = new HBoxContainer { Name = "Line", MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        _objective.AddChild(line);
        line.AddChild(HudPlace.Picture(_art.HudObjective, "hud/objective"));
        _targetsLeft = new Label
        {
            Name = "TargetsLeft",
            VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new Vector2(BattleScreenLayout.ObjectiveNumberWidth, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        line.AddChild(_targetsLeft);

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
    /// 换成这一份：出手顺序照给的先后从左往右排，技能栏照给的先后排，按钮那几格叫什么、点不点得了；
    /// 战斗区域里再给目标还剩几个与撤离那一格，讨伐那一间屋给 <c>null</c>，那两样藏起来。
    /// </summary>
    public void Show(
        IReadOnlyList<TurnOrderEntry> order,
        IReadOnlyList<SkillButtonState> skills,
        BattleButtonsState buttons,
        BattleObjectiveState? objective)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(buttons);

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
        for (var i = 0; i < skills.Count; i++)
        {
            _skills.AddChild(SkillSlot(i, skills[i]));
        }

        _names[_log] = buttons.LogName;
        _names[_resetMove] = buttons.ResetMoveName;
        _resetMove.Disabled = !buttons.CanResetMove;
        _names[_endTurn] = buttons.EndTurnName;
        _endTurn.Disabled = !buttons.CanEndTurn;

        _objective.Visible = objective is not null;
        _withdraw.Visible = objective is not null;
        if (objective is { } shown)
        {
            _targetsLeft.Text = shown.TargetsLeft.ToString(CultureInfo.InvariantCulture);
            _names[_withdraw] = shown.WithdrawText;
            _withdraw.Disabled = !shown.CanWithdraw;
        }
    }

    /// <summary>
    /// 技能栏上方那一行换成这一个人的：开头画他的小头像，后面照给的先后画他挂着的状态。没挂状态的只有小头像。
    /// </summary>
    /// <param name="who">那个人的小头像，或者还没画时写的那一个字。</param>
    /// <param name="statuses">他挂着的状态，每一样一张图或一个字。</param>
    public void ShowStatuses(ItemPicture who, IReadOnlyList<ItemPicture> statuses)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentNullException.ThrowIfNull(statuses);
        Clear(_statuses);
        _statuses.AddChild(SmallPicture(who, "小头像"));
        foreach (var status in statuses)
        {
            _statuses.AddChild(SmallPicture(status, "状态小图标"));
        }

        _statuses.ResetSize();
    }

    /// <summary>
    /// 技能栏上的一格：常态、鼠标指着、正在瞄准、这一回合放不了各一整张；正在瞄准的那一格被指着时照旧是选中那一张。
    /// 图标放在格子正中那一块（<see cref="UIMetrics.BarCellInset"/> 起、一个小图标那么大），还没画的写名字的第一个字。
    /// </summary>
    private Button SkillSlot(int index, SkillButtonState state)
    {
        var button = Slot($"Skill{index}");
        button.ToggleMode = true;
        button.ButtonPressed = state.Aiming;
        button.Disabled = !state.Enabled;
        _names[button] = state.Name;

        // 格子中间是空的，没画的那个字压在底下的画面上，取 HUD 的浅色正文，与随身栏一样。
        PlaceInside(button, state.Picture, "技能图标", UIMetrics.BarCellInset, placeholderStyle: null);

        button.Pressed += () => SkillPressed?.Invoke(index);

        // 按钮只认左键（引擎默认的那一键），右键另接：不可用的按钮照样发 gui_input，于是这一回合放不了的技能也看得了说明。
        button.GuiInput += input => OnSkillButtonInput(index, button, input);
        return button;
    }

    /// <summary>按钮那几格之一：格子与技能栏那一格同一套，正中放借来的那一张图标。</summary>
    private Button ButtonSlot(string name, Texture2D? icon, string piece)
    {
        var button = Slot(name);
        PlaceInside(button, ItemPicture.Drawn(HudPlace.Piece(icon, piece)), piece, UIMetrics.BarCellInset, placeholderStyle: null);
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
    private static void PlaceInside(Control box, ItemPicture picture, string what, int inset, string? placeholderStyle)
    {
        var inner = new Control { Name = "Inner", MouseFilter = MouseFilterEnum.Ignore };
        box.AddChild(inner);
        inner.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, inset);
        if (picture.Texture is { } texture)
        {
            inner.AddChild(HudPlace.Picture(texture, what));
            return;
        }

        var placeholder = new Label
        {
            Name = "Placeholder",
            Text = picture.Placeholder,
            ThemeTypeVariation = placeholderStyle ?? "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        inner.AddChild(placeholder);
        placeholder.SetAnchorsPreset(LayoutPreset.FullRect);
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

    /// <summary>鼠标停到一格上：先把名字换好，计时，停满了再弹（<see cref="ShowName"/>）。</summary>
    private void ArmName(Button button)
    {
        if (!_names.TryGetValue(button, out var name))
        {
            return;
        }

        _nameFor = button;
        _nameText.Text = name;
        _nameTag.Visible = false;
        _nameDelay.Start();
    }

    /// <summary>鼠标离开一格。只收它自己那一份。</summary>
    private void DisarmName(Button button)
    {
        if (_nameFor == button)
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

    /// <summary>停满了：小窗贴在那一格上面，左边与它对齐；放不下就往左挪，不出屏幕的安全边距。</summary>
    private void ShowName()
    {
        if (_nameFor is not { } button || !IsInstanceValid(button) || !button.IsVisibleInTree())
        {
            return;
        }

        _nameTag.Visible = true;
        _nameTag.ResetSize();
        var at = button.GlobalPosition - GlobalPosition;
        var right = GetViewportRect().Size.X - UIMetrics.SafeMargin - _nameTag.Size.X;
        var x = Math.Max(UIMetrics.SafeMargin, Math.Min(at.X, right));
        _nameTag.Position = new Vector2(x, at.Y - _nameTag.Size.Y - UIMetrics.ItemGap);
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
