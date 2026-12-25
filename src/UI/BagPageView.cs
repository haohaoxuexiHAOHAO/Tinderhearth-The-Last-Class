using System.Globalization;
using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>背包页从哪读、被拒时找谁说、改了背包之后告诉谁。基地那片地在就绪时交给游戏菜单。</summary>
/// <param name="Bag">现在那一份背包。每次打开现读：睡一觉之后世界状态换了一份，背包也跟着换。</param>
/// <param name="Money">主角现在有多少钱，以铜计。与背包一样每次打开现读。</param>
/// <param name="Bounds">背包各级里最宽、最高的那个数（<see cref="GameConfig.BackpackGridBounds"/>）：页照它画，还没开的格子画成锁着的。</param>
/// <param name="Icons">按物品标识与品质取图标。</param>
/// <param name="Palette">色板：稀有度框按档位声明的显示色染，星按星色染。</param>
/// <param name="Notify">被拒的那一下屏上出一行字（即时提示）。</param>
/// <param name="Changed">这一页挪了、排了、整理了、丢了或开宝箱改了背包里的东西之后叫一声：屏幕上的随身栏画的是背包上那一排，要跟着重画。</param>
/// <param name="Chests">背包里的宝箱怎么开：右键一个宝箱弹出的小菜单里「打开」亮不亮、点下去开出什么。</param>
public sealed record BagPageSource(
    Func<Bag> Bag, Func<int> Money, GridSize Bounds, ItemIconResolver Icons, Palette Palette, Action<string> Notify, Action Changed,
    BagChests Chests);

/// <summary>背包页上的宝箱怎么开：在册的宝箱定义、这时候开不开得了、点了「打开」做什么。</summary>
/// <param name="Definitions">在册的宝箱定义，按宝箱的标识给（<see cref="ChestDefinition.LoadAll"/>）。</param>
/// <param name="CanOpen">有钥匙之外的那一道：基地里一直开得了；讨伐里那一件占回合的事用掉了就开不了，「打开」暗着。</param>
/// <param name="Open">开那一处的宝箱（<see cref="ChestOpening.Open"/>）：基地里直接开，讨伐里经 Battle 那一道命令开、用掉那一件。</param>
/// <param name="AnnounceOpened">
/// 开成了由这一页写「打开了…」那一行：基地里是；讨伐里不是，开出来的由讨伐那一屏追日志时一样一行写（<see cref="LootText.NoticesOf"/>）。
/// 没开成的那一句两边都由这一页写。
/// </param>
public sealed record BagChests(
    IReadOnlyDictionary<string, ChestDefinition> Definitions,
    Func<bool> CanOpen,
    Func<BagPlace, ChestOpenResult> Open,
    bool AnnounceOpened);

/// <summary>
/// 游戏菜单里的背包那一页：顶上一行左边是一键整理与丢弃，右端写主角有多少钱；下面左边底板上一格对着背包网格的一格，
/// 右边那一列写指着的那一样是什么。
/// </summary>
/// <remarks>
/// 画什么判在规则层（<see cref="BagPage"/>），按下去对背包做什么判在 <see cref="BagControls"/>，怎么排在 <see cref="BagPageLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色、不定一个尺寸：格子各态（悬停、拿起来、锁着各一整张）、稀有度框与品质点都是作者画的件，
/// 稀有度框与品质点按那一档声明的显示色染。格子由代码拼、不由作者摆，与随身栏同一个理由：一行几格就是背包网格的宽、
/// 格距归规则层、有测试管着。网格照背包各级里最宽、最高的那个画（<see cref="BagPageSource.Bounds"/>），这一级还没开的格子
/// 画成锁着的，点不到、焦点也停不上去；升了级页面不变大小，只是锁着的少了。随身栏那一排在网格上面单独一行，
/// 与网格左边对齐、隔一组：它是手上那几格，不是背包的一行，挨着画就读成了背包的第一行。
///
/// 每一格是一个按钮，手柄靠焦点在格子与顶上那一行按钮之间走（键鼠上界面只用鼠标），鼠标指上去与焦点停上去是同一个样子（换成悬停那一张格子框）。
/// 格子之间按十字键走到哪一格判在 <see cref="BagPageFocus"/>，引擎自带的找法只管走出网格那一下。
/// 鼠标点一格，引擎也把焦点给它，但那一下的焦点不画（<see cref="Control.HasFocus(bool)"/>）；这一页照引擎的口径，
/// 不画出来的焦点不算停着：那一格不换样子，右边那一列与手上那一堆也不落在它上面，按十字键才换。
/// 不这样的话，鼠标点过的那一格一直亮着、鼠标挪开了手上那一堆还留在那里，看着是两个焦点。
/// 一堆画成一块：格子框挨着格子框，大东西那几格并成一个大框、图放正中，点到一块里的哪一格都是那一堆。
/// 挪格是点一格、再点目标格：第一下拿起那一堆（那一块换成拿起来那一张格子框），之后它跟着指着的那一格走 —— 整块画在要落的地方，
/// 拿起时点的那一格对着指着的那一格，会出网格时往里挪到刚好放进网格，原来那几格空出来；放不下就在它四角画叉。
/// 大东西指着随身栏那一排进不去，它待在原处，只在指着的那一格画叉。没指着格子时它回到原处。
/// 第二下放过去 —— 空着就挪过去，是同标识的就合进去，压到别的东西就什么都不动、手上照旧拿着，可以再点别处；
/// 点回原来那一格是放回去。不互换（设计仓 design/背包系统.md 的「放在哪与挪动」一节）。不做拖拽，键鼠与手柄因此走同一套；
/// 拖动归设计仓台账 UI-69。空格拿不起来。拿着东西时格子不换悬停的样子：跟着走的那一块就是指着哪里。
/// 丢弃丢的是拿起来的那一堆，手上没东西时那个按钮是灰的；丢之前一律弹一道确认，丢不掉的那一样不弹、屏上一行字说清。
/// 右键一格（手柄上是左面键）弹出一个小菜单（<see cref="ItemMenu"/>）：现在只有宝箱有一项「打开」，有钥匙才亮，
/// 开成了、放不下都在屏上一行字说清（<see cref="ChestMenu"/>）。
///
/// 右边那一列：拿着一堆时写它，跟着走的那一块盖在指着的地方上，玩家正对着的就是它；没拿东西时写鼠标指着的那一格，
/// 没指着就写焦点停着的那一格。都没有时那一列空着，指一下就有。
/// 不放图、不要框，从名字写起：名字、稀有度与类别、品质，件数看左边格子角上；下面那一块按整行滚，写什么在
/// <see cref="BagPage.DetailOf"/>。换写另一堆时那一块回到最上面，指着同一堆在它几格之间挪不重写。
///
/// 页上先排随身栏那一排、再排网格；随身栏那几格左上角写着它在随身栏里是第几格：一键整理不碰那一排，
/// 不标出来的话，整理完了那几格没动看着像没整理好。占不止一格的东西挪不进那一排，屏上一行字说清。
///
/// 一键整理放下手上那一堆：整理过之后那一格装的已经不是拿起来的那一堆。照新的先后摆不下全部时一格不动，
/// 屏上一行字说清。合上游戏菜单或换到别的页也放下，拿起来只是界面上的一个记号，什么都没挪。
///
/// 这一页每次 <see cref="Refresh"/> 都照背包的当前值重画：游戏菜单开着时世界停着，背包只在这一页自己手里变。
/// </remarks>
public sealed partial class BagPageView : VBoxContainer, IGameMenuPage
{
    /// <summary>丢之前那一问是哪一个界面：挂在弹窗那一层，关卡里也开得了（背包是随身物）。</summary>
    public static readonly UISurface DiscardSurface = new("bag.discard", UILayer.Dialog, SurfaceKind.Carried);

