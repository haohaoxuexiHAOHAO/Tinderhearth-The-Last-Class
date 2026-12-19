using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 背包这一级的一张网格：随身栏那一排在上，隔一组是网格，一格一个按钮，一堆画成一块。货物箱与收购那两页用它画背包那一边。
/// </summary>
/// <remarks>
/// 页上的号与背包页一样：先随身栏那一排、再网格（<see cref="BagControls.PlaceOf"/>），点到一块里的哪一格都是那一堆
/// （<see cref="BagPage.AnchorIndexOf"/>）。排法照 <see cref="BagPageLayout"/>，只画这一级开了的格子，升了级就重搭。
/// 每一格是一个按钮，管点与焦点；鼠标指着与画出来的焦点停着是同一个样子（换成悬停那一张格子框），被一块盖着时换的是那一整块。
/// 鼠标点出来的焦点不画，也不算停着，与背包页同一个口径。
///
/// 点一格做什么由用它的那一页定（<see cref="Pressed"/>）；指着的换了也告诉它（<see cref="PointerChanged"/>），它好重写页上那一句。
/// 哪一堆换成亮一档的格子框也由那一页定（<see cref="Selected"/>）。这一张自己不改背包。
/// </remarks>
public sealed partial class BagGridView : Control
{
    private readonly ItemBlocks _blocks;
    private readonly Control _cellLayer;
    private readonly Control _blockLayer;
    private readonly List<Slot> _slots = [];
    private readonly Dictionary<int, Block> _shapes = [];
    private int?[] _anchorOf = [];
    private int _columns;
    private int _rows;
    private int _carryRows;
    private int? _selected;

    /// <param name="blocks">拼格子与一块块东西用的件。</param>
    public BagGridView(ItemBlocks blocks)
    {
        _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        Name = "Grid";
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _cellLayer = ItemBlocks.Layer(this, "Cells");
        _blockLayer = ItemBlocks.Layer(this, "Blocks");
    }

    /// <summary>点了页上第几格（从 0 数，先随身栏那一排、再网格）。</summary>
    public event Action<int>? Pressed;

    /// <summary>鼠标指着的、或者画出来的焦点停着的那一格换了。</summary>
    public event Action? PointerChanged;

    /// <summary>鼠标指着页上第几格；没指着是 <c>null</c>。</summary>
    public int? Hovered { get; private set; }

    /// <summary>画出来的焦点停在页上第几格；不在这一张上、或者是鼠标点出来不画的那种，是 <c>null</c>。</summary>
    public int? ShownFocus
    {
        get
        {
            var at = _slots.FindIndex(s => s.Button.HasFocus(ignoreHiddenFocus: true));
            return at < 0 ? null : at;
        }
    }

    /// <summary>指着哪一格：鼠标指着的先算，没指着才算画出来的焦点。</summary>
    public int? Pointed => Hovered ?? ShownFocus;

    /// <summary>页上第一格的按钮：打开那一页时焦点放在这里。还没搭格子时是 <c>null</c>。</summary>
    public Button? FirstButton => _slots.Count > 0 ? _slots[0].Button : null;

