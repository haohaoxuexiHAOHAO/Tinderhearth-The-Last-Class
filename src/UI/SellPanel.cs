using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 星空补给队跟前打开的收购那一页：顶上一行写跟谁交易、出售，右端写主角有多少钱；下面左边深色厚框里是背包，
/// 右边那一列写选中那一堆几件、每件多少、需求供给与点差、一共多少，卖不了时写为什么。
/// </summary>
/// <remarks>
/// 写什么判在规则层（<see cref="SellPage"/>），卖不卖得了、卖了动什么判在 <see cref="Selling"/>，怎么排在 <see cref="SellPageLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色、不定一个尺寸，格子与框是作者画的件，背包那一边与货物箱那一页是同一张（<see cref="BagGridView"/>）。
/// 这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。
///
/// 点背包里一堆选中它，那一块换成亮一档的格子框，右边那一列写它；再点一下它、或者点一格空的，就不选了。一次卖一整堆。
/// 卖不了（定义上不能卖，或还没有价）时出售那个按钮灰着，为什么写在右边那一列。点出售先弹一道确认
/// （工作区根 desc/经营规则.md 的「背包与仓库」：卖先弹一道确认），点了确认才卖；卖掉了屏上一行字说卖了什么、进账多少。
///
/// 由代码搭、登记到界面根上，经导航栈开关，开着时世界停着，按返回关掉。每次打开之前照世界的当前值重画（<see cref="Refresh"/>）。
/// </remarks>
public sealed partial class SellPanel : Control
{
    /// <summary>收购那一页是哪一个界面：挂在面板那一层，动的是背包与钱，归操作类。</summary>
    public static readonly UISurface Surface = new("supply_team_sell", UILayer.Panel, SurfaceKind.Manage);

    /// <summary>卖之前那一问是哪一个界面：挂在弹窗那一层，压在这一页上面。</summary>
    public static readonly UISurface AskSurface = new("sell.ask", UILayer.Dialog, SurfaceKind.Manage);

    private readonly TextCatalog _text;
    private readonly GoodsPageSource _source;
    private readonly UIRoot _ui;
    private readonly Theme _theme;
    private readonly BagGridView _bag;
    private readonly Button _sell;
    private readonly Label _money;
    private readonly Control _header;
    private readonly Control _icon;
    private readonly TextureRect _picture;
    private readonly Label _placeholder;
    private readonly Label _name;
    private readonly Label _kind;
    private readonly Label _quality;
    private readonly VBoxContainer _linesBox;
    private readonly Label[] _lines;
    private readonly Label _hint;
    private ConfirmDialog? _confirm;
    private int? _selected;

    /// <summary>搭一页。</summary>
    /// <param name="art">素材资源：格子各态、框与钱的图从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、卖掉了或被拒时找谁说、卖了之后告诉谁。</param>
    /// <param name="ui">界面根：卖之前那一问登记在它上面、经它的导航栈开关。</param>
    /// <param name="theme">像素主题：这一页与那一问都不在游戏菜单下面，由搭它的那一方给。</param>
    public SellPanel(UIArt art, TextCatalog text, GoodsPageSource source, UIRoot ui, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(art);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Theme = theme;
        Name = "Sell";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var frame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.GameMenuFrame,
            CustomMinimumSize = new Vector2(SellPageLayout.FrameWidth, SellPageLayout.FrameHeight),
        };
        center.AddChild(frame);

        var inset = new PanelContainer { Name = "Inset", ThemeTypeVariation = PixelTheme.ContentInset };
        frame.AddChild(inset);

        // 这几块的高与间距跟 SellPageLayout 逐项对应：顶上一行、隔一组、下面那一块铺到底。
        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        inset.AddChild(column);

        var toolbar = new HBoxContainer { Name = "Toolbar" };
        toolbar.AddThemeConstantOverride("separation", BagPageLayout.GroupGap);
        column.AddChild(toolbar);

        // 顶上一行：跟谁交易；出售；右端有多少钱，与背包页、订货页同一个位置。
        var title = Text(toolbar, "Title", PixelTheme.PaperLabel);
        title.Text = _text[SellPage.TitleKey];
        title.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var actions = Row(toolbar, "Actions");
        _sell = new Button { Name = "Sell", Text = _text[SellPage.SellKey], FocusMode = FocusModeEnum.All };
        CursorSkin.ApplyButtonShape(_sell);
        actions.AddChild(_sell);
        _sell.Pressed += AskSell;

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
        column.AddChild(body);

