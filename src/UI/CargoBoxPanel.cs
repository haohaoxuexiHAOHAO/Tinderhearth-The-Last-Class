using System.Globalization;
using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>货物箱那一页从哪读、拿不过去时找谁说、拿过去之后告诉谁。基地那片地在就绪时备好，货物箱头一回打开时取。</summary>
/// <param name="World">现在那一份世界：货物箱与主角的背包都在它上面。每次打开现读：睡一觉之后世界状态换了一份。</param>
/// <param name="Items">在册的物品与两条轴的档位：名字、占地与格子上的稀有度框都从这里读。</param>
/// <param name="Icons">按物品标识与品质取图标。</param>
/// <param name="Palette">色板：稀有度框与品质点按档位声明的显示色染。</param>
/// <param name="Notify">拿不过去的那一下屏上出一行字（即时提示）。</param>
/// <param name="Changed">拿了东西进背包之后叫一声：屏幕上的随身栏画的是背包上那一排，要跟着重画。</param>
public sealed record CargoBoxSource(
    Func<WorldState> World, ItemCatalog Items, ItemIconResolver Icons, Palette Palette, Action<string> Notify, Action Changed);

/// <summary>
/// 家旁边的货物箱那一页：一圈厚框、一块浅底，页顶左边写这是哪儿、右边写手上或指着的那一堆；下面左边是箱里的网格，右边是背包。
/// 点箱里一堆拿起来，再点背包里一处放下，就拿过去了。
/// </summary>
/// <remarks>
/// 写什么、箱里的东西摆在哪判在规则层（<see cref="CargoBoxPage"/>），拿过去动什么判在 <see cref="CargoTaking"/>，怎么排在
/// <see cref="CargoBoxLayout"/>；本类只把它们翻成节点，不设一个颜色：格子、厚框、亮边与细滚动条都是作者画的件，与背包页同一套。
/// 这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。
///
/// 箱里一堆是一个按钮，照占地占一块；第一下拿起那一堆（它的格子框换成亮一档的那一张），点回它是放下，点另一堆是换成拿那一堆。
/// 拿着时点背包里一格：拿过去了就放下手上那一堆、照新的箱里与背包重画；拿不过去什么都不动、手上照旧拿着，屏上一行字说为什么。
/// 手上没东西时点背包里的格子什么都不做：背包里挪东西在背包页，这一页没有往箱里放的入口（设计仓 design/背包系统.md 的「满了怎么办」）。
/// 背包那一边一格一个按钮，与背包页同一个排法，只画这一级开了的格子。
///
/// 箱里看得见的那几行放不下时按整行滚：滚轮一格一行，拖右边那根细条也行，焦点走到看不见的那几行时跟着滚（<see cref="LineScroll"/>）。
/// 鼠标指着与焦点停着是同一个样子（一圈亮边），只算画出来的焦点，与背包页同一个口径。
///
/// 由代码搭、登记到界面根上，经导航栈开关，开着时世界停着，按返回关掉。每次打开之前照世界的当前值重画（<see cref="Refresh"/>）。
/// </remarks>
public sealed partial class CargoBoxPanel : Control
{
    /// <summary>货物箱那一页是哪一个界面：挂在面板那一层，动的是背包与货物箱，归操作类。</summary>
    public static readonly UISurface Surface = new("cargo_box", UILayer.Panel, SurfaceKind.Manage);