    /// <summary>哪一堆换成亮一档的格子框：页上那一堆左上角那一格的号；<c>null</c> 是一堆都不换。</summary>
    public int? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            ShowState();
        }
    }

    /// <summary>页上第 <paramref name="index"/> 格被哪一堆盖着：那一堆左上角那一格的号；空着是 <c>null</c>。</summary>
    public int? AnchorOf(int index) => index >= 0 && index < _anchorOf.Length ? _anchorOf[index] : null;

    /// <summary>页上第 <paramref name="index"/> 格被哪一堆盖着、画的是什么；空着是 <c>null</c>。</summary>
    public BagCell? ContentAt(int index) =>
        AnchorOf(index) is { } at && _shapes.TryGetValue(at, out var block) ? block.Content : null;

    /// <summary>照背包的当前值重画：格数变了（升了级）就重搭格子，每一堆那一块每次都重搭。</summary>
    public void Show(Bag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);
        var count = bag.CarryCount + bag.SlotCount;
        if (_slots.Count != count || _columns != bag.GridWidth || _rows != bag.GridHeight)
        {
            RebuildSlots(bag);
        }

        foreach (var block in _shapes.Values)
        {
            _blockLayer.RemoveChild(block.Root);
            block.Root.QueueFree();
        }

        _shapes.Clear();
        foreach (var shape in BagPage.BlocksOf(bag))
        {
            var size = BagPageLayout.BlockSize(shape.Width, shape.Height);
            var root = new Control
            {
                Name = $"Block{shape.Index}",
                MouseFilter = MouseFilterEnum.Ignore,
                Position = ItemBlocks.At(BagPageLayout.CellOrigin(shape.Column, shape.Row, _carryRows)),
                Size = new Vector2(size.Width, size.Height),
            };
            _blockLayer.AddChild(root);
            var (frame, focus) = _blocks.Dress(root, shape.Width, shape.Height, shape.Content);
            _shapes[shape.Index] = new Block(shape.Content, root, frame, focus);
        }

        _anchorOf = [.. Enumerable.Range(0, count).Select(i => BagPage.AnchorIndexOf(bag, i))];
        if (_selected is { } selected && (selected >= count || _anchorOf[selected] != selected))
        {
            _selected = null;
        }

        ShowState();
    }

    /// <summary>忘掉指着哪一格：合上那一页时走这里。</summary>
    public void Forget()
    {
        Hovered = null;
        ShowState();
    }

    /// <summary>
    /// 空着的格子画格子底，被一块盖着的收起来由那一块画；指着的那一格换成悬停那一张，被一块盖着时换的是那一整块；
    /// 选中的那一堆换成拿起来那一张，指着它时照旧。
    /// </summary>
    private void ShowState()
    {
        var pointed = Pointed;
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var covered = i < _anchorOf.Length && _anchorOf[i] is not null;
            slot.Picture.Visible = !covered;
            slot.Focus.Visible = i == pointed && !covered;
        }

        var pointedBlock = pointed is { } at ? AnchorOf(at) : null;
        foreach (var (index, block) in _shapes)
        {
            ItemBlocks.Wear(block.Frame, index == _selected ? _blocks.HeldFrame : _blocks.Frame);
            block.Focus.Visible = index == pointedBlock && index != _selected;
        }
    }

    /// <summary>格数变了：清掉旧的格子，照这一级的大小重搭。指着的那一格不再算数。</summary>
    private void RebuildSlots(Bag bag)
    {
        // 先摘下来再释放：释放要等这一帧末尾，留着的话这一帧新旧两批会叠在一起。
        foreach (var slot in _slots)
        {
            _cellLayer.RemoveChild(slot.Button);
            slot.Button.QueueFree();
        }

        _slots.Clear();
        Hovered = null;
        _selected = null;
        _columns = bag.GridWidth;
        _rows = bag.GridHeight;
        _carryRows = BagPageLayout.CarryRows(bag.CarryCount);
        var columns = BagPageLayout.PageColumns(bag.GridWidth, bag.CarryCount);
        var rows = BagPageLayout.PageRows(bag.GridHeight, bag.CarryCount);
        CustomMinimumSize = new Vector2(BagPageLayout.GridWidth(columns), BagPageLayout.PageHeight(rows, _carryRows));
        for (var i = 0; i < bag.CarryCount + bag.SlotCount; i++)
        {
            var (column, row) = BagPage.PositionOf(bag, i);
            _slots.Add(BuildSlot(i, BagPageLayout.CellOrigin(column, row, _carryRows)));
        }
    }

    /// <summary>一格：按钮本身不画东西，管点与焦点；上面叠一张格子底与悬停那一张，那一格被一块盖着时都收起来，由那一块画。</summary>
    private Slot BuildSlot(int index, PixelPoint origin)
    {
        var button = new Button
        {
            Name = $"Slot{index}",
            FocusMode = FocusModeEnum.All,
            Position = ItemBlocks.At(origin),
            CustomMinimumSize = new Vector2(UIMetrics.Cell, UIMetrics.Cell),
        };
        ItemBlocks.Plain(button);
        _cellLayer.AddChild(button);

        var picture = HudPlace.Picture(_blocks.SlotNormal, "kit/slot_normal");
        picture.Name = "Slot";
        button.AddChild(picture);
        var focus = HudPlace.Picture(_blocks.SlotFocus, "kit/slot_focus");
        focus.Name = "Focus";
        focus.Visible = false;
        button.AddChild(focus);

        button.Pressed += () => Pressed?.Invoke(index);
        button.MouseEntered += () =>
        {
            Hovered = index;
            Moved();
        };
        button.MouseExited += () =>
        {
            if (Hovered == index)
            {
                Hovered = null;
            }

            Moved();
        };
        button.FocusEntered += Moved;
        button.FocusExited += Moved;
        return new Slot(button, picture, focus);
    }

    private void Moved()
    {
        ShowState();
        PointerChanged?.Invoke();
    }

    private sealed class Slot(Button button, TextureRect picture, TextureRect focus)
    {
        public Button Button { get; } = button;
        public TextureRect Picture { get; } = picture;
        public TextureRect Focus { get; } = focus;
    }

    private sealed class Block(BagCell content, Control root, NinePatchRect frame, NinePatchRect focus)
    {
        public BagCell Content { get; } = content;
        public Control Root { get; } = root;
        public NinePatchRect Frame { get; } = frame;
        public NinePatchRect Focus { get; } = focus;
    }
}
