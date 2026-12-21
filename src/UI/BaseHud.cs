using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 基地 HUD 的屏幕空间部分：左下那一块，一支竖的精力条，上面是绿色的标签。下边正中那条随身栏是另一个节点（<see cref="CarrySlotBarView"/>）。
/// </summary>
/// <remarks>
/// 本文件里不自己定任何「量」：尺寸与放置从 <see cref="HudLayout"/> 取，显示的数值从 <see cref="BaseHudViewModel"/> 取，
/// 位置一律走锚点预设（<see cref="HudPlace"/>），不写 <c>Position</c>；除 0 与 1 之外不写数字字面量。逻辑宽度不是定值：
/// 实测 3840×2130 的窗口得到逻辑 649×360，写死横向坐标的界面在宽窗口上会错位，所以实机验 HUD 时拉一下窗口宽度。
///
/// 那支精力条用的是作者画的两件：槽 <c>hud/gauge_track</c>（progress-bar）竖着拉到作者画的那条那么高，液面 <c>hud/vigor_tube_fill</c>
/// 摆在槽里放填充的那一片上，贴着那一片的底边、高按 <see cref="HudLayout.VigorShownHeight"/> 给，于是从下往上涨，不染色。
/// 槽里那一片在不在那里，搭的时候认一遍（<see cref="HudPlace.RequireChannel"/>）。这一块不垫底：条自己带槽，压在画面上也看得清。
/// </remarks>
public sealed partial class BaseHud : Control
{
    private readonly UIArt _art;

    private BaseHudViewModel _model;
    private Control? _root;
    private TextureRect _liquid = null!;

    /// <summary>装一份基地 HUD。视图模型由调用方给，本类不挑数据；图从素材资源取。</summary>
    public BaseHud(BaseHudViewModel model, UIArt art)
    {
        _model = model;
        _art = art;
    }

    /// <summary>当前视图模型。换一份就刷新。</summary>
    public BaseHudViewModel Model
    {
        get => _model;
        set
        {
            _model = value;
            if (_root is not null)
            {
                Refresh();
            }
        }
    }

    public override void _Ready()
    {
        // 铺满所属层，块靠锚点贴角；不吃鼠标。必须用 SetAnchorsAndOffsetsPreset：实测对已经在树里的节点调
        // SetAnchorsPreset，引擎会改写偏移去保住当前那个 0×0 的矩形，锚点对了、尺寸还是 0×0，而且不报错。
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        BuildResources();

        // 等自己的尺寸定下来再摆块：实测 _Ready 这一刻根节点还是 0×0（视口拉伸没算完），拿那时的父矩形算偏移，
        // 贴边的块就落到屏幕外。尺寸每变一次重摆一遍；放置每次都从锚点预设重算，重摆幂等。
        Resized += AnchorBlock;
        AnchorBlock();
        Refresh();
    }

    // 头一回进树早于 _Ready，那时块还没搭，交给 _Ready 订；摘下再挂回时（讨伐时基地整棵摘下）_Ready 不再跑，在这里订回来。
    public override void _EnterTree()
    {
        if (_root is not null)
        {
            Resized += AnchorBlock;
        }
    }

    public override void _ExitTree() => Resized -= AnchorBlock;

    /// <summary>精力那一条。视图模型构造时已经核过基地只有这一条，这里再取不到就是那一处坏了。</summary>
    private HudGauge Vigor => _model.Gauges.Single(g => g.Kind == HudGaugeKind.DailyVigor);

    /// <summary>上面是标签，隔一个组内间距是那支竖管；不垫底。</summary>
    /// <remarks>
    /// 根是容器：贴角那一下照这一块的最小尺寸摆（<see cref="HudPlace.Apply"/>），容器的最小尺寸就是里面排出来的大小，
    /// 与右上角那一块同一个理由（<see cref="DayPanelHud"/>）。
    /// </remarks>
    private void BuildResources()
    {
        var size = HudLayout.SizeOf(HudBlock.Resources);
        var gauge = new VBoxContainer
        {
            Name = HudBlock.Resources.ToString(),
            CustomMinimumSize = new Vector2(size.Width, size.Height),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        gauge.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        AddChild(gauge);
        _root = gauge;

        // 标签比管子窄，靠 ShrinkCenter 横着居中 —— 不用横向偏移，就不会有半格（两边差是偶数，测试盯着）。
        var label = HudPlace.Picture(_art.HudGaugeIconVigor, "hud/gauge_icon_vigor");
        label.Name = "Label";
        label.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        gauge.AddChild(label);

        var tube = new Control
        {
            Name = "Tube",
            CustomMinimumSize = new Vector2(HudLayout.VigorTubeWidth, HudLayout.VigorTubeHeight),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        gauge.AddChild(tube);

        // 槽四个角不动，中段横着压到这一支那么宽、竖着拉到这一支那么高；中段每一行每一列都一样。
        var track = HudPlace.Stretch(_art.HudGaugeTrack, "hud/gauge_track", NinePatchRect.AxisStretchMode.Stretch);
        track.Name = "Track";
        track.SetAnchorsPreset(LayoutPreset.FullRect);
        tube.AddChild(track);
        HudPlace.RequireChannel(track.Texture, "hud/gauge_track");

        // 液面摆在槽里那一片上、贴着它的底边，高在 Refresh 里给；每一行一样，拉多高都是那几道色带。
        _liquid = new TextureRect
        {
            Name = "Liquid",
            Texture = HudPlace.Piece(_art.HudVigorTubeFill, "hud/vigor_tube_fill"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            OffsetLeft = HudLayout.GaugeChannelInsetX,
            OffsetRight = HudLayout.VigorTubeWidth - HudLayout.GaugeChannelInsetX,
            OffsetBottom = HudLayout.VigorTubeHeight - HudLayout.GaugeChannelInsetY,
        };
        tube.AddChild(_liquid);
    }

    /// <summary>把那一块贴到左下角。放置从规则层取，这里没有一个坐标。</summary>
    private void AnchorBlock()
    {
        if (_root is { } root)
        {
            HudPlace.Apply(root, HudLayout.PlacementOf(HudBlock.Resources));
        }
    }

    /// <summary>把视图模型画上去：液面从槽里那一片的底边往上长到该露的高度。</summary>
    private void Refresh()
    {
        var shown = HudLayout.VigorShownHeight(Vigor.Ratio);
        _liquid.OffsetTop = _liquid.OffsetBottom - shown;
        _liquid.Visible = shown > 0;
    }
}