        // 左边：背包这一级，厚框铺满下面那一块的高，格子那一片靠上。
        var bagFrame = new PanelContainer
        {
            Name = "Frame",
            ThemeTypeVariation = PixelTheme.BagFrame,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(0, SellPageLayout.BodyHeight),
        };
        body.AddChild(bagFrame);
        _bag = new BagGridView(new ItemBlocks(art, source.Icons, source.Palette));
        bagFrame.AddChild(_bag);
        _bag.Pressed += Select;

        // 右边那一列：头上一格图、名字、稀有度与类别、品质；隔一组是几件、价钱那几行与一共多少；什么都没选时只写一句。
        var detail = new VBoxContainer
        {
            Name = "Detail",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(SellPageLayout.DetailMinWidth, 0),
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

        _icon = new Control { Name = "Icon", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        header.AddChild(_icon);
        var iconFrame = HudPlace.Stretch(art.KitIconFrame, "kit/icon_frame", NinePatchRect.AxisStretchMode.Stretch);
        iconFrame.Name = "Frame";
        _icon.AddChild(iconFrame);
        iconFrame.SetAnchorsPreset(LayoutPreset.FullRect);
        _picture = new TextureRect
        {
            Name = "Picture",
            StretchMode = TextureRect.StretchModeEnum.Keep,
            MouseFilter = MouseFilterEnum.Ignore,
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
        };
        _icon.AddChild(_placeholder);

        var names = Column(header, "Lines");
        _name = Text(names, "Name", PixelTheme.PaperLabel);
        _kind = Text(names, "Kind", PixelTheme.PaperLabelSoft);
        _quality = Text(names, "Quality", PixelTheme.PaperLabelSoft);

        _linesBox = Column(detail, "Price");
        _lines = [.. Enumerable.Range(0, SellPageLayout.DetailLineCount).Select(i => Text(_linesBox, $"Line{i}", PixelTheme.PaperLabel))];

        _hint = Text(detail, "Hint", PixelTheme.PaperLabel);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>照世界的当前值重画背包、右边那一列、出售那个按钮与有多少钱。打开之前调，卖掉之后也调。</summary>
    public void Refresh()
    {
        var world = _source.World();
        _bag.Show(world.Bag);
        if (_selected is { } selected && _bag.AnchorOf(selected) != selected)
        {
            _selected = null;
        }

        _bag.Selected = _selected;
        _money.Text = MoneyText.Of(world.Wallet.Copper, _text);
        ShowDetail();
    }

    // ── 按下去 ────────────────────────────────────────────────────────

    /// <summary>点背包里一格：点到一堆就选中它，再点一下选着的那一堆、或者点一格空的，就不选了。</summary>
    private void Select(int index)
    {
        var anchor = _bag.AnchorOf(index);
        _selected = anchor == _selected ? null : anchor;
        _bag.Selected = _selected;
        ShowDetail();
    }

    /// <summary>点了出售：卖得了就先问一句，点了确认才卖。卖不了时这个按钮是灰的，按不到这里。</summary>
    private void AskSell()
    {
        if (Chosen() is not { } chosen)
        {
            return;
        }

        var (place, stack, quote) = chosen;
        if (!quote.CanSell)
        {
            return;
        }

        Ask().Ask(
            SellPage.Ask(stack.ItemId, stack.QualityId, stack.Count, quote, _source.Items, _text),
            _text[SellPage.AskYesKey],
            _text[SellPage.AskNoKey],
            () => Sell(place));
    }

    /// <summary>卖：那一整堆从背包拿走、钱进钱包，屏上一行字说结果；那一问开着时世界停着，被拒只会是问之后又有人动了背包。</summary>
    private void Sell(BagPlace place)
    {
        var result = Selling.Sell(_source.World(), place, _source.Items);
        var line = SellPage.ResultLine(result, _source.Items, _text);
        _source.Notify(line);
        GD.Print("[收购] ", line);
        if (result is SaleResult.Sold)
        {
            _selected = null;
            _source.Changed();
        }

        Refresh();
    }

    /// <summary>选着的那一堆在背包里哪一处、是什么、卖得了多少；没选是 <c>null</c>。</summary>
    private (BagPlace Place, ItemStack Stack, SaleQuote Quote)? Chosen()
    {
        if (_selected is not { } selected)
        {
            return null;
        }

        var bag = _source.World().Bag;
        var place = BagControls.PlaceOf(bag, selected);
        var stack = bag.StackAt(place) ?? throw new InvalidOperationException(
            $"选着的那一堆在背包{place}，那里却空着 —— 背包变了之后应当已经照它重画过");
        return (place, stack, Selling.QuoteOf(stack.ItemId, stack.QualityId, stack.Count, _source.Items));
    }

    /// <summary>卖之前那一问：第一次要卖时才搭、才登记，理由与订货页那一问相同（界面根可能还没就绪）。</summary>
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

    /// <summary>
    /// 那一问关上了：焦点回到出售那个按钮；卖掉了、那个按钮灰了，就回到背包第一格。鼠标点了那一问上的按钮时回来的焦点不画，与背包页同一个口径。
    /// </summary>
    private void OnAskClosed()
    {
        var hide = _confirm!.ClosedByPointer;
        Callable.From(() =>
        {
            if (!IsVisibleInTree())
            {
                return;
            }

            var target = _sell.Disabled ? _bag.FirstButton : _sell;
            target?.GrabFocus(hideFocus: hide);
        }).CallDeferred();
    }

    /// <summary>显示时把焦点放在背包第一格上：手柄靠焦点走，没有起点就走不动。藏起来时不选了、忘掉指着哪一格。</summary>
    /// <remarks>推迟到这一帧末尾：这一页刚由导航栈显出来，这一刻排版还没跟上（与委托板同一个做法）。</remarks>
    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
        {
            _selected = null;
            _bag.Selected = null;
            _bag.Forget();
            return;
        }

        Callable.From(() =>
        {
            if (_bag.FirstButton is { } first && IsInstanceValid(first) && first.IsVisibleInTree())
            {
                first.GrabFocus();
            }
        }).CallDeferred();
    }

    // ── 画 ────────────────────────────────────────────────────────────

    /// <summary>右边那一列与出售那个按钮：选着一堆就写它，卖不了时按钮灰着、为什么写在价钱那一行；没选时只写一句。</summary>
    private void ShowDetail()
    {
        var chosen = Chosen();
        _sell.Disabled = chosen is null || !chosen.Value.Quote.CanSell;
        CursorSkin.ApplyButtonShape(_sell);
        _header.Visible = chosen is not null;
        _linesBox.Visible = chosen is not null;
        _hint.Visible = chosen is null;
        if (chosen is not { } got)
        {
            _hint.Text = SellPage.HintLine(_source.World().Bag.IsEmpty, _text);
            return;
        }

        var (_, stack, quote) = got;
        var detail = BagPage.DetailOf(BagPage.CellFor(stack.ItemId, stack.QualityId, stack.Count, _source.Items), _source.Items, _text);

        // 头上那一格照图的大小拉开，图放在里面左上角往里一圈，与背包页右边那一列同一个画法。
        var size = BagPageLayout.DetailIconSize(detail.Width, detail.Height);
        _icon.CustomMinimumSize = new Vector2(size.Width, size.Height);
        var picture = BagPageLayout.PictureSize(detail.Width, detail.Height);
        var inset = new Vector2(BagPageLayout.DetailIconInset, BagPageLayout.DetailIconInset);
        var look = _source.Icons(stack.ItemId, stack.QualityId);
        _picture.Texture = look.Texture;
        _picture.Visible = look.Texture is not null;
        _placeholder.Text = look.Texture is null ? look.Placeholder : string.Empty;
        _placeholder.Visible = look.Texture is null;
        foreach (var part in (Control[])[_picture, _placeholder])
        {
            part.Position = inset;
            part.Size = new Vector2(picture.Width, picture.Height);
        }

        _name.Text = detail.Name;
        _kind.Text = detail.KindLine;
        _quality.Text = detail.QualityLine ?? string.Empty;
        _quality.Visible = detail.QualityLine is not null;

        string?[] lines =
        [
            SellPage.CountLine(stack.Count, _text),
            .. SellPage.PriceLines(quote, _text),
            SellPage.TotalLine(quote, _text),
        ];
        for (var i = 0; i < _lines.Length; i++)
        {
            var line = i < lines.Length ? lines[i] : null;
            _lines[i].Text = line ?? string.Empty;
            _lines[i].Visible = line is not null;
        }
    }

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

    private static Label Text(Container parent, string name, string variation)
    {
        var label = new Label { Name = name, ThemeTypeVariation = variation, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }
}
