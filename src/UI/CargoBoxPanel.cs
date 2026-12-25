using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 家旁边的货物箱那一页，也是战斗区域里留在原地的包裹那一页：一圈厚框、一块浅底，页顶左边写这是哪儿、右边写手上或指着的那一堆；
/// 下面左边是箱里（包裹里）的网格，右边是背包。点左边一堆拿起来，再点背包里一处放下，就拿过去了。
/// </summary>
/// <remarks>
/// 两处同一个摆法、同一个拿法（工作区根 desc/经营规则.md 的「背包与仓库」：宝藏、留在原地的包裹、货物箱到背包都是拿），
/// 东西在哪、拿进谁的背包、拿一次算不算一回合、写哪几句由搭它的那一方给（<see cref="TakePageSource"/>）。
/// 写什么、东西摆在哪判在规则层（<see cref="CargoBoxPage"/>），拿过去动什么判在 <see cref="CargoTaking"/>，怎么排在
/// <see cref="CargoBoxLayout"/>；本类只把它们翻成节点，不设一个颜色：格子各态、底板与细滚动条都是作者画的件，与背包页同一套
/// （<see cref="ItemBlocks"/>）。这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。
///
/// 箱里一堆是一个按钮，照占地占一块；第一下拿起那一堆（它的格子框换成拿起来那一张），点回它是放下，点另一堆是换成拿那一堆。
/// 拿着时点背包里一格：拿过去了就放下手上那一堆、照新的箱里与背包重画；拿不过去什么都不动、手上照旧拿着，屏上一行字说为什么。
/// 手上没东西时点背包里的格子什么都不做：背包里挪东西在背包页，这一页没有往箱里放的入口（设计仓 design/背包系统.md 的「满了怎么办」）。
/// 背包那一边与收购那一页是同一张（<see cref="BagGridView"/>）。
///
/// 箱里看得见的那几行放不下时按整行滚：滚轮一格一行，拖右边那根细条也行，焦点走到看不见的那几行时跟着滚（<see cref="LineScroll"/>）。
/// 鼠标指着与焦点停着是同一个样子（换成悬停那一张格子框，拿着的那一堆照旧），只算画出来的焦点，与背包页同一个口径；鼠标指着的先算。
///
/// 由代码搭、登记到界面根上，经导航栈开关，开着时世界停着，按返回关掉。每次打开之前照世界的当前值重画（<see cref="Refresh"/>）。
/// </remarks>
public sealed partial class CargoBoxPanel : Control
{
    /// <summary>货物箱那一页是哪一个界面：挂在面板那一层，动的是背包与货物箱，归操作类。</summary>
    public static readonly UISurface Surface = new("cargo_box", UILayer.Panel, SurfaceKind.Manage);