    /// <summary>右键一样东西弹出的小菜单是哪一个界面：挂在弹窗那一层，理由同 <see cref="DiscardSurface"/>。</summary>
    public static readonly UISurface ItemMenuSurface = new("bag.item_menu", UILayer.Dialog, SurfaceKind.Carried);

    /// <summary>引擎内置的四个挪焦点的动作，各往哪边。它们绑哪几个键在 <see cref="InputBindings.BuiltinUI"/>：手柄的十字键。</summary>
    private static readonly (string Action, FocusDirection Direction)[] Directions =
    [
        ("ui_left", FocusDirection.Left),
        ("ui_up", FocusDirection.Up),
        ("ui_right", FocusDirection.Right),
        ("ui_down", FocusDirection.Down),
    ];

    private readonly UIArt _art;
    private readonly TextCatalog _text;
    private readonly BagPageSource _source;
    private readonly UIRoot _ui;
    private readonly Theme _theme;
    private readonly InputRouter _router;
    private readonly List<Cell> _cells = [];
    private readonly Dictionary<int, Block> _blocks = [];
    private readonly Control _grid;
    private readonly Control _lockedLayer;
    private readonly Control _cellLayer;
    private readonly Control _blockLayer;
    private readonly Control _numberLayer;
    private readonly NinePatchRect _blockedMarks;
    private readonly Button _tidy;
    private readonly Button _discard;
    private readonly Label _money;
    private readonly Control _detailHeader;
    private readonly Label _detailName;
    private readonly Label _detailKind;
    private readonly StarRow _detailStars;
    private readonly LineScrollText _detailBody;
    private readonly Texture2D _slotNormal;
    private readonly Texture2D _slotFocus;
    private readonly Texture2D _slotLocked;
    private readonly NinePiece _frame;
    private readonly NinePiece _heldFrame;
    private readonly NinePiece _hoverFrame;
    private readonly NinePiece _rarityRing;
    private ConfirmDialog? _confirm;
    private ItemMenu? _menu;
    private int? _menuSlot;
    private int?[] _anchorOf = [];
    private int _columns;
    private int _rows;
    private int _carryRows;
    private (int Anchor, BagCell Content)? _shown;
    private int? _held;
    private int? _hovered;
    private int? _focused;
    private int? _asked;

    /// <summary>搭一页。素材资源、文本表、界面根与主题由游戏菜单给，背包从哪读由基地那片地给。</summary>
    /// <param name="art">素材资源：格子各态与几样框从这里取。</param>
    /// <param name="text">文本表：按钮上的字与右边那一列从这里取。</param>
    /// <param name="source">背包从哪读、被拒时找谁说、改了之后告诉谁。</param>
    /// <param name="ui">界面根：丢之前那一问登记在它上面、经它的导航栈开关。</param>
    /// <param name="theme">像素主题：那一问不在游戏菜单下面，接不到游戏菜单那一份，由这里转交。</param>
    /// <param name="router">输入门面：摇杆推一下算不算一下，经它问。</param>
    public BagPageView(UIArt art, TextCatalog text, BagPageSource source, UIRoot ui, Theme theme, InputRouter router)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _frame = Nine(art.KitSlotNormal, "kit/slot_normal");
        _heldFrame = Nine(art.KitSlotHeld, "kit/slot_held");
        _hoverFrame = Nine(art.KitSlotFocus, "kit/slot_focus");
        _rarityRing = Nine(art.KitRarityEdge, "kit/rarity_edge");
        var blocked = Nine(art.WorldCellBlocked, "world/cell_blocked");
        _slotNormal = _frame.Texture!;
        _slotFocus = _hoverFrame.Texture!;
        _slotLocked = HudPlace.Piece(art.KitSlotLocked, "kit/slot_locked");
        Name = "BagPage";

        // 这几块的高与间距跟 BagPageLayout 逐项对应：按钮那一行、隔一组、下面那一块铺到底（BodyHeight）。
        AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        var toolbar = new HBoxContainer { Name = "Toolbar" };
        toolbar.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        AddChild(toolbar);

        var body = new HBoxContainer { Name = "Body" };
        body.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        AddChild(body);

