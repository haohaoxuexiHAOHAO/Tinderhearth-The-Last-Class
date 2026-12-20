using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>基地与城区抬头显示右上角那一块：作者画的一整张，季节格盖这一季的图标，上面那条写第几天与时刻，下面那条写金银铜三个数。</summary>
/// <remarks>
/// 那张图是素材资源里的 <c>hud/day_panel</c>，原样摆、不拉；几格在哪从 <see cref="DayPanelLayout"/> 取，写什么从 <see cref="DayPanelView"/> 取，
/// 整块的放置从 <see cref="HudLayout"/> 取、走锚点预设（<see cref="HudPlace"/>）。字取浅底上的正文色。天气格不盖，理由在 <see cref="DayPanelLayout"/>。
///
/// 字锚在那一格上，不在进树之前给字设大小：那时引擎照默认主题的 16 号字算最小尺寸，字会往下偏 3 像素（实测，同 <see cref="BattleHud"/>）。
/// 写什么由调用方塞进来（<see cref="View"/>），不每帧去取；它挂在抬头显示那一层上，开着面板时整层藏起来（界面根照导航栈管）。
/// </remarks>
public sealed partial class DayPanelHud : Control
{
    private readonly UIArt _art;
    private readonly IReadOnlyDictionary<Season, ItemPicture> _seasons;
    private DayPanelView _view;
    private Control? _root;
    private TextureRect _seasonIcon = null!;
    private Label _seasonPlaceholder = null!;
    private Label _dayLine = null!;
    private Label _gold = null!;
    private Label _silver = null!;
    private Label _copper = null!;

    /// <summary>装一块。写什么由调用方给；那张图从素材资源取，字体与字色从像素主题取。</summary>
    /// <param name="view">这一刻写什么。</param>
    /// <param name="art">素材资源。</param>
    /// <param name="seasons">季节格每一季画什么，四季都要有。</param>
    public DayPanelHud(DayPanelView view, UIArt art, IReadOnlyDictionary<Season, ItemPicture> seasons)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _seasons = seasons ?? throw new ArgumentNullException(nameof(seasons));
        var missing = Calendar.SeasonOrder.Where(s => !seasons.ContainsKey(s)).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"季节格少了这几季的图：{string.Join("、", missing)}", nameof(seasons));
        }
    }

    /// <summary>现在写的那一份。换一份就重写；与现在一样就不动。</summary>
    public DayPanelView View
    {
        get => _view;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _view)
            {
                return;
            }

            _view = value;
            if (_root is not null)
            {
                Refresh();
            }
        }
    }

    public override void _Ready()
    {
        // 铺满所属层，块靠锚点贴角；不吃鼠标。理由同 BaseHud。
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Theme ??= PixelTheme.Install(_art, out _);

        Build();

        // 等自己的尺寸定下来再摆块，尺寸每变一次重摆一遍；理由同 BaseHud。
        Resized += AnchorBlock;
        AnchorBlock();
        Refresh();
    }

    // 头一回进树早于 _Ready，交给 _Ready 订；基地摘下再挂回时 _Ready 不再跑，在这里订回来。
    public override void _EnterTree()
    {
        if (_root is not null)
        {
            Resized += AnchorBlock;
        }
    }

    public override void _ExitTree() => Resized -= AnchorBlock;

    /// <summary>那张图铺在底下，上面照那几格摆季节图标与四条字。</summary>
    /// <remarks>
    /// 外面套一层容器：贴角那一下照这一块的最小尺寸摆（<see cref="HudPlace.Apply"/>）。根是普通控件时整块跑到屏外（实测）；
    /// 是推断：预设只认控件自己算出的最小尺寸、不认 CustomMinimumSize，普通控件那一项是 0。容器的最小尺寸就是里面那张图的大小。
    /// 几格挂在图上，图不是容器，不会被重排。
    /// </remarks>
    private void Build()
    {
        var size = HudLayout.SizeOf(HudBlock.DayPanel);
        var root = new MarginContainer
        {
            Name = nameof(HudBlock.DayPanel),
            CustomMinimumSize = new Vector2(size.Width, size.Height),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var picture = HudPlace.Picture(_art.HudDayPanel, "hud/day_panel");
        root.AddChild(picture);

        var season = Cell(picture, "Season", DayPanelLayout.Season);
        _seasonIcon = new TextureRect
        {
            Name = "Icon",
            StretchMode = TextureRect.StretchModeEnum.Keep,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        season.AddChild(_seasonIcon);
        _seasonIcon.SetAnchorsPreset(LayoutPreset.FullRect);
        _seasonPlaceholder = Text(season, "Placeholder", HorizontalAlignment.Center);

        _dayLine = Text(Cell(picture, "DayLine", DayPanelLayout.DayLine), "Text", HorizontalAlignment.Center);
        _gold = Text(Cell(picture, "Gold", DayPanelLayout.Gold), "Text", HorizontalAlignment.Right);
        _silver = Text(Cell(picture, "Silver", DayPanelLayout.Silver), "Text", HorizontalAlignment.Right);
        _copper = Text(Cell(picture, "Copper", DayPanelLayout.Copper), "Text", HorizontalAlignment.Right);

        AddChild(root);
        _root = root;
    }

    private void AnchorBlock()
    {
        if (_root is not null)
        {
            HudPlace.Apply(_root, HudLayout.PlacementOf(HudBlock.DayPanel));
        }
    }

    private void Refresh()
    {
        var picture = _seasons[_view.Season];
        _seasonIcon.Texture = picture.Texture;
        _seasonIcon.Visible = picture.Texture is not null;
        _seasonPlaceholder.Text = picture.Placeholder ?? "";
        _seasonPlaceholder.Visible = picture.Texture is null;
        _dayLine.Text = _view.DayLine;
        _gold.Text = _view.Gold;
        _silver.Text = _view.Silver;
        _copper.Text = _view.Copper;
    }

    /// <summary>那张图上的一格：一个不画东西的方块，摆在那一格上。方块不是字，进树之前给它位置与大小不会被撑大。</summary>
    private static Control Cell(Control root, string name, HudRect rect)
    {
        var cell = new Control
        {
            Name = name,
            Position = new Vector2(rect.X, rect.Y),
            Size = new Vector2(rect.Width, rect.Height),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(cell);
        return cell;
    }

    /// <summary>锚在那一格上的一条字：浅底上的正文色，竖着居中，横着照给的对齐。放不下截掉，不撑开那一格。</summary>
    private static Label Text(Control cell, string name, HorizontalAlignment align)
    {
        var label = new Label
        {
            Name = name,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        cell.AddChild(label);
        label.SetAnchorsPreset(LayoutPreset.FullRect);
        return label;
    }
}