    private readonly TextCatalog _text;
    private readonly TakePageSource _source;
    private readonly ItemBlocks _blocks;
    private readonly Label _status;
    private readonly Label _bagLabel;
    private readonly Control _boxClip;
    private readonly Control _boxRows;
    private readonly Control _boxSlotLayer;
    private readonly Control _boxBlockLayer;
    private readonly Control _bar;
    private readonly NinePatchRect _track;
    private readonly NinePatchRect _knob;
    private readonly int _minKnob;
    private readonly BagGridView _bag;
    private readonly List<BoxBlock> _boxBlocks = [];
    private int _rows = 1;
    private int _top;
    private bool _dragging;
    private int? _held;
    private int? _hoveredBox;

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源：格子各态、几样框与细滚动条从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、拿过去找谁、拿不过去时找谁说、拿过去之后告诉谁，页顶与两块网格上面写什么。</param>
    /// <param name="theme">像素主题：这一页不在游戏菜单下面，由搭它的那一方给。</param>
    public CargoBoxPanel(UIArt art, TextCatalog text, TakePageSource source, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(art);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _blocks = new ItemBlocks(art, source.Icons, source.Palette);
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

        // 这几块的高与间距跟 CargoBoxLayout 逐项对应：页顶一行、隔一组、下面两块各是一行名字、组内那一段、一块底板。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", CargoBoxLayout.HeaderGap);
        inset.AddChild(column);

        var header = new HBoxContainer { Name = "Header" };
        column.AddChild(header);
        var title = Text(header, "Title", PixelTheme.PaperLabel);
        title.Text = _source.Title;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status = Text(header, "Status", PixelTheme.PaperLabel);

        var body = new HBoxContainer { Name = "Body" };
        body.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        column.AddChild(body);

        // 左边：箱里看得见的那几行裁在一块里，右边一直留着细滚动条那一列。
        var boxFrame = GridFrame(body, "Box", out var boxLabel);
        boxLabel.Text = _source.BoxLabel;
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
        _boxSlotLayer = ItemBlocks.Layer(_boxRows, "Slots");
        _boxBlockLayer = ItemBlocks.Layer(_boxRows, "Blocks");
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

        // 右边：背包这一级，随身栏那一排在上，隔一组是网格。上面那一行名字每次重画现写：包裹那一页写是谁的背包。
        var bagFrame = GridFrame(body, "Bag", out _bagLabel);
        _bag = new BagGridView(_blocks);
        bagFrame.AddChild(_bag);
        _bag.Pressed += PressBag;
        _bag.PointerChanged += ShowState;

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>照当前值重画箱里、背包、背包上面那一行名字与页顶那一句。打开之前调，拿过去之后也调。</summary>
    public void Refresh()
    {
        var stacks = _source.Stacks();
        if (_held is { } held && held >= stacks.Count)
        {
            _held = null;
        }

        RebuildBox(stacks);
        _bagLabel.Text = _source.BagLabel();
        _bag.Show(_source.Bag());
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

        var stack = _source.Stacks()[held];
        var place = BagControls.PlaceOf(_source.Bag(), index);
        if (_source.Take(held, place) is { } line)
        {
            _source.Notify(line);
            GD.Print("[", _source.Title, "] 第 ", held + 1, " 堆 ", stack.ItemId, "×", stack.Count, " 没拿进背包", place, "：", line);
            return;
        }

        GD.Print("[", _source.Title, "] 第 ", held + 1, " 堆 ", stack.ItemId, "×", stack.Count, " 拿进了背包", place);
        _held = null;
        _source.Changed();
        Refresh();
    }

    /// <summary>滚轮在箱里那一块上：吃掉这一下，按整行滚。</summary>
    /// <remarks>
    /// 格子上的按钮不收滚轮，那一下照引擎的规矩往上交到这一块（实测：滚轮在一堆上也滚得动）。
    /// 引擎对竖滚轮的按下与松开各发一下，两下都吃，理由同 <see cref="LineScrollText"/>。
    /// </remarks>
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
            var first = _boxBlocks.Count > 0 ? _boxBlocks[0].Button : _bag.FirstButton;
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
        _dragging = false;
        _bag.Forget();
        ShowState();
    }

    // ── 搭格子 ────────────────────────────────────────────────────────

    /// <summary>照箱里的当前值重搭：每一行的格子底，每一堆一块按钮；东西多了往下多一行，滚到的那一行限在能滚的范围里。</summary>
    private void RebuildBox(IReadOnlyList<CargoStack> stacks)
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
        var blocks = CargoBoxPage.BlocksOf(stacks, _source.Items);
        _rows = CargoBoxPage.RowsOf(blocks);
        _boxRows.Size = new Vector2(BagPageLayout.GridWidth(CargoBoxLayout.Columns), BagPageLayout.GridHeight(_rows));
        for (var row = 0; row < _rows; row++)
        {
            for (var column = 0; column < CargoBoxLayout.Columns; column++)
            {
                var slot = HudPlace.Picture(_blocks.SlotNormal, "kit/slot_normal");
                slot.Name = $"Slot_{column}_{row}";
                slot.Position = ItemBlocks.At(BagPageLayout.CellOrigin(column, row, carryRows: 0));
                _boxSlotLayer.AddChild(slot);
            }
        }