    private readonly UIArt _art;
    private readonly TextCatalog _text;
    private readonly CargoBoxSource _source;
    private readonly Label _status;
    private readonly Control _boxClip;
    private readonly Control _boxRows;
    private readonly Control _boxSlotLayer;
    private readonly Control _boxBlockLayer;
    private readonly Control _bar;
    private readonly NinePatchRect _track;
    private readonly NinePatchRect _knob;
    private readonly int _minKnob;
    private readonly Control _bagGrid;
    private readonly Control _bagCellLayer;
    private readonly Control _bagBlockLayer;
    private readonly Texture2D _slotNormal;
    private readonly Texture2D _slotFocus;
    private readonly NinePiece _frame;
    private readonly NinePiece _heldFrame;
    private readonly NinePiece _focusRing;
    private readonly NinePiece _rarityRing;
    private readonly List<BoxBlock> _boxBlocks = [];
    private readonly List<BagSlot> _bagSlots = [];
    private readonly Dictionary<int, Block> _bagBlocks = [];
    private int?[] _anchorOf = [];
    private int _bagColumns;
    private int _bagRows;
    private int _carryRows;
    private int _rows = 1;
    private int _top;
    private bool _dragging;
    private int? _held;
    private int? _hoveredBox;
    private int? _hoveredBag;

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源：格子各态、几样框与细滚动条从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、拿不过去时找谁说、拿过去之后告诉谁。</param>
    /// <param name="theme">像素主题：这一页不在游戏菜单下面，由搭它的那一方给。</param>
    public CargoBoxPanel(UIArt art, TextCatalog text, CargoBoxSource source, Theme theme)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _frame = Nine(art.KitSlotNormal, "kit/slot_normal");
        _heldFrame = Nine(art.KitSlotHeld, "kit/slot_held");
        _focusRing = Nine(art.KitSlotFocus, "kit/slot_focus");
        _rarityRing = Nine(art.KitRarityEdge, "kit/rarity_edge");
        _slotNormal = _frame.Texture!;
        _slotFocus = _focusRing.Texture!;
        Name = "CargoBox";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.GameMenuFrame,
            CustomMinimumSize = new Vector2(CargoBoxLayout.FrameWidth, CargoBoxLayout.FrameHeight),
        };
        center.AddChild(frame);

        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        // 这几块的高与间距跟 CargoBoxLayout 逐项对应：页顶一行、隔一组、下面两块各是一行名字、组内那一段、一块厚框。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", CargoBoxLayout.HeaderGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        column.AddChild(header);
        var title = Text(header, "Title", PixelTheme.PaperLabel);
        title.Text = _text[CargoBoxPage.TitleKey];
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status = Text(header, "Status", PixelTheme.PaperLabel);

        var body = new HBoxContainer { Name = "Body" };
        body.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        column.AddChild(body);

        // 左边：箱里看得见的那几行裁在一块里，右边一直留着细滚动条那一列。
        var boxFrame = GridFrame(body, "Box", _text[CargoBoxPage.BoxKey]);
        var boxArea = new HBoxContainer { Name = "Area", SizeFlagsVertical = SizeFlags.ShrinkBegin };
        boxArea.AddThemeConstantOverride("separation", LineScroll.BarGap);
        boxFrame.AddChild(boxArea);
        _boxClip = new Control
        {
            Name = "Clip",
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(BagPageLayout.GridWidth(CargoBoxLayout.Columns), CargoBoxLayout.BoxViewHeight),
        };
        boxArea.AddChild(_boxClip);
        _boxRows = new Control { Name = "Rows", MouseFilter = MouseFilterEnum.Ignore };
        _boxClip.AddChild(_boxRows);
        _boxSlotLayer = Layer(_boxRows, "Slots");
        _boxBlockLayer = Layer(_boxRows, "Blocks");
        _boxClip.GuiInput += OnBoxInput;

        _bar = new Control
        {
            Name = "Bar",
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(LineScroll.BarWidth, CargoBoxLayout.BoxViewHeight),
        };
        boxArea.AddChild(_bar);
        _track = HudPlace.Stretch(art.KitScrollSlimTrack, "kit/scroll_slim_track", NinePatchRect.AxisStretchMode.Stretch);
        _track.Name = "Track";
        _bar.AddChild(_track);
        _track.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _knob = HudPlace.Stretch(art.KitScrollSlimKnob, "kit/scroll_slim_knob", NinePatchRect.AxisStretchMode.Stretch);
        _knob.Name = "Knob";
        _bar.AddChild(_knob);
        _minKnob = _knob.PatchMarginTop + _knob.PatchMarginBottom;
        _bar.GuiInput += OnBarInput;

        // 右边：背包这一级，随身栏那一排在上，隔一组是网格。
        var bagFrame = GridFrame(body, "Bag", _text[CargoBoxPage.BagKey]);
        _bagGrid = new Control { Name = "Grid", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        bagFrame.AddChild(_bagGrid);
        _bagCellLayer = Layer(_bagGrid, "Cells");
        _bagBlockLayer = Layer(_bagGrid, "Blocks");

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>照世界的当前值重画箱里、背包与页顶那一句。打开之前调，拿过去之后也调。</summary>
    public void Refresh()
    {
        var world = _source.World();
        if (_held is { } held && held >= world.Cargo.Stacks.Count)
        {
            _held = null;
        }

        RebuildBox(world.Cargo);
        RebuildBag(world.Bag);
        ShowState();
    }

    // ── 按下去 ────────────────────────────────────────────────────────

    /// <summary>点箱里一堆：手上没东西就拿起它，拿着的就是它就放下，拿着别的就换成拿它。</summary>
    private void PressBox(int stack)
    {
        _held = _held == stack ? null : stack;
        ShowState();
    }

    /// <summary>
    /// 点背包里一格：拿着箱里一堆就拿过去。拿过去了放下手上那一堆、重画；拿不过去什么都不动、手上照旧拿着，屏上一行字说为什么。
    /// 手上没东西时什么都不做。
    /// </summary>
    private void PressBag(int index)
    {
        if (_held is not { } held)
        {
            return;
        }

        var world = _source.World();
        var stack = world.Cargo.Stacks[held];
        var place = BagControls.PlaceOf(world.Bag, index);
        var result = CargoTaking.Take(world, held, place);
        if (CargoBoxPage.RefusalLine(result, world.Bag, stack, _text) is { } line)
        {
            _source.Notify(line);
            GD.Print("[货物箱] 箱里第 ", held + 1, " 堆 ", stack.ItemId, "×", stack.Count, " 没拿进背包", place, "：", line);
            return;
        }

        var left = result == CargoTakeResult.PartlyTaken ? $"，箱里还剩 {world.Cargo.Stacks[held].Count} 件" : "";
        GD.Print("[货物箱] 箱里第 ", held + 1, " 堆 ", stack.ItemId, "×", stack.Count, " 拿进了背包", place, left);
        _held = null;
        _source.Changed();
        Refresh();
    }

    /// <summary>滚轮在箱里那一块上：吃掉这一下，按整行滚。</summary>
    /// <remarks>格子上的按钮不收滚轮，那一下照引擎的规矩往上交到这一块。引擎对竖滚轮的按下与松开各发一下，两下都吃，理由同 <see cref="LineScrollText"/>。</remarks>
    private void OnBoxInput(InputEvent @event)
    {
        if (WheelNotches(@event) is { } notches)
        {
            _boxClip.AcceptEvent();
            ScrollTo(LineScroll.Wheel(_top, notches, _rows, CargoBoxLayout.VisibleRows));
        }
    }

    /// <summary>细滚动条那一列：滚轮也滚，按住左键拖钮（点在槽上，钮的中间跳到那一点）。都停在整行上。</summary>
    private void OnBarInput(InputEvent @event)
    {
        if (WheelNotches(@event) is { } notches)
        {
            _bar.AcceptEvent();
            ScrollTo(LineScroll.Wheel(_top, notches, _rows, CargoBoxLayout.VisibleRows));
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _bar.AcceptEvent();
                _dragging = press.Pressed && LineScroll.BarShown(_rows, CargoBoxLayout.VisibleRows);
                if (_dragging)
                {
                    ScrollTo(TopAt(press.Position.Y));
                }

                break;
            case InputEventMouseMotion motion when _dragging:
                _bar.AcceptEvent();
                ScrollTo(TopAt(motion.Position.Y));
                break;
        }
    }

    private int TopAt(float y) => LineScroll.TopAt(y, _rows, CargoBoxLayout.VisibleRows, _minKnob, UIMetrics.Cell);

    /// <summary>滚到最上面是第 <paramref name="top"/> 行，限在能滚的范围里。</summary>
    private void ScrollTo(int top)
    {
        _top = LineScroll.Clamp(top, _rows, CargoBoxLayout.VisibleRows);
        _boxRows.Position = new Vector2(0, -_top * UIMetrics.Cell);
        SyncBar();
    }

    /// <summary>滚轮这一下滚几格：按下那一下往下为 1、往上为 -1，松开那一下是 0。不是竖着的滚轮是 <c>null</c>。</summary>
    private static int? WheelNotches(InputEvent @event) => @event switch
    {
        InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } => 0,
        InputEventMouseButton { ButtonIndex: MouseButton.WheelDown } => 1,
        InputEventMouseButton { ButtonIndex: MouseButton.WheelUp } => -1,
        _ => null,
    };

    /// <summary>照现在几行、滚到哪摆条：放得下时槽与钮都藏起来，那一列空着。</summary>
    private void SyncBar()
    {
        var shown = LineScroll.BarShown(_rows, CargoBoxLayout.VisibleRows);
        _track.Visible = shown;
        _knob.Visible = shown;
        if (!shown)
        {
            return;
        }

        var (offset, length) = LineScroll.Knob(_top, _rows, CargoBoxLayout.VisibleRows, _minKnob, UIMetrics.Cell);
        _knob.Position = new Vector2(0, offset);
        _knob.Size = new Vector2(LineScroll.BarWidth, length);
    }

    /// <summary>显示时把焦点放在箱里第一堆上，箱里空着就放在背包第一格：手柄靠焦点走，没有起点就走不动。藏起来时放下手上那一堆。</summary>
    /// <remarks>推迟到这一帧末尾：这一页刚由导航栈显出来，这一刻排版还没跟上（与委托板同一个做法）。</remarks>
    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
        {
            Forget();
            return;
        }

        Callable.From(() =>
        {
            Button? first = _boxBlocks.Count > 0 ? _boxBlocks[0].Button : _bagSlots.FirstOrDefault()?.Button;
            if (first is not null && IsInstanceValid(first) && first.IsVisibleInTree())
            {
                first.GrabFocus();
            }
        }).CallDeferred();
    }

    /// <summary>放下手上那一堆，忘掉指着哪一格：合上这一页时走这里。拿起来只是界面上的一个记号，什么都没挪。</summary>
    private void Forget()
    {
        _held = null;
        _hoveredBox = null;
        _hoveredBag = null;
        _dragging = false;
        if (_bagSlots.Count > 0 || _boxBlocks.Count > 0)
        {
            ShowState();
        }
    }

    // ── 搭格子 ────────────────────────────────────────────────────────

    /// <summary>照箱里的当前值重搭：每一行的格子底，每一堆一块按钮；东西多了往下多一行，滚到的那一行限在能滚的范围里。</summary>
    private void RebuildBox(CargoBox box)
    {
        foreach (var layer in (Control[])[_boxSlotLayer, _boxBlockLayer])
        {
            foreach (var child in layer.GetChildren())
            {
                layer.RemoveChild(child);
                child.QueueFree();
            }
        }

        _boxBlocks.Clear();
        _hoveredBox = null;
        var blocks = CargoBoxPage.BlocksOf(box, _source.Items);
        _rows = CargoBoxPage.RowsOf(blocks);
        _boxRows.Size = new Vector2(BagPageLayout.GridWidth(CargoBoxLayout.Columns), BagPageLayout.GridHeight(_rows));
        for (var row = 0; row < _rows; row++)
        {
            for (var column = 0; column < CargoBoxLayout.Columns; column++)
            {
                var slot = HudPlace.Picture(_slotNormal, "kit/slot_normal");
                slot.Name = $"Slot_{column}_{row}";
                slot.MouseFilter = MouseFilterEnum.Ignore;
                slot.Position = At(BagPageLayout.CellOrigin(column, row, carryRows: 0));
                _boxSlotLayer.AddChild(slot);
            }
        }

        foreach (var block in blocks)
        {
            _boxBlocks.Add(BuildBoxBlock(block));
        }

        ScrollTo(_top);
    }

    /// <summary>箱里一堆：一个整块那么大的按钮管点与焦点，上面叠格子框、稀有度那一圈、图、品质点、件数与焦点那一圈。</summary>
    private BoxBlock BuildBoxBlock(CargoBlock block)
    {
        var size = BagPageLayout.BlockSize(block.Width, block.Height);
        var button = new Button
        {
            Name = $"Stack{block.Stack}",
            FocusMode = FocusModeEnum.All,
            Position = At(BagPageLayout.CellOrigin(block.Column, block.Row, carryRows: 0)),
            CustomMinimumSize = new Vector2(size.Width, size.Height),
            Size = new Vector2(size.Width, size.Height),
        };
        Plain(button);
        _boxBlockLayer.AddChild(button);
        var (frame, focus) = Dress(button, block.Width, block.Height, block.Content);
        var built = new BoxBlock(block, button, frame, focus);

        button.Pressed += () => PressBox(block.Stack);
        button.MouseEntered += () =>
        {
            _hoveredBox = block.Stack;
            ShowState();
        };
        button.MouseExited += () =>
        {
            if (_hoveredBox == block.Stack)
            {
                _hoveredBox = null;
            }

            ShowState();
        };
        button.FocusEntered += () =>
        {
            // 手柄的焦点走到看不见的那几行上：滚到看得见它。
            ScrollTo(CargoBoxLayout.Follow(_top, block.Row, block.Height, _rows));
            ShowState();
        };
        button.FocusExited += ShowState;
        return built;
    }

    /// <summary>
    /// 照背包的当前值重画：格数变了（升了级）就重搭格子，每一堆那一块每次都重搭。页上的号与背包页一样：先随身栏那一排、再网格。
    /// </summary>
    private void RebuildBag(Bag bag)
    {
        var count = bag.CarryCount + bag.SlotCount;
        if (_bagSlots.Count != count || _bagColumns != bag.GridWidth || _bagRows != bag.GridHeight)
        {
            RebuildBagSlots(bag);
        }

        foreach (var block in _bagBlocks.Values)
        {
            _bagBlockLayer.RemoveChild(block.Root);
            block.Root.QueueFree();
        }

        _bagBlocks.Clear();
        foreach (var shape in BagPage.BlocksOf(bag))
        {
            var root = new Control
            {
                Name = $"Block{shape.Index}",
                MouseFilter = MouseFilterEnum.Ignore,
                Position = At(BagPageLayout.CellOrigin(shape.Column, shape.Row, _carryRows)),
            };
            var size = BagPageLayout.BlockSize(shape.Width, shape.Height);
            root.Size = new Vector2(size.Width, size.Height);
            _bagBlockLayer.AddChild(root);
            var (frame, focus) = Dress(root, shape.Width, shape.Height, shape.Content);
            _bagBlocks[shape.Index] = new Block(shape.Content, root, frame, focus);
        }

        _anchorOf = [.. Enumerable.Range(0, count).Select(i => BagPage.AnchorIndexOf(bag, i))];
        for (var i = 0; i < _bagSlots.Count; i++)
        {
            _bagSlots[i].Covered = _anchorOf[i] is not null;
        }
    }

    /// <summary>格数变了：清掉旧的格子，照这一级的大小重搭。指着的那一格不再算数。</summary>
    private void RebuildBagSlots(Bag bag)
    {
        // 先摘下来再释放：释放要等这一帧末尾，留着的话这一帧新旧两批会叠在一起。
        foreach (var slot in _bagSlots)
        {
            _bagCellLayer.RemoveChild(slot.Button);
            slot.Button.QueueFree();
        }

        _bagSlots.Clear();
        _hoveredBag = null;
        _bagColumns = bag.GridWidth;
        _bagRows = bag.GridHeight;
        _carryRows = BagPageLayout.CarryRows(bag.CarryCount, bag.GridWidth);
        var rows = BagPageLayout.PageRows(bag.GridHeight, bag.CarryCount, bag.GridWidth);
        _bagGrid.CustomMinimumSize = new Vector2(BagPageLayout.GridWidth(bag.GridWidth), BagPageLayout.PageHeight(rows, _carryRows));
        for (var i = 0; i < bag.CarryCount + bag.SlotCount; i++)
        {
            var (column, row) = BagPage.PositionOf(bag, i);
            _bagSlots.Add(BuildBagSlot(i, BagPageLayout.CellOrigin(column, row, _carryRows)));
        }
    }

    /// <summary>背包里一格：按钮本身不画东西，管点与焦点；上面叠一张格子底与焦点那一圈，那一格被一块盖着时都收起来，由那一块画。</summary>
    private BagSlot BuildBagSlot(int index, PixelPoint origin)
    {
        var button = new Button
        {
            Name = $"Slot{index}",
            FocusMode = FocusModeEnum.All,
            Position = At(origin),
            CustomMinimumSize = new Vector2(UIMetrics.Cell, UIMetrics.Cell),
        };
        Plain(button);
        _bagCellLayer.AddChild(button);

        var slot = HudPlace.Picture(_slotNormal, "kit/slot_normal");
        slot.Name = "Slot";
        button.AddChild(slot);
        var focus = HudPlace.Picture(_slotFocus, "kit/slot_focus");
        focus.Name = "Focus";
        focus.Visible = false;
        button.AddChild(focus);
        var built = new BagSlot(button, slot, focus);

        button.Pressed += () => PressBag(index);
        button.MouseEntered += () =>
        {
            _hoveredBag = index;
            ShowState();
        };
        button.MouseExited += () =>
        {
            if (_hoveredBag == index)
            {
                _hoveredBag = null;
            }

            ShowState();
        };
        button.FocusEntered += ShowState;
        button.FocusExited += ShowState;
        return built;
    }

    // ── 画 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 拿起的那一堆换成亮一档的格子框；鼠标指着、或者画出来的焦点停着的那一格亮那一圈（被一块盖着时亮的是那一整块）；
    /// 页顶那一句照手上与指着的那一堆写。鼠标指着的先算，没指着才算焦点。
    /// </summary>
    private void ShowState()
    {
        var world = _source.World();
        var (box, bag) = (_hoveredBox, _hoveredBag) switch
        {
            ({ } hovered, _) => ((int?)hovered, (int?)null),
            (null, { } hovered) => (null, hovered),
            _ => (FocusedBox(), FocusedBag()),
        };

        foreach (var block in _boxBlocks)
        {
            Wear(block.Frame, block.Shape.Stack == _held ? _heldFrame : _frame);
            block.Focus.Visible = block.Shape.Stack == box;
        }

        for (var i = 0; i < _bagSlots.Count; i++)
        {
            var slot = _bagSlots[i];
            slot.Slot.Visible = !slot.Covered;
            slot.Focus.Visible = i == bag && !slot.Covered;
        }

        var pointedBlock = bag is { } at && at < _anchorOf.Length ? _anchorOf[at] : null;
        foreach (var (index, block) in _bagBlocks)
        {
            block.Focus.Visible = index == pointedBlock;
        }

        var held = _held is { } stack && stack < world.Cargo.Stacks.Count ? world.Cargo.Stacks[stack] : (CargoStack?)null;
        BagCell? pointed = box is { } inBox
            ? _boxBlocks.FirstOrDefault(b => b.Shape.Stack == inBox)?.Shape.Content
            : pointedBlock is { } anchor && _bagBlocks.TryGetValue(anchor, out var under) ? under.Content : null;
        _status.Text = CargoBoxPage.StatusLine(held, pointed, world.Cargo.IsEmpty, _source.Items, _text);
    }

    /// <summary>箱里画出来的焦点停在哪一堆上；不在箱里、或者是鼠标点出来不画的那种，是 <c>null</c>。</summary>
    private int? FocusedBox() =>
        _boxBlocks.FirstOrDefault(b => IsInstanceValid(b.Button) && b.Button.HasFocus(ignoreHiddenFocus: true))?.Shape.Stack;

    /// <summary>背包那一边画出来的焦点停在哪一格上；不在那一边是 <c>null</c>。</summary>
    private int? FocusedBag()
    {
        var at = _bagSlots.FindIndex(s => s.Button.HasFocus(ignoreHiddenFocus: true));
        return at < 0 ? null : at;
    }

    /// <summary>
    /// 一块里的那几样：格子框、稀有度那一圈、图（图还是「暂无」时写名字的第一个字）、品质点、件数，最上面是焦点那一圈。
    /// 与背包页的一块同一个画法：大的那几块把同一张件按九宫格拉开，图放正中、不缩放。
    /// </summary>
    private (NinePatchRect Frame, NinePatchRect Focus) Dress(Control root, int width, int height, BagCell content)
    {
        var size = BagPageLayout.BlockSize(width, height);
        var whole = new Vector2(size.Width, size.Height);
        var frame = Stretched(_frame, "Frame", Vector2.Zero, whole);
        root.AddChild(frame);

        var picture = BagPageLayout.PictureSize(width, height);
        var pictureSize = new Vector2(picture.Width, picture.Height);
        var offset = At(BagPageLayout.PictureOffset(width, height));
        var ring = new Vector2(UIMetrics.CellInset, UIMetrics.CellInset);
        var rarity = Stretched(_rarityRing, "Rarity", offset - ring, pictureSize + (2 * ring));
        rarity.Modulate = ColorOf(content.RarityColor);
        root.AddChild(rarity);

        var look = _source.Icons(content.ItemId, content.QualityId);
        if (look.Texture is { } texture)
        {
            root.AddChild(new TextureRect
            {
                Name = "Icon",
                StretchMode = TextureRect.StretchModeEnum.Keep,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = offset,
                Size = pictureSize,
                Texture = texture,
            });
        }
        else
        {
            // 深色的格子底上配浅色的正文字，那一对在主题里，这里不设。
            root.AddChild(new Label
            {
                Name = "Placeholder",
                Text = look.Placeholder,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = offset,
                Size = pictureSize,
            });
        }

        if (content.QualityColor is { } quality)
        {
            var pipTexture = HudPlace.Piece(_art.KitPipLarge, "kit/pip_large");
            var pip = HudPlace.Picture(pipTexture, "kit/pip_large");
            pip.Name = "Pip";
            pip.Position = new Vector2(BagPageLayout.PipInset, size.Height - BagPageLayout.PipInset - pipTexture.GetHeight());
            pip.Modulate = ColorOf(quality);
            root.AddChild(pip);
        }

        if (content.ShowsCount)
        {
            var count = new MiniText(_art, MiniText.Corner.BottomRight)
            {
                Name = "Count",
                Text = content.Count.ToString(CultureInfo.InvariantCulture),
            };
            root.AddChild(count);
            count.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, HudLayout.CellCornerInset);
        }

        var focus = Stretched(_focusRing, "Focus", Vector2.Zero, whole);
        focus.Visible = false;
        root.AddChild(focus);
        return (frame, focus);
    }

    /// <summary>一块网格：上面一行名字，组内那一段，下面一块深色厚框，交回那一块厚框。</summary>
    private static PanelContainer GridFrame(Container body, string name, string label)
    {
        var column = new VBoxContainer { Name = name, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        column.AddThemeConstantOverride("separation", CargoBoxLayout.LabelGap);
        body.AddChild(column);
        Text(column, "Name", PixelTheme.PaperLabelSoft).Text = label;
        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.BagFrame,
            CustomMinimumSize = new Vector2(0, CargoBoxLayout.GridFrameHeight),
        };
        column.AddChild(frame);
        return frame;
    }

    /// <summary>按钮本身不画东西：各态都是空的样式盒，样子由叠在上面的件画；指针照可点的样子换。</summary>
    private static void Plain(Button button)
    {
        foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"])
        {
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        CursorSkin.ApplyButtonShape(button);
    }

    /// <summary>一片里的一层：跟着那一片一样大，自己不接鼠标。</summary>
    private static Control Layer(Control parent, string name)
    {
        var layer = new Control { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(layer);
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        return layer;
    }

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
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
        Wear(rect, piece);
        return rect;
    }

    /// <summary>换一张件：图与九宫格边距一起换。</summary>
    private static void Wear(NinePatchRect rect, NinePiece piece)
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

    private sealed class BoxBlock(CargoBlock shape, Button button, NinePatchRect frame, NinePatchRect focus)
    {
        public CargoBlock Shape { get; } = shape;
        public Button Button { get; } = button;
        public NinePatchRect Frame { get; } = frame;
        public NinePatchRect Focus { get; } = focus;
    }

    private sealed class BagSlot(Button button, TextureRect slot, TextureRect focus)
    {
        public Button Button { get; } = button;
        public TextureRect Slot { get; } = slot;
        public TextureRect Focus { get; } = focus;
        public bool Covered { get; set; }
    }

    private sealed class Block(BagCell content, Control root, NinePatchRect frame, NinePatchRect focus)
    {
        public BagCell Content { get; } = content;
        public Control Root { get; } = root;
        public NinePatchRect Frame { get; } = frame;
        public NinePatchRect Focus { get; } = focus;
    }
}
