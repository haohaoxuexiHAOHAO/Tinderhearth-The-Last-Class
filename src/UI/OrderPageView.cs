using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>订货那一页从哪读、订好了或被拒时找谁说。基地那片地在就绪时交给游戏菜单。</summary>
/// <param name="World">现在那一份世界：钱从主角的钱包出，货落进它的货物箱。每次打开现读：睡一觉之后世界状态换了一份。</param>
/// <param name="Shelf">来福杂货店货架上那几样（<see cref="GeneralStore.Shelf"/>）。</param>
/// <param name="Items">在册的物品与两条轴的档位：价钱、名字与格子上的稀有度框都从这里读。</param>
/// <param name="Icons">按物品标识与品质取图标。</param>
/// <param name="Palette">色板：稀有度框按档位声明的显示色染。</param>
/// <param name="Notify">订好了、被拒的那一下屏上出一行字（即时提示）。</param>
public sealed record OrderPageSource(
    Func<WorldState> World, IReadOnlyList<ShelfItem> Shelf, ItemCatalog Items, ItemIconResolver Icons, Palette Palette,
    Action<string> Notify);

/// <summary>
/// 游戏菜单经营那一组里订货与收购那一页的订货那一半：顶上一行写哪一家店、订购与件数，右端写主角有多少钱；
/// 下面左边深色厚框里是来福杂货店的货架，一样一格；右边那一列写选中那一样每件多少、需求供给与点差、一共多少、钱够不够。
/// </summary>
/// <remarks>
/// 写什么判在规则层（<see cref="OrderPage"/>），订不订得了、订了动什么判在 <see cref="Ordering"/>，怎么排在 <see cref="OrderPageLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色、不定一个尺寸，格子与框是作者画的件，与背包页同一套。这一页没有参考图，是先拼的临时那一版，
/// 作者画好界面图之后整体换掉。
///
/// 点一格选中那一样，那一格换成亮一档的格子框，件数回到 1；－、＋ 一下一件，最多一满堆（<see cref="OrderPage.MaxCountOf"/>）。
/// 订不了（还没有价，或钱不够）时订购那个按钮灰着，为什么写在右边那一列。点订购先弹一道确认（工作区根 desc/经营规则.md 的
/// 「背包与仓库」：买先弹一道确认），点了确认才订；订好了屏上一行字说货在家旁边的货物箱里。
///
/// 每次 <see cref="Refresh"/> 都照世界的当前值重画：游戏菜单开着时世界停着，钱只在这一页自己手里变。
/// </remarks>
public sealed partial class OrderPageView : VBoxContainer, IGameMenuPage
{
    /// <summary>订之前那一问是哪一个界面：挂在弹窗那一层，动的是钱与货，归操作类。</summary>
    public static readonly UISurface AskSurface = new("order.ask", UILayer.Dialog, SurfaceKind.Manage);

    private readonly TextCatalog _text;
    private readonly OrderPageSource _source;
    private readonly UIRoot _ui;
    private readonly Theme _theme;
    private readonly List<Cell> _cells = [];
    private readonly Button _order;
    private readonly Button _fewer;
    private readonly Button _more;
    private readonly Label _count;
    private readonly Label _money;
    private readonly Control _header;
    private readonly Control _icon;
    private readonly TextureRect _picture;
    private readonly Label _placeholder;
    private readonly Label _name;
    private readonly Label _kind;
    private readonly Label _quality;
    private readonly Label[] _priceLines;
    private readonly Label[] _payLines;
    private readonly Label _empty;
    private readonly Texture2D _slotNormal;
    private readonly Texture2D _slotHeld;
    private readonly Texture2D _slotFocus;
    private readonly NinePiece _rarityRing;
    private ConfirmDialog? _confirm;
    private int _selected;
    private int _quantity = 1;