        foreach (var block in blocks)
        {
            _boxBlocks.Add(BuildBoxBlock(block));
        }

        ScrollTo(_top);
    }

    /// <summary>箱里一堆：一个整块那么大的按钮管点与焦点，上面叠格子框、悬停那一张、稀有度那一圈、图、品质点与件数。</summary>
    private BoxBlock BuildBoxBlock(CargoBlock block)
    {
        var size = BagPageLayout.BlockSize(block.Width, block.Height);
        var button = new Button
        {
            Name = $"Stack{block.Stack}",
            FocusMode = FocusModeEnum.All,
            Position = ItemBlocks.At(BagPageLayout.CellOrigin(block.Column, block.Row, carryRows: 0)),
            CustomMinimumSize = new Vector2(size.Width, size.Height),
            Size = new Vector2(size.Width, size.Height),
        };
        ItemBlocks.Plain(button);
        _boxBlockLayer.AddChild(button);
        var (frame, focus) = _blocks.Dress(button, block.Width, block.Height, block.Content);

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
        return new BoxBlock(block, button, frame, focus);
    }

    // ── 画 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 拿起的那一堆换成亮一档的格子框；箱里鼠标指着、或者画出来的焦点停着的那一堆亮那一圈（背包那一边由它自己画）；
    /// 页顶那一句照手上与指着的那一堆写。鼠标指着的先算，没指着才算焦点。
    /// </summary>
    private void ShowState()
    {
        var stacks = _source.Stacks();
        int? box = _hoveredBox ?? (_bag.Hovered is null ? FocusedBox() : null);
        int? bag = box is null ? _bag.Pointed : null;

        foreach (var block in _boxBlocks)
        {
            ItemBlocks.Wear(block.Frame, block.Shape.Stack == _held ? _blocks.HeldFrame : _blocks.Frame);
            block.Focus.Visible = block.Shape.Stack == box && block.Shape.Stack != _held;
        }

        var held = _held is { } stack && stack < stacks.Count ? stacks[stack] : (CargoStack?)null;
        BagCell? pointed = box is { } inBox
            ? _boxBlocks.FirstOrDefault(b => b.Shape.Stack == inBox)?.Shape.Content
            : bag is { } inBag ? _bag.ContentAt(inBag) : null;
        _status.Text = CargoBoxPage.StatusLine(held, pointed, _source.Idle(), _source.Items, _text);
    }

    /// <summary>箱里画出来的焦点停在哪一堆上；不在箱里、或者是鼠标点出来不画的那种，是 <c>null</c>。</summary>
    private int? FocusedBox() =>
        _boxBlocks.FirstOrDefault(b => IsInstanceValid(b.Button) && b.Button.HasFocus(ignoreHiddenFocus: true))?.Shape.Stack;

    /// <summary>一块网格：上面一行名字，组内那一段，下面一块底板，交回那一块底板与那一行名字。</summary>
    private static PanelContainer GridFrame(Container body, string name, out Label label)
    {
        var column = new VBoxContainer { Name = name, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        column.AddThemeConstantOverride("separation", CargoBoxLayout.LabelGap);
        body.AddChild(column);
        label = Text(column, "Name", PixelTheme.PaperLabelSoft);
        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.BagFrame,
            CustomMinimumSize = new Vector2(0, CargoBoxLayout.GridFrameHeight),
        };
        column.AddChild(frame);
        return frame;
    }

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }

    private sealed class BoxBlock(CargoBlock shape, Button button, NinePatchRect frame, NinePatchRect focus)
    {
        public CargoBlock Shape { get; } = shape;
        public Button Button { get; } = button;
        public NinePatchRect Frame { get; } = frame;
        public NinePatchRect Focus { get; } = focus;
    }
}
