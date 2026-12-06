using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 基地 HUD 的屏幕空间部分：左下那一块，竖的一支精力加两行两列状态位。下边正中那条随身栏是另一个节点（<see cref="CarrySlotBarView"/>）。
/// </summary>
/// <remarks>
/// 本文件里不自己定任何「量」：尺寸与放置从 <see cref="HudLayout"/> 取，显示的数值从 <see cref="BaseHudViewModel"/> 取，
/// 位置一律走锚点预设（<see cref="HudPlace"/>），不写 <c>Position</c>；除 0 与 1 之外不写数字字面量。逻辑宽度不是定值：
/// 实测 3840×2130 的窗口得到逻辑 649×360，写死横向坐标的界面在宽窗口上会错位，所以实机验 HUD 时拉一下窗口宽度。
///
/// 那支精力条用的是作者画的两张：空管 <c>hud/vigor_tube_track</c>，液面 <c>hud/vigor_tube_fill</c> 叠在上面，两张都按中段平铺
/// 拉到这一块那么高。液面外面套一个贴着管子底边的裁剪框，框高按 <see cref="HudLayout.VigorShownHeight"/> 给，于是液面
/// 从下往上露出，不染色。液面中段一直往上挪，气泡跟着往上浮（<see cref="GaugeFlow"/>），挪多快由调用方给。
///
/// 竖管拉到与右边两行两列状态位一样高：照画布原样摆，这一块右边与下面会空着一大片，精力每变一点在管子里也看不清。
/// </remarks>
public sealed partial class BaseHud : Control
{
    private readonly UIArt _art;
    private readonly GaugeMotionSettings _motion;

    private BaseHudViewModel _model;
    private Control? _root;
    private Control _shown = null!;
    private NinePatchRect _liquid = null!;
    private IReadOnlyList<Texture2D> _bubbleFrames = [];
    private GaugeFlow _bubbles = null!;

    /// <summary>装一份基地 HUD。视图模型与那几个动的量由调用方给，本类不挑数据；图从素材资源取。</summary>
    public BaseHud(BaseHudViewModel model, UIArt art, GaugeMotionSettings motion)
    {
        _model = model;
        _art = art;
        _motion = motion;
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

    /// <summary>液面中段现在往上挪了几像素；0 是原图那样。</summary>
    public int BubbleOffset => _bubbles.Offset;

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

    public override void _Process(double delta)
    {
        // 气泡一直浮，与精力涨不涨无关；只在挪满一像素时换图。
        var before = _bubbles.Offset;
        _bubbles.Advance(delta);
        if (_bubbles.Offset != before)
        {
            _liquid.Texture = _bubbleFrames[_bubbles.Offset];
        }
    }

    /// <summary>精力那一条。视图模型构造时已经核过基地只有这一条，这里再取不到就是那一处坏了。</summary>
    private HudGauge Vigor => _model.Gauges.Single(g => g.Kind == HudGaugeKind.DailyVigor);

    /// <summary>左边是标签加那支竖管，隔一个栅格是两行两列的状态位；竖管与状态位一样高。</summary>
    private void BuildResources()
    {
        var frame = HudPlace.Frame(HudBlock.Resources, _art);
        AddChild(frame);
        _root = frame;

        // 一行排开：标签与竖管是一组（组内间距），隔一个栅格是两行两列的状态位。
        var row = new HBoxContainer { Name = "Content" };
        row.AddThemeConstantOverride("separation", UIMetrics.Grid);
        frame.AddChild(row);

        var gauge = new HBoxContainer { Name = HudGaugeKind.DailyVigor.ToString() };
        gauge.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        row.AddChild(gauge);

        // 标签比管子矮，靠 ShrinkCenter 在那一段里居中 —— 不用纵向偏移，就不会有半格。
        var label = HudPlace.Picture(_art.HudGaugeIconVigor, "hud/gauge_icon_vigor");
        label.Name = "Label";
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        gauge.AddChild(label);

        var tube = new Control
        {
            Name = "Tube",
            CustomMinimumSize = new Vector2(HudLayout.VigorTubeWidth, HudLayout.VigorTubeHeight),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        gauge.AddChild(tube);

        // 管子比画布高：中段按行平铺，平铺那一段是素材资源那一格的九宫格边距。
        var track = HudPlace.Stretch(_art.HudVigorTubeTrack, "hud/vigor_tube_track", NinePatchRect.AxisStretchMode.Tile);
        track.Name = "Track";
        track.SetAnchorsPreset(LayoutPreset.FullRect);
        tube.AddChild(track);

        // 裁剪框四个锚点钉在管子的宽与底边上，高度靠上偏移给；液面在框里也贴底、整张那么高，
        // 于是框每高一像素，液面就从下往上多露一行。锚点要在挂进树之前设：那时设不会改写偏移。
        _shown = new Control
        {
            Name = "Shown",
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorRight = 1,
            AnchorTop = 1,
            AnchorBottom = 1,
        };
        tube.AddChild(_shown);

        // 液面同样中段按行平铺，气泡跟着一轮一轮重复；它与空管一样高，上下那几行对得齐。
        var liquid = HudPlace.Stretch(_art.HudVigorTubeFill, "hud/vigor_tube_fill", NinePatchRect.AxisStretchMode.Tile);
        liquid.Name = "Liquid";
        liquid.AnchorRight = 1;
        liquid.AnchorTop = 1;
        liquid.AnchorBottom = 1;
        liquid.OffsetTop = -HudLayout.VigorTubeHeight;
        _shown.AddChild(liquid);
        _liquid = liquid;
        _bubbleFrames = FlowFrames.Upward(liquid);
        _bubbles = new GaugeFlow(_motion.BubblePixelsPerSecond, _bubbleFrames.Count);

        // 状态位只留位置：里面挂什么跟状态系统走，界面侧不新增读口。
        row.AddChild(new Control
        {
            Name = "Status",
            CustomMinimumSize = new Vector2(HudLayout.BaseStatusGridWidth, HudLayout.BaseStatusGridHeight),
            MouseFilter = MouseFilterEnum.Ignore,
        });
    }

    /// <summary>把那一块贴到左下角。放置从规则层取，这里没有一个坐标。</summary>
    private void AnchorBlock()
    {
        if (_root is { } root)
        {
            HudPlace.Apply(root, HudLayout.PlacementOf(HudBlock.Resources));
        }
    }

    /// <summary>把视图模型画上去：裁剪框往上长到该露的高度。</summary>
    private void Refresh() => _shown.OffsetTop = -HudLayout.VigorShownHeight(Vigor.Ratio);
}