    /// <summary>搭一页。素材资源、文本表、界面根与主题由游戏菜单给，从哪读由基地那片地给。</summary>
    /// <param name="art">素材资源：格子各态、框与钱的图从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、订好了或被拒时找谁说。</param>
    /// <param name="ui">界面根：订之前那一问登记在它上面、经它的导航栈开关。</param>
    /// <param name="theme">像素主题：那一问不在游戏菜单下面，接不到游戏菜单那一份，由这里转交。</param>
    public OrderPageView(UIArt art, TextCatalog text, OrderPageSource source, UIRoot ui, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(art);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _slotNormal = Nine(art.KitSlotNormal, "kit/slot_normal").Texture!;
        _slotHeld = Nine(art.KitSlotHeld, "kit/slot_held").Texture!;
        _slotFocus = Nine(art.KitSlotFocus, "kit/slot_focus").Texture!;
        _rarityRing = Nine(art.KitRarityEdge, "kit/rarity_edge");
        Name = "OrderPage";

        // 这几块的高与间距跟 OrderPageLayout 逐项对应：按钮那一行、隔一组、下面那一块铺到底（BagPageLayout.BodyHeight）。
        AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        var toolbar = new HBoxContainer { Name = "Toolbar" };
        toolbar.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        AddChild(toolbar);

        // 顶上一行：哪一家店；订购；件数；右端有多少钱。四样各一组。
        var shop = Text(toolbar, "Shop", PixelTheme.PaperLabel);
        shop.Text = _text[OrderPage.ShopKey];
        shop.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var actions = Row(toolbar, "Actions");
        _order = TextButton(actions, "Order", _text[OrderPage.OrderKey]);
        _order.Pressed += AskOrder;

        var quantity = Row(toolbar, "Quantity");
        _fewer = TextButton(quantity, "Fewer", _text[OrderPage.FewerKey]);
        _fewer.Pressed += () => ChangeQuantity(-1);
        _count = Text(quantity, "Count", PixelTheme.PaperLabel);
        _count.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _more = TextButton(quantity, "More", _text[OrderPage.MoreKey]);
        _more.Pressed += () => ChangeQuantity(1);

        // 中间那一段撑开，把钱推到右端，与背包页同一个位置（设计仓 design/经济系统.md 的「钱」一节）。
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
        _money = Text(money, "Amount", PixelTheme.PaperLabel);
        _money.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var body = new HBoxContainer { Name = "Body" };
        body.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        AddChild(body);

        // 厚框铺满下面那一块的高，货架那一片竖着放在正中。
        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.BagFrame,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(0, BagPageLayout.BodyHeight),
        };
        body.AddChild(frame);

        var shelf = new Control
        {
            Name = "Shelf",
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(
                BagPageLayout.GridWidth(OrderPageLayout.ShelfColumns),
                BagPageLayout.GridHeight(OrderPageLayout.ShelfRows(_source.Shelf.Count))),
        };
        frame.AddChild(shelf);
        for (var i = 0; i < _source.Shelf.Count; i++)
        {
            _cells.Add(BuildCell(shelf, i, _source.Shelf[i]));
        }

        // 右边那一列：头上一格图、名字、稀有度与类别、品质；隔一组是价钱那几行；再隔一组是一共多少与钱够不够。
        var detail = new VBoxContainer
        {
            Name = "Detail",
            CustomMinimumSize = new Vector2(OrderPageLayout.DetailWidth, 0),
        };
        detail.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        body.AddChild(detail);

        var header = new HBoxContainer
        {
            Name = "Header",
            CustomMinimumSize = new Vector2(0, BagPageLayout.DetailHeaderHeight),
        };
        header.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        detail.AddChild(header);
        _header = header;

        var iconSize = BagPageLayout.DetailIconSize(1, 1);
        _icon = new Control
        {
            Name = "Icon",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(iconSize.Width, iconSize.Height),
        };
        header.AddChild(_icon);
        var iconFrame = Stretched(Nine(art.KitIconFrame, "kit/icon_frame"), "Frame", Vector2.Zero, Vector2.Zero);
        _icon.AddChild(iconFrame);
        iconFrame.SetAnchorsPreset(LayoutPreset.FullRect);
        var picture = BagPageLayout.PictureSize(1, 1);
        var inset = new Vector2(BagPageLayout.DetailIconInset, BagPageLayout.DetailIconInset);
        _picture = new TextureRect
        {
            Name = "Picture",
            StretchMode = TextureRect.StretchModeEnum.Keep,
            MouseFilter = MouseFilterEnum.Ignore,
            Position = inset,
            Size = new Vector2(picture.Width, picture.Height),
        };
        _icon.AddChild(_picture);