        // 底板铺满下面那一块的高，格子那一片竖着放在正中；宽照背包各级里最宽的那一级（Rebuild 时设格子那一片多大）。
        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.BagFrame,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(0, BagPageLayout.BodyHeight),
        };
        body.AddChild(frame);

        // 五层从下往上：锁着的格子、一格一个按钮（管点与焦点）、每一堆那一块、随身栏的格号、放不下时那一块四角的叉；
        // 除了按钮那一层都不接鼠标，点到哪一格都落在那一格的按钮上，锁着的格子没有按钮、点不到。
        _grid = new Control { Name = "Grid", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        frame.AddChild(_grid);
        _lockedLayer = Layer("Locked");
        _cellLayer = Layer("Cells");
        _blockLayer = Layer("Blocks");
        _numberLayer = Layer("CarryNumbers");
        _blockedMarks = Stretched(blocked, "BlockedMarks", Vector2.Zero, Vector2.Zero);
        _blockedMarks.Visible = false;
        _grid.AddChild(_blockedMarks);

        // 右边那一列：名字、稀有度与类别、品质，隔一组是按整行滚的那一块。不放图、不要框，件数看左边格子角上。
        var pageColumns = PageColumns();
        var detail = new VBoxContainer
        {
            Name = "Detail",
            CustomMinimumSize = new Vector2(BagPageLayout.DetailWidth(pageColumns), 0),
        };
        detail.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        body.AddChild(detail);

        var lines = new VBoxContainer
        {
            Name = "Header",
            CustomMinimumSize = new Vector2(0, BagPageLayout.DetailHeaderHeight),
        };
        lines.AddThemeConstantOverride("separation", 0);
        detail.AddChild(lines);
        _detailHeader = lines;
        _detailName = new Label { Name = "Name", ThemeTypeVariation = PixelTheme.PaperLabel };
        _detailKind = new Label { Name = "Kind", ThemeTypeVariation = PixelTheme.PaperLabelSoft };
        _detailStars = new StarRow(art, source.Palette);
        lines.AddChild(_detailName);
        lines.AddChild(_detailKind);
        lines.AddChild(_detailStars);

        _detailBody = new LineScrollText(
            art,
            BagPageLayout.DetailBodyWidth(pageColumns),
            BagPageLayout.DetailBodyLines,
            PixelTheme.PaperSoftInk,
            PixelTheme.ToColor(HudPalette.PaperEmphasis))
        {
            Name = "Body",
        };
        detail.AddChild(_detailBody);

        // 顶上一行两组：一键整理，丢弃。丢弃动的是手上那一堆、丢了找不回来，与整理隔一组。
        var arrange = Row(toolbar, "Arrange");
        _tidy = TextButton(arrange, "Tidy", _text[BagPage.TidyKey]);
        _tidy.Pressed += () => Arranged(_source.Bag().Tidy());

        var actions = Row(toolbar, "Actions");
        _discard = TextButton(actions, "Discard", _text[BagPage.DiscardKey]);
        _discard.Pressed += AskDiscard;

        // 右端写主角有多少钱，前面是 panel/coin 那张图（设计仓 design/经济系统.md 的「钱」一节）。中间那一段撑开，把它推到右端。
        toolbar.AddChild(new Control { Name = "Gap", SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var money = Row(toolbar, "Money");
        money.AddChild(new TextureRect
        {
            Name = "Coin",
            Texture = HudPlace.Piece(art.PanelCoin, "panel/coin"),
            StretchMode = TextureRect.StretchModeEnum.Keep,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        _money = new Label { Name = "Amount", ThemeTypeVariation = PixelTheme.PaperLabel, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        money.AddChild(_money);

        ShowDetail(null);

        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree())
            {
                Forget();
            }
        };
    }

    /// <summary>照背包与钱包的当前值重画每一格、顶上那一行与右边那一列。背包升了级就重搭格子，锁着的跟着少。</summary>
    public void Refresh()
    {
        _money.Text = MoneyText.Of(_source.Money(), _text);
        var bag = _source.Bag();
        var count = bag.CarryCount + bag.SlotCount;
        if (_cells.Count != count || _columns != bag.GridWidth || _rows != bag.GridHeight)
        {
            Rebuild(bag);
        }

        _anchorOf = [.. Enumerable.Range(0, count).Select(i => BagPage.AnchorIndexOf(bag, i))];
        RebuildBlocks(BagPage.BlocksOf(bag));
        for (var i = 0; i < _cells.Count; i++)
        {
            var cell = _cells[i];
            cell.Covered = _anchorOf[i] is not null;
            cell.Slot.Visible = !cell.Covered;
        }

        // 每一块是新搭的，悬停那一态照指着、停着的那一格重画：不重画的话点过一下之后，鼠标底下那一块不换，要挪开再回来才换。
        ShowFocus();

        // 背包变了（整理过、挪过、丢过），右边那一列先清掉再照新的写：指着的那一格装的也许已经是另一堆，
        // 丢掉的那一堆也许正是那一列写着的，什么都没指着时不清就一直写着它。
        _shown = null;
        ShowDetail(null);
        ShowSelection();
    }

    // ── 按下去 ────────────────────────────────────────────────────────

    /// <summary>
    /// 点一格：手上没东西就拿起它，拿着的就放过去；点回拿起的那一格是放回去。放不下时什么都不动，手上照旧拿着。
    /// </summary>
    private void Press(int slot)
    {
        if (_held is not { } held)
        {
            // 点到一块里的哪一格都拿得起那一堆；拿起时点的那一格记下来，放下时对准指着的那一格。
            if (_anchorOf[slot] is not null)
            {
                _held = slot;
            }

            ShowFocus();
            ShowSelection();
            return;
        }

        if (held == slot)
        {
            _held = null;
            Refresh();
            return;
        }

        switch (BagControls.Move(_source.Bag(), held, slot))
        {
            case BagMoveResult.Moved or BagMoveResult.Merged:
                _held = null;
                _source.Changed();
                break;
            case BagMoveResult.TooBigForCarry:
                _source.Notify(_text[BagPage.TooBigForCarryKey]);
                break;
            case BagMoveResult.Blocked:
                break;
        }

        Refresh();
    }

    /// <summary>整理过之后：摆不下全部、一格没动时屏上一行字说清，摆好了叫随身栏重画。两种都放下手上那一堆。</summary>
    private void Arranged(BagArrangeResult result)
    {
        _held = null;
        if (result == BagArrangeResult.NoRoom)
        {
            _source.Notify(_text[BagPage.NoRoomToArrangeKey]);
        }
        else
        {
            _source.Changed();
        }

        Refresh();
    }

    /// <summary>丢拿起来的那一堆：丢不掉的那一样屏上一行字说清、不弹那一问；丢得掉的先问，点了确认才丢。</summary>
    private void AskDiscard()
    {
        // 手上没东西时这个按钮是灰的，按不到这里。
        if (_held is not { } held || ContentAt(held) is not { } content)
        {
            return;
        }

        var items = _source.Bag().Items;
        if (BagPage.DiscardRejection(content, items, _text) is { } rejected)
        {
            _source.Notify(rejected);
            return;
        }

        _asked = held;
        Confirm().Ask(
            BagPage.DiscardAsk(content, items, _text),
            _text[BagPage.DiscardYesKey],
            _text[BagPage.DiscardNoKey],
            () => Discard(held));
    }

    private void Discard(int slot)
    {
        var result = BagControls.Discard(_source.Bag(), slot);
        if (result != BagDiscardResult.Discarded)
        {
            throw new InvalidOperationException(
                $"背包第 {slot} 格（从 0 数）丢弃的结果是 {result} —— 问之前已经核过那一格有东西、那一样丢得掉，"
                    + "那一问开着时背包不会变");
        }

        _held = null;
        _source.Changed();
        Refresh();
    }

    /// <summary>
    /// 右键一格弹出的小菜单：现在只有宝箱有一项「打开」，背包里有它那一把钥匙才亮（<see cref="ChestOpening.HasKey"/>）；
    /// 别的东西还没有能做的事，右键不弹（使用、投掷、转移、丢弃那几项跟设计仓台账 UI-69）。手上拿着一堆时不弹：
    /// 那时点格子是放下，菜单里那一项对的是哪一堆说不清。
    /// </summary>
    private void ShowItemMenu(int index, bool byPointer)
    {
        if (_held is not null)
        {
            return;
        }

        var bag = _source.Bag();
        var place = BagControls.PlaceOf(bag, index);
        if (ChestOpening.ChestAt(bag, place, _source.Chests.Definitions) is not { } chest)
        {
            return;
        }

        _menuSlot = index;
        ItemMenuEntry[] entries = [new(_text[ChestMenu.OpenKey], ChestOpening.HasKey(bag, chest) && _source.Chests.CanOpen())];
        Menu().Show(_cells[index].Button.GetGlobalRect(), entries, byPointer, _ => OpenChest(place));
    }

    /// <summary>点了「打开」：照规则层那一下开（<see cref="ChestOpening.Open"/>），屏上一行写开出了什么或为什么没开。</summary>
    private void OpenChest(BagPlace place)
    {
        var bag = _source.Bag();
        var result = _source.Chests.Open(place);
        if (!result.Opened || _source.Chests.AnnounceOpened)
        {
            _source.Notify(ChestMenu.LineOf(result, bag.Items, _text));
        }
        GD.Print("[背包] 开 ", result.Chest?.Id, result.Opened
            ? $"：开出 {string.Join("、", result.Gained.Select(s => $"{s.ItemId}（{s.Stars?.ToString(CultureInfo.InvariantCulture) ?? "无星"}）×{s.Count}"))}"
            : $"：没开，{result.Refusal}");
        if (result.Opened)
        {
            _source.Changed();
        }

        Refresh();
    }

    /// <summary>右键弹出的小菜单：第一次要弹时才搭、才登记，理由同 <see cref="Confirm"/>。</summary>
    private ItemMenu Menu()
    {
        if (_menu is null)
        {
            _menu = new ItemMenu(ItemMenuSurface, _ui, _theme);
            _ui.Register(ItemMenuSurface, _menu);
            _menu.Closed += OnMenuClosed;
        }

        return _menu;
    }

    /// <summary>小菜单关上了：焦点回到右键的那一格，那一格不在了（背包重搭过）就落在一键整理上。推迟的理由同 <see cref="OnConfirmClosed"/>。</summary>
    private void OnMenuClosed()
    {
        var slot = _menuSlot;
        var hide = _menu!.ClosedByPointer;
        _menuSlot = null;
        Callable.From(() =>
        {
            if (!IsVisibleInTree())
            {
                return;
            }

            if (slot is { } at && at < _cells.Count)
            {
                _cells[at].Button.GrabFocus(hideFocus: hide);
            }
            else
            {
                _tidy.GrabFocus(hideFocus: hide);
            }
        }).CallDeferred();
    }

    /// <summary>丢之前那一问：第一次要丢时才搭、才登记。</summary>
    /// <remarks>
    /// 不在搭这一页时登记：这一页可能在界面根就绪之前就搭好了（游戏菜单的 <c>_Ready</c> 早于界面根的），那时弹窗那一层还没建。
    /// </remarks>
    private ConfirmDialog Confirm()
    {
        if (_confirm is null)
        {
            _confirm = new ConfirmDialog(DiscardSurface, _ui, _theme);
            _ui.Register(DiscardSurface, _confirm);
            _confirm.Closed += OnConfirmClosed;
        }

        return _confirm;
    }

    /// <summary>
    /// 那一问关上了：焦点回到问的那一格（丢掉了就是那个空出来的格），那一格不在了（背包重搭过）就落在一键整理上。
    /// 是鼠标点了那一问上的按钮，回来的焦点不画，与鼠标点出来的焦点同一个口径；按键关上的照样亮。
    /// </summary>
    /// <remarks>推迟到这一帧末尾：那一问刚藏起来，焦点这一刻还在它的按钮上，引擎随后才放掉。</remarks>
    private void OnConfirmClosed()
    {
        var slot = _asked;
        var hide = _confirm!.ClosedByPointer;
        _asked = null;
        Callable.From(() =>
        {
            if (!IsVisibleInTree())
            {
                return;
            }

            if (slot is { } at && at < _cells.Count)
            {
                _cells[at].Button.GrabFocus(hideFocus: hide);
            }
            else
            {
                _tidy.GrabFocus(hideFocus: hide);
            }
        }).CallDeferred();
    }

    /// <summary>放下手上那一堆，忘掉指着与停着的那一格。游戏菜单合上或换到别的页时走这里。</summary>
    private void Forget()
    {
        _held = null;
        _hovered = null;
        _focused = null;
        foreach (var cell in _cells)
        {
            cell.Hovered = false;
        }

        if (_cells.Count > 0)
        {
            ShowSelection();
        }
    }

    // ── 搭格子 ────────────────────────────────────────────────────────

    /// <summary>
    /// 格数变了：清掉旧的，照这一份背包的大小重搭格子、随身栏的格号与锁着的那几格。拿着的、指着的与停着的都不再算数。
    /// </summary>
    /// <remarks>格子那一片照背包各级里最大的那个设，背包这一级只占左上角，其余的格子锁着（<see cref="BagPageLayout.LockedCells"/>）。</remarks>
    private void Rebuild(Bag bag)
    {
        // 先摘下来再释放：释放要等这一帧末尾，留着的话这一帧新旧两批会叠在一起。
        foreach (var cell in _cells)
        {
            _cellLayer.RemoveChild(cell.Button);
            cell.Button.QueueFree();
        }

        foreach (var layer in (Control[])[_numberLayer, _lockedLayer])
        {
            foreach (var child in layer.GetChildren())
            {
                layer.RemoveChild(child);
                child.QueueFree();
            }
        }

        _cells.Clear();
        _held = null;
        _hovered = null;
        _focused = null;
        _shown = null;
        _columns = bag.GridWidth;
        _rows = bag.GridHeight;
        _carryRows = BagPageLayout.CarryRows(bag.CarryCount);

        var pageColumns = PageColumns();
        var pageRows = BagPageLayout.PageRows(_source.Bounds.Height, bag.CarryCount);
        _grid.CustomMinimumSize = new Vector2(
            BagPageLayout.GridWidth(pageColumns), BagPageLayout.PageHeight(pageRows, _carryRows));
        var open = new GridSize(bag.GridWidth, bag.GridHeight);
        foreach (var (column, row) in BagPageLayout.LockedCells(pageColumns, pageRows, bag.CarryCount, open))
        {
            var locked = HudPlace.Picture(_slotLocked, "kit/slot_locked");
            locked.Name = $"Locked_{column}_{row}";
            locked.MouseFilter = MouseFilterEnum.Ignore;
            locked.Position = At(BagPageLayout.CellOrigin(column, row, _carryRows));
            _lockedLayer.AddChild(locked);
        }

        for (var i = 0; i < bag.CarryCount + bag.SlotCount; i++)
        {
            var (column, row) = BagPage.PositionOf(bag, i);
            var origin = BagPageLayout.CellOrigin(column, row, _carryRows);
            _cells.Add(Build(i, origin));
            if (i < bag.CarryCount)
            {
                AddCarryNumber(i, origin);
            }
        }
    }

    /// <summary>页上几列：网格照背包各级里最宽的那一级，随身栏那一排比它宽时照随身栏那一排（<see cref="BagPageLayout.PageColumns"/>）。</summary>
    private int PageColumns() => BagPageLayout.PageColumns(_source.Bounds.Width, _source.Bag().CarryCount);

    /// <summary>随身栏那一格左上角写它是第几格：写在每一块上面，那一格有东西时也看得见。</summary>
    private void AddCarryNumber(int index, PixelPoint origin)
    {
        var holder = new Control
        {
            Name = $"Carry{index}",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = At(origin),
            Size = new Vector2(UIMetrics.Cell, UIMetrics.Cell),
        };
        _numberLayer.AddChild(holder);
        var key = new MiniText(_art, MiniText.Corner.TopLeft)
        {
            Name = "CarryNumber",
            Text = (index + 1).ToString(CultureInfo.InvariantCulture),
        };
        holder.AddChild(key);
        key.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, HudLayout.CellCornerInset);
    }

    /// <summary>照背包的当前值重搭每一块：看得见的每一堆一块，大东西那一块是格子框拉开的大框，图放在正中。</summary>
    private void RebuildBlocks(IReadOnlyList<BagBlock> blocks)
    {
        foreach (var block in _blocks.Values)
        {
            _blockLayer.RemoveChild(block.Root);
            block.Root.QueueFree();
        }

        _blocks.Clear();
        foreach (var block in blocks)
        {
            _blocks[block.Index] = BuildBlock(block);
        }
    }

    /// <summary>
    /// 一块：格子框（拿起来的那一堆换成拿起来那一张）、悬停与焦点那一张（盖在格子框上，起先藏着）、稀有度那一圈、图、
    /// 星记、件数。
    /// </summary>
    /// <remarks>
    /// 稀有度那一圈紧贴图，大的那几块把同一张件按九宫格拉开（设计仓 production/界面绘制约定.md）。件数在右下、星记在右上
    /// （<see cref="CellStarMark"/>），随身栏的格号在左上，三个角各放一样。
    /// </remarks>
    private Block BuildBlock(BagBlock block)
    {
        var size = BagPageLayout.BlockSize(block.Width, block.Height);
        var root = new Control
        {
            Name = $"Block{block.Index}",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = At(BagPageLayout.CellOrigin(block.Column, block.Row, _carryRows)),
            Size = new Vector2(size.Width, size.Height),
        };
        _blockLayer.AddChild(root);

        var frame = Stretched(_frame, "Frame", Vector2.Zero, root.Size);
        root.AddChild(frame);

        // 悬停与焦点那一态是一整张格子框：盖在格子框上、压在图下面，起先藏着。
        var focus = Stretched(_hoverFrame, "Focus", Vector2.Zero, root.Size);
        focus.Visible = false;
        root.AddChild(focus);

        var picture = BagPageLayout.PictureSize(block.Width, block.Height);
        var offset = At(BagPageLayout.PictureOffset(block.Width, block.Height));
        var ring = new Vector2(UIMetrics.CellInset, UIMetrics.CellInset);
        var rarity = Stretched(
            _rarityRing, "Rarity", offset - ring, new Vector2(picture.Width, picture.Height) + (2 * ring));
        rarity.Modulate = ColorOf(block.Content.RarityColor);
        root.AddChild(rarity);

        var look = _source.Icons(block.Content.ItemId);
        if (look.Texture is { } texture)
        {
            root.AddChild(new TextureRect
            {
                Name = "Icon",
                StretchMode = TextureRect.StretchModeEnum.Keep,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = offset,
                Size = new Vector2(picture.Width, picture.Height),
                Texture = texture,
            });
        }
        else
        {
            // 图还是「暂无」：在图那一块上居中写那一样名字的第一个字（口径见 IconPlaceholder）。字体与字色跟游戏菜单的主题走，
            // 这里不设：深色的格子底上配浅色的正文字，那一对在主题里。
            root.AddChild(new Label
            {
                Name = "Placeholder",
                Text = look.Placeholder,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = offset,
                Size = new Vector2(picture.Width, picture.Height),
            });
        }

        if (block.Content.Stars is { } stars && block.Content.StarColor is { } starColor)
        {
            CellStarMark.Add(root, _art, size.Width, stars, ColorOf(starColor));
        }

        if (block.Content.ShowsCount)
        {
            var count = new MiniText(_art, MiniText.Corner.BottomRight)
            {
                Name = "Count",
                Text = block.Content.Count.ToString(CultureInfo.InvariantCulture),
            };
            root.AddChild(count);
            count.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, HudLayout.CellCornerInset);
        }

        return new Block(block, root, frame, focus);
    }

    /// <summary>
    /// 一格：按钮本身不画东西（各态都是空的样式盒），管点与焦点；上面叠一张格子框与悬停那一张，那一格被一块盖着时都收起来，
    /// 由那一块画。
    /// </summary>
    private Cell Build(int index, PixelPoint origin)
    {
        var button = new Button
        {
            Name = $"Slot{index}",
            FocusMode = FocusModeEnum.All,
            Position = At(origin),
            CustomMinimumSize = new Vector2(UIMetrics.Cell, UIMetrics.Cell),
        };
        foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"])
        {
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        CursorSkin.ApplyButtonShape(button);

        _cellLayer.AddChild(button);

        var slot = HudPlace.Picture(_slotNormal, "kit/slot_normal");
        slot.Name = "Slot";
        button.AddChild(slot);

        var focus = HudPlace.Picture(_slotFocus, "kit/slot_focus");
        focus.Name = "Focus";
        focus.Visible = false;
        button.AddChild(focus);

        var cell = new Cell(button, slot, focus);

        // 鼠标指着与焦点停着是同一个样子；两样都离开了才收起。右边那一列与放下之前的预览跟着换。
        button.FocusEntered += () =>
        {
            _focused = index;
            ShowFocus();
            ShowSelection();
        };
        button.FocusExited += () =>
        {
            if (_focused == index)
            {
                _focused = null;
            }

            ShowFocus();
            ShowSelection();
        };
        button.MouseEntered += () =>
        {
            _hovered = index;
            cell.Hovered = true;
            ShowFocus();
            ShowSelection();
        };
        button.MouseExited += () =>
        {
            if (_hovered == index)
            {
                _hovered = null;
            }

            cell.Hovered = false;
            ShowFocus();
            ShowSelection();
        };
        button.Pressed += () => Press(index);
        button.GuiInput += @event => OnCellInput(index, @event);

        return cell;
    }

    /// <summary>
    /// 焦点停在一格上按十字键：照规则层那一份走（<see cref="BagPageFocus"/>）；那一边网格里没有了，才去网格外面找。
    /// </summary>
    /// <remarks>
    /// 这一下一律收下：引擎先把事件交给焦点所在的那个控件，没人收才照它自己那一套挪（引擎源码 scene/main/viewport.cpp 的
    /// _gui_input_event），不收的话一下会走两步。
    /// </remarks>
    private void OnCellInput(int index, InputEvent @event)
    {
        // 右键（手柄左面键）一格：弹出对那一堆能做的那几项。这一下也收下，不再往下落。
        if (_router.IsPressedBy(InputActions.ItemMenu, @event))
        {
            _cells[index].Button.AcceptEvent();
            ShowItemMenu(index, byPointer: @event is InputEventMouse);
            return;
        }

        if (DirectionOf(@event) is not { } direction)
        {
            return;
        }

        var here = _cells[index].Button;
        here.AcceptEvent();
        var focus = BagPageFocus.Of(_source.Bag(), _held);
        var next = focus.Next(index, direction) is { } at
            ? _cells[at].Button
            : OutsideGrid(_cells[focus.EdgeToward(index, direction)].Button, direction);

        // 走不出去就停在原处。鼠标点出来、没画的焦点这一下亮出来：按了十字键总得看得见停在哪，引擎自己的找法也这样。
        // 焦点没换到别的控件上，引擎不发进出焦点的信号，所以这里自己重画。
        var target = next ?? here;
        var wasShown = here.HasFocus(ignoreHiddenFocus: true);
        target.GrabFocus();
        if (target == here && !wasShown)
        {
            ShowFocus();
            ShowSelection();
        }
    }

    /// <summary>这一下是往哪边挪焦点；不是就是 <c>null</c>。</summary>
    /// <remarks>
    /// 与引擎挪焦点同一个判法（同上那一处）：按住不放时的连发也算；绑到摇杆上的话只认推过去的那一下，推着不放会一直来事件。
    /// 现在四个方向只绑了十字键，摇杆那一支留着，是给改键（设计仓台账 UI-25）把方向绑到摇杆上的时候。
    /// </remarks>
    private FocusDirection? DirectionOf(InputEvent @event)
    {
        foreach (var (action, direction) in Directions)
        {
            var pressed = @event is InputEventJoypadMotion
                ? @event.IsActionPressed(action) && _router.IsJustPressedBy(action, @event)
                : @event.IsActionPressed(action, allowEcho: true, exactMatch: true);
            if (pressed)
            {
                return direction;
            }
        }

        return null;
    }

    /// <summary>那一边网格里没有了：交给引擎找网格外面的那一个（顶上那一行按钮），找不到就停在原处。</summary>
    /// <param name="from">从哪一格找：现在这一样朝那一边的边上、对着玩家这一行（列）的那一格（<see cref="BagPageFocus.EdgeToward"/>）。</param>
    /// <param name="direction">往哪边。</param>
    /// <remarks>
    /// 从这一格找，找到的才挨着玩家这一行（列）。找到的若还是网格里的一格（只有一半在那一边的那一块），就改从整张网格找：
    /// 网格里的格全在它里面，一格都挑不上。
    /// 找到的那一个要整个在网格那一边才算：网格左、右、下三边外面没有能停的东西，引擎会去斜上方挑一个按钮，
    /// 实测按右会跳到顶上那一行最右边的按钮。所以那三边按出去停在原处，只有往上走得到顶上那一行。
    /// </remarks>
    private Control? OutsideGrid(Button from, FocusDirection direction)
    {
        var side = direction switch
        {
            FocusDirection.Left => Side.Left,
            FocusDirection.Up => Side.Top,
            FocusDirection.Right => Side.Right,
            FocusDirection.Down => Side.Bottom,
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "方向键只有上下左右"),
        };
        var next = from.FindValidFocusNeighbor(side);
        if (next is not null && _cellLayer.IsAncestorOf(next))
        {
            next = _grid.FindValidFocusNeighbor(side);
        }

        return next is not null && LiesToward(next, direction) ? next : null;
    }

    /// <summary>这一个是不是整个在网格的那一边：往上是它的下边不低于网格的上边，其余三边同理。</summary>
    private bool LiesToward(Control other, FocusDirection direction)
    {
        var grid = _grid.GetGlobalRect();
        var rect = other.GetGlobalRect();
        return direction switch
        {
            FocusDirection.Left => rect.End.X <= grid.Position.X,
            FocusDirection.Up => rect.End.Y <= grid.Position.Y,
            FocusDirection.Right => rect.Position.X >= grid.End.X,
            FocusDirection.Down => rect.Position.Y >= grid.End.Y,
            _ => false,
        };
    }

    /// <summary>
    /// 拿起来的那一块换成拿起来那一张格子框，丢弃跟着它灰与不灰；右边那一列拿着东西时写手上那一堆，不然写指着、停着的那一堆；
    /// 手上那一堆跟着指着的那一格走。
    /// </summary>
    private void ShowSelection()
    {
        var heldBlock = _held is { } held && held < _anchorOf.Length ? _anchorOf[held] : null;
        foreach (var (index, block) in _blocks)
        {
            Dress(block.Frame, index == heldBlock ? _heldFrame : _frame);
        }

        _discard.Disabled = _held is null;
        CursorSkin.ApplyButtonShape(_discard);

        var slot = _held ?? _hovered ?? ShownFocus;
        if (slot is { } at && at < _cells.Count && _anchorOf[at] is { } anchor && ContentAt(at) is { } content)
        {
            // 在同一堆的几格之间挪不重写：重写会把那一块滚回最上面。
            if (_shown is not { } shown || shown.Anchor != anchor || shown.Content != content)
            {
                _shown = (anchor, content);
                ShowDetail(BagPage.DetailOf(content, _source.Bag().Items, _text));
            }
        }
        else if (_shown is not null)
        {
            _shown = null;
            ShowDetail(null);
        }

        ShowHeld();
    }

    /// <summary>右边那一列：写这一堆是什么；<c>null</c> 时整列空着（什么都没指着、停着或拿着）。</summary>
    private void ShowDetail(BagDetail? detail)
    {
        _detailHeader.Visible = detail is not null;
        _detailBody.Visible = detail is not null;
        if (detail is null)
        {
            return;
        }

        _detailName.Text = detail.Name;
        _detailKind.Text = detail.KindLine;
        _detailStars.Show(detail.Stars, detail.StarColor);
        _detailBody.ShowParagraphs(detail.Paragraphs.Select(paragraph => (IEnumerable<string>)[paragraph]));
    }

    /// <summary>
    /// 手上那一堆画在哪：指着一格（鼠标指着，或者画出来的焦点停着）时，那一块整块挪到要落的地方，原来那几格空出来；
    /// 那一块一直是拿起来那一张格子框，放不下就在它四角画叉（形状不同，不只换颜色）。大东西指着随身栏那一排时它待在原处，
    /// 只在指着的那一格画叉。没指着格子、指着拿起时点的那一格（点下去是放回去），或者手上没东西时，每一块都在自己原处。
    /// </summary>
    /// <remarks>
    /// 要落在哪判在规则层（<see cref="BagPage.DropPreviewOf"/>）：拿起时点的那一格对着指着的那一格，会出网格时往里挪，
    /// 所以那一块永远画在网格里。挪的只是画出来的那一块，背包一格没动，点下去才挪（<see cref="Press"/>），落的就是画的那一处。
    /// 那一块不接鼠标，盖在别的格子上也点得到底下那一格。
    /// </remarks>
    private void ShowHeld()
    {
        _blockedMarks.Visible = false;
        foreach (var block in _blocks.Values)
        {
            block.Root.Position = At(BagPageLayout.CellOrigin(block.Shape.Column, block.Shape.Row, _carryRows));
        }

        foreach (var cell in _cells)
        {
            cell.Slot.Visible = !cell.Covered;
        }

        var pointed = _hovered ?? ShownFocus;
        if (_held is not { } held || held >= _anchorOf.Length || _anchorOf[held] is not { } anchor
            || !_blocks.TryGetValue(anchor, out var heldBlock))
        {
            return;
        }

        heldBlock.Focus.Visible = false;
        if (pointed is not { } at || at >= _cells.Count
            || BagPage.DropPreviewOf(_source.Bag(), held, at) is not { } target)
        {
            return;
        }

        var origin = At(BagPageLayout.CellOrigin(target.Column, target.Row, _carryRows));
        if (!target.StaysHome)
        {
            // 原来那几格空出来，那一块挪到要落的地方、画在别的块上面。
            for (var i = 0; i < _cells.Count && i < _anchorOf.Length; i++)
            {
                if (_anchorOf[i] == anchor)
                {
                    _cells[i].Slot.Visible = true;
                }
            }

            heldBlock.Root.Position = origin;
            _blockLayer.MoveChild(heldBlock.Root, _blockLayer.GetChildCount() - 1);
        }

        if (!target.Fits)
        {
            var size = BagPageLayout.BlockSize(target.Width, target.Height);
            var inset = new Vector2(BagPageLayout.PreviewInset, BagPageLayout.PreviewInset);
            _blockedMarks.Position = origin + inset;
            _blockedMarks.Size = new Vector2(size.Width, size.Height) - (2 * inset);
            _blockedMarks.Visible = true;
        }
    }

    /// <summary>
    /// 悬停与焦点那一态：焦点停着或鼠标指着就换成那一张格子框；指着的那一格被一块盖着时换的是那一整块。拿着东西时都不换，
    /// 跟着走的那一块就是指着哪里（<see cref="ShowHeld"/>）。
    /// </summary>
    private void ShowFocus()
    {
        var holding = _held is not null;
        var pointedBlocks = new HashSet<int>();
        for (var i = 0; i < _cells.Count; i++)
        {
            var cell = _cells[i];
            var pointed = !holding && (cell.Hovered || cell.Button.HasFocus(ignoreHiddenFocus: true));
            cell.Focus.Visible = pointed && !cell.Covered;
            if (pointed && cell.Covered && i < _anchorOf.Length && _anchorOf[i] is { } at)
            {
                pointedBlocks.Add(at);
            }
        }

        foreach (var (index, block) in _blocks)
        {
            block.Focus.Visible = pointedBlocks.Contains(index);
        }
    }

    /// <summary>
    /// 焦点停着的那一格，只算画出来的焦点：鼠标点出来的那一下引擎不画，也就不算停着（见类注释）；焦点不在格子上是 <c>null</c>。
    /// </summary>
    private int? ShownFocus =>
        _focused is { } at && at < _cells.Count && _cells[at].Button.HasFocus(ignoreHiddenFocus: true) ? at : null;

    /// <summary>页上第 <paramref name="index"/> 格被哪一堆盖着、画的是什么；空着是 <c>null</c>。</summary>
    private BagCell? ContentAt(int index) =>
        index < _anchorOf.Length && _anchorOf[index] is { } at && _blocks.TryGetValue(at, out var block)
            ? block.Shape.Content
            : null;

    /// <summary>格子那一片里的一层：跟着那一片一样大，自己不接鼠标。</summary>
    private Control Layer(string name)
    {
        var layer = new Control { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        _grid.AddChild(layer);
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        return layer;
    }

    /// <summary>取一张拉得开的件；缺图当场报，说清缺哪一张。</summary>
    private static NinePiece Nine(NinePiece? piece, string name)
    {
        _ = HudPlace.Piece(piece?.Texture, name);
        return piece!;
    }

    /// <summary>一张按九宫格拉开的件，边距照素材资源里那一格。</summary>
    private static NinePatchRect Stretched(NinePiece piece, string name, Vector2 position, Vector2 size)
    {
        var rect = new NinePatchRect { Name = name, MouseFilter = MouseFilterEnum.Ignore, Position = position, Size = size };
        Dress(rect, piece);
        return rect;
    }

    /// <summary>换一张件：图与九宫格边距一起换。</summary>
    private static void Dress(NinePatchRect rect, NinePiece piece)
    {
        rect.Texture = piece.Texture;
        rect.PatchMarginLeft = piece.Left;
        rect.PatchMarginTop = piece.Top;
        rect.PatchMarginRight = piece.Right;
        rect.PatchMarginBottom = piece.Bottom;
    }

    private static Vector2 At(PixelPoint point) => new(point.X, point.Y);

    /// <summary>档位声明的显示色是色板里一项的名字；载入物品时核过在色板里，取不到就是读的不是同一份色板。</summary>
    private Color ColorOf(string entry) =>
        _source.Palette.Entries.TryGetValue(entry, out var color)
            ? PixelTheme.ToColor(color)
            : throw new InvalidOperationException($"色板里没有「{entry}」—— 物品载入时应当已经核过");

    private static HBoxContainer Row(Container column, string name)
    {
        var row = new HBoxContainer { Name = name };
        row.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        column.AddChild(row);
        return row;
    }

    private static Button TextButton(HBoxContainer row, string name, string text)
    {
        var button = new Button { Name = name, Text = text, FocusMode = FocusModeEnum.All };
        CursorSkin.ApplyButtonShape(button);
        row.AddChild(button);
        return button;
    }

    private sealed class Cell(Button button, TextureRect slot, TextureRect focus)
    {
        public Button Button { get; } = button;
        public TextureRect Slot { get; } = slot;
        public TextureRect Focus { get; } = focus;
        public bool Hovered { get; set; }
        public bool Covered { get; set; }
    }

    private sealed class Block(BagBlock shape, Control root, NinePatchRect frame, NinePatchRect focus)
    {
        public BagBlock Shape { get; } = shape;
        public Control Root { get; } = root;
        public NinePatchRect Frame { get; } = frame;
        public NinePatchRect Focus { get; } = focus;
    }
}