        // 图还是「暂无」时写名字的第一个字：浅底上配深字，那一对是浅底上的正文。
        _placeholder = new Label
        {
            Name = "Placeholder",
            ThemeTypeVariation = PixelTheme.PaperLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Position = inset,
            Size = new Vector2(picture.Width, picture.Height),
        };
        _icon.AddChild(_placeholder);

        var names = Column(header, "Lines");
        _name = Text(names, "Name", PixelTheme.PaperLabel);
        _kind = Text(names, "Kind", PixelTheme.PaperLabelSoft);
        _quality = Text(names, "Quality", PixelTheme.PaperLabelSoft);

        var prices = Column(detail, "Prices");
        _priceLines = [.. Enumerable.Range(0, OrderPageLayout.PriceLineCount).Select(i => Text(prices, $"Price{i}", PixelTheme.PaperLabel))];

        var pay = Column(detail, "Pay");
        _payLines = [.. Enumerable.Range(0, OrderPageLayout.PayLineCount).Select(i => Text(pay, $"Pay{i}", PixelTheme.PaperLabel))];

        _empty = Text(detail, "Empty", PixelTheme.PaperLabel);
        _empty.Text = _text[OrderPage.EmptyKey];

        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree())
            {
                Forget();
            }
        };
    }

    /// <summary>照世界的当前值重画：哪一格选着、右边那一列、件数与订购那个按钮、有多少钱。</summary>
    public void Refresh()
    {
        ShowCells();
        ShowDetail();
    }

    // ── 按下去 ────────────────────────────────────────────────────────

    /// <summary>选中货架上第 <paramref name="index"/> 样：件数回到 1。</summary>
    private void Select(int index)
    {
        _selected = index;
        _quantity = 1;
        Refresh();
    }

    /// <summary>件数多一件或少一件：最少 1 件，最多一满堆。</summary>
    private void ChangeQuantity(int delta)
    {
        if (_source.Shelf.Count == 0)
        {
            return;
        }

        var max = OrderPage.MaxCountOf(_source.Shelf[_selected], _source.Items);
        _quantity = Math.Clamp(_quantity + delta, 1, max);
        ShowDetail();
    }

    /// <summary>点了订购：订得了就先问一句，点了确认才订。订不了时这个按钮是灰的，按不到这里。</summary>
    private void AskOrder()
    {
        if (_source.Shelf.Count == 0)
        {
            return;
        }

        var item = _source.Shelf[_selected];
        var quantity = _quantity;
        var quote = Ordering.QuoteOf(_source.World().Wallet, item, quantity, _source.Items);
        if (!quote.CanOrder)
        {
            return;
        }

        Ask().Ask(
            OrderPage.Ask(item, quantity, quote, _source.Items, _text),
            _text[OrderPage.AskYesKey],
            _text[OrderPage.AskNoKey],
            () => Place(item, quantity));
    }

    /// <summary>订：扣钱、货落进货物箱，屏上一行字说结果；那一问开着时世界停着，被拒只会是问之后又有人动了钱。</summary>
    private void Place(ShelfItem item, int quantity)
    {
        var result = Ordering.Place(_source.World(), item, quantity, _source.Items);
        var line = OrderPage.ResultLine(result, item, quantity, _source.Items, _text);
        _source.Notify(line);
        GD.Print("[订货] ", line);
        Refresh();
    }

    /// <summary>订之前那一问：第一次要订时才搭、才登记，理由与背包页丢之前那一问相同（界面根可能还没就绪）。</summary>
    private ConfirmDialog Ask()
    {
        if (_confirm is null)
        {
            _confirm = new ConfirmDialog(AskSurface, _ui, _theme);
            _ui.Register(AskSurface, _confirm);
            _confirm.Closed += OnAskClosed;
        }

        return _confirm;
    }

    /// <summary>那一问关上了：焦点回到订购那个按钮；鼠标点了那一问上的按钮时回来的焦点不画，与背包页同一个口径。</summary>
    private void OnAskClosed()
    {
        var hide = _confirm!.ClosedByPointer;
        Callable.From(() =>
        {
            if (IsVisibleInTree())
            {
                _order.GrabFocus(hideFocus: hide);
            }
        }).CallDeferred();
    }

    /// <summary>游戏菜单合上或换到别的页：忘掉指着哪一格。选着的那一样与件数留着，回来接着订。</summary>
    private void Forget()
    {
        foreach (var cell in _cells)
        {
            cell.Hovered = false;
        }

        ShowCells();
    }

    // ── 画 ────────────────────────────────────────────────────────────

    /// <summary>每一格：选着的那一格换成亮一档的格子框；鼠标指着或焦点停着的那一格亮那一圈。</summary>
    private void ShowCells()
    {
        for (var i = 0; i < _cells.Count; i++)
        {
            var cell = _cells[i];
            cell.Slot.Texture = i == _selected ? _slotHeld : _slotNormal;
            cell.Focus.Visible = cell.Hovered || cell.Button.HasFocus(ignoreHiddenFocus: true);
        }
    }

    /// <summary>右边那一列、件数、订购与那两个按钮、有多少钱。货架上什么都没有时只写那一句。</summary>
    private void ShowDetail()
    {
        var world = _source.World();
        _money.Text = MoneyText.Of(world.Wallet.Copper, _text);

        var empty = _source.Shelf.Count == 0;
        _empty.Visible = empty;
        _header.Visible = !empty;
        foreach (var line in _priceLines.Concat(_payLines))
        {
            line.Visible = !empty;
        }

        if (empty)
        {
            _count.Text = OrderPage.CountLine(0, _text);
            _order.Disabled = true;
            _fewer.Disabled = true;
            _more.Disabled = true;
            return;
        }

        var item = _source.Shelf[_selected];
        var quote = Ordering.QuoteOf(world.Wallet, item, _quantity, _source.Items);
        var detail = BagPage.DetailOf(BagPage.CellFor(item.ItemId, item.QualityId, 1, _source.Items), _source.Items, _text);
        var look = _source.Icons(item.ItemId, item.QualityId);
        _picture.Texture = look.Texture;
        _picture.Visible = look.Texture is not null;
        _placeholder.Text = look.Texture is null ? look.Placeholder : string.Empty;
        _placeholder.Visible = look.Texture is null;
        _name.Text = detail.Name;
        _kind.Text = detail.KindLine;
        _quality.Text = detail.QualityLine ?? string.Empty;
        _quality.Visible = detail.QualityLine is not null;

        Fill(_priceLines, OrderPage.PriceLines(quote, _text));
        Fill(_payLines, OrderPage.PayLines(quote, _text));

        _count.Text = OrderPage.CountLine(_quantity, _text);
        _fewer.Disabled = _quantity <= 1;
        _more.Disabled = _quantity >= OrderPage.MaxCountOf(item, _source.Items);
        _order.Disabled = !quote.CanOrder;
    }

    /// <summary>一格货：按钮本身不画东西，管点与焦点；上面叠格子框、稀有度那一圈、图与焦点那一圈。</summary>
    private Cell BuildCell(Control shelf, int index, ShelfItem item)
    {
        var (column, row) = OrderPageLayout.PositionOf(index);
        var button = new Button
        {
            Name = $"Goods{index}",
            FocusMode = FocusModeEnum.All,
            Position = new Vector2(column * UIMetrics.Cell, row * UIMetrics.Cell),
            CustomMinimumSize = new Vector2(UIMetrics.Cell, UIMetrics.Cell),
        };
        foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"])
        {
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        CursorSkin.ApplyButtonShape(button);
        shelf.AddChild(button);

        var slot = HudPlace.Picture(_slotNormal, "kit/slot_normal");
        slot.Name = "Slot";
        button.AddChild(slot);

        var content = BagPage.CellFor(item.ItemId, item.QualityId, 1, _source.Items);
        var picture = BagPageLayout.PictureSize(1, 1);
        var offset = new Vector2(UIMetrics.CellInset, UIMetrics.CellInset);
        var rarity = Stretched(_rarityRing, "Rarity", Vector2.Zero, new Vector2(picture.Width, picture.Height) + (2 * offset));
        rarity.Modulate = ColorOf(content.RarityColor);
        button.AddChild(rarity);

        var look = _source.Icons(item.ItemId, item.QualityId);
        if (look.Texture is { } texture)
        {
            button.AddChild(new TextureRect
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
            // 图还是「暂无」：在图那一块上居中写那一样名字的第一个字，与背包页同一个口径；深色格子底上的浅色字在主题里。
            button.AddChild(new Label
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

        var focus = HudPlace.Picture(_slotFocus, "kit/slot_focus");
        focus.Name = "Focus";
        focus.Visible = false;
        button.AddChild(focus);

        var cell = new Cell(button, slot, focus);
        button.Pressed += () => Select(index);
        button.FocusEntered += ShowCells;
        button.FocusExited += ShowCells;
        button.MouseEntered += () =>
        {
            cell.Hovered = true;
            ShowCells();
        };
        button.MouseExited += () =>
        {
            cell.Hovered = false;
            ShowCells();
        };
        return cell;
    }

    /// <summary>几行字照给的那几句填，多出来的那几行收起来。</summary>
    private static void Fill(Label[] labels, IReadOnlyList<string> lines)
    {
        for (var i = 0; i < labels.Length; i++)
        {
            labels[i].Text = i < lines.Count ? lines[i] : string.Empty;
            labels[i].Visible = i < lines.Count;
        }
    }

    /// <summary>档位声明的显示色是色板里一项的名字；载入物品时核过在色板里，取不到就是读的不是同一份色板。</summary>
    private Color ColorOf(string entry) =>
        _source.Palette.Entries.TryGetValue(entry, out var color)
            ? PixelTheme.ToColor(color)
            : throw new InvalidOperationException($"色板里没有「{entry}」—— 物品载入时应当已经核过");

    /// <summary>取一张拉得开的件；缺图当场报，说清缺哪一张。</summary>
    private static NinePiece Nine(NinePiece? piece, string name)
    {
        _ = HudPlace.Piece(piece?.Texture, name);
        return piece!;
    }

    /// <summary>一张按九宫格拉开的件，边距照素材资源里那一格。</summary>
    private static NinePatchRect Stretched(NinePiece piece, string name, Vector2 position, Vector2 size) => new()
    {
        Name = name,
        MouseFilter = MouseFilterEnum.Ignore,
        Position = position,
        Size = size,
        Texture = piece.Texture,
        PatchMarginLeft = piece.Left,
        PatchMarginTop = piece.Top,
        PatchMarginRight = piece.Right,
        PatchMarginBottom = piece.Bottom,
    };

    private static HBoxContainer Row(Container parent, string name)
    {
        var row = new HBoxContainer { Name = name };
        row.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        parent.AddChild(row);
        return row;
    }

    private static VBoxContainer Column(Container parent, string name)
    {
        var column = new VBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        parent.AddChild(column);
        return column;
    }

    private static Button TextButton(HBoxContainer row, string name, string text)
    {
        var button = new Button { Name = name, Text = text, FocusMode = FocusModeEnum.All };
        CursorSkin.ApplyButtonShape(button);
        row.AddChild(button);
        return button;
    }

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }

    private sealed class Cell(Button button, TextureRect slot, TextureRect focus)
    {
        public Button Button { get; } = button;
        public TextureRect Slot { get; } = slot;
        public TextureRect Focus { get; } = focus;
        public bool Hovered { get; set; }
    }
}
