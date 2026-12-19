namespace Tinderhearth.Rules.UI;

/// <summary>基地与城区里抬头显示的几块内容。一块一个放置，块内靠容器排。有哪几块见 <see cref="HudLayout.Blocks"/>。</summary>
public enum HudBlock
{
    /// <summary>主角资源加状态位：竖着的一支精力，右边两行两列状态位。</summary>
    Resources,

    /// <summary>那条横排格子，装随身栏，坐在画好的那条栏上（<c>hud/actionbar_frame</c>）。格数就是随身栏的格数。</summary>
    ActionBar,

    /// <summary>
    /// 右上角那一块：季节与第几天、天气、时刻、钱，一行一样（<see cref="DayPanelLines"/>）。临时排的四行字，
    /// 那一块是作者画的上层件，画好之后照它换（设计仓台账 ART-43）。
    /// </summary>
    DayPanel,
}

/// <summary>一块贴在屏幕的哪个角，或者下边正中。引擎层用的就是这个，它翻译成锚点预设加偏移。</summary>
/// <remarks>
/// 粒度只到「贴哪里」、没有绝对坐标，因为视口按 expand 拉伸时逻辑宽度是个变量（实测
/// 3840×2130 的窗口得到的逻辑尺寸是 649×360），任何横向坐标都会在宽窗口上错位。
///
/// 居中不用引擎的居中锚点：逻辑宽度为奇数时，那样摆的块横坐标会落在半个逻辑像素上。两倍缩放下那正好是一个物理像素；
/// 三倍下是一个半，素材边界就不再落在物理像素格上（后半句是推断、没实测）。所以居中的块照 <see cref="HudLayout.CenteredX"/>
/// 往下取整到整像素，引擎层每次视口变了都照它重摆，左右两边最多差一像素。
/// </remarks>
public enum HudAnchor
{
    /// <summary>左上角。</summary>
    TopLeft,

    /// <summary>右上角。</summary>
    TopRight,

    /// <summary>左下角。</summary>
    BottomLeft,

    /// <summary>右下角。</summary>
    BottomRight,

    /// <summary>下边正中：横坐标照 <see cref="HudLayout.CenteredX"/> 取整。</summary>
    BottomCenter,
}

/// <summary>屏幕上的一个整数矩形。只用来算占屏与可读区，不用来摆节点。</summary>
public readonly record struct HudRect(int X, int Y, int Width, int Height)
{
    /// <summary>右边界（不含）。</summary>
    public int Right => X + Width;

    /// <summary>下边界（不含）。</summary>
    public int Bottom => Y + Height;

    /// <summary>面积。</summary>
    public int Area => Width * Height;

    /// <summary>两个矩形有没有重叠。边贴边不算重叠。</summary>
    public bool Overlaps(HudRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>一块贴哪里、离那两条边各多远（已含安全边距）。引擎层照它摆，不另算一遍。</summary>
/// <param name="Anchor">贴哪里。</param>
/// <param name="InsetX">离那一侧竖边多远：贴左的从左边量，贴右的从右边量；居中的是从正中往右挪多少。</param>
/// <param name="InsetY">离那一侧横边多远：贴上的从上边量，贴下的从下边量。</param>
public readonly record struct HudPlacement(HudAnchor Anchor, int InsetX, int InsetY);

/// <summary>基地与城区里抬头显示的排版尺寸与放置，加几样别处照着画好的件排的量。尺寸从 <see cref="UIMetrics"/> 与画好的件推，不另定一套。</summary>
/// <remarks>
/// 俯视、相机跟着人走，所以块贴在屏幕边上：资源块贴左下角，随身栏贴下边正中，季节、时刻与钱那一块贴右上角；判据是跟随死区那块可读区
/// （<see cref="ActorBand"/>；设计仓 design/界面系统.md 的「抬头显示」）。
/// 战斗区域里那一屏不归这里排，在引擎层的 <c>src/UI/BattleHud.cs</c>；它与头顶的血条只借这里的头像框与资源条那几个量。
///
/// 这些数放在规则层，是因为它们之间有判得出来的关系：块不许压到可读区、两两不重叠、块宽是偶数。
/// 放这里就能用单元测试盯住，引擎层也因此一个数字字面量都不需要。
///
/// 这里没有任何玩法数值。精力上限归设计仓 design/数值模型.md，由视图模型传入。
///
/// 块尺寸是定值而不是随内容伸缩。定值让 <see cref="RectOf"/> 算出来的等于实际摆出来的，于是占屏与
/// 可读区都算得出来、也测得出来。
/// </remarks>
public static class HudLayout
{
    /// <summary>资源条的槽高几像素。这是画好的那张 <c>hud/bar_track</c> 的高，有测试拿素材清单对它。</summary>
    public const int GaugeBarHeight = 10;

    /// <summary>资源条的填充放在槽里这一点上，横竖各这么多。照画好的那张 <c>hud/bar_track</c>。</summary>
    public const int GaugeFillInset = 2;

    /// <summary>资源条的填充部分宽几个基础单位。</summary>
    /// <remarks>
    /// 下限受可读性管着：条太短时一格像素代表的量太大，玩家看不出变化。上限受占屏管着。
    /// </remarks>
    public const int GaugeBarUnits = 4;

    /// <summary>头像框边长：讨伐那一屏出手顺序那一排的框。这是画好的那张 <c>hud/portrait_frame</c> 的尺寸，有测试拿素材清单对它。</summary>
    public const int PortraitSize = 20;

    /// <summary>
    /// 小头像放在头像框里这一点上，横竖各这么多：框比小图标大出来的那一圈，两边平分。
    /// </summary>
    public static int PortraitInset => (PortraitSize - UIMetrics.IconSmall) / 2;

    /// <summary>
    /// 格子角上的迷你字（编号在左上、件数在右下）离格子的边几像素：字形对齐图标那一格的角，描边那一圈落在留白里。
    /// </summary>
    public const int CellCornerInset = UIMetrics.CellInset - MiniFont.Outline;

    /// <summary>那条横排格子两头的框边宽：第一格从这么远开始。照画好的那张 <c>hud/actionbar_frame</c>。</summary>
    public const int ActionBarCapX = 7;

    /// <summary>那条横排格子上下的框边高。照画好的那张 <c>hud/actionbar_frame</c>：格子上下各让这么多。</summary>
    public const int ActionBarCapY = 5;

    /// <summary>那条横排格子里格与格之间空几像素。照画好的那张 <c>hud/actionbar_frame</c>（格距 28 减去格宽）。</summary>
    public const int ActionBarCellGap = 6;

    /// <summary>基地那支竖的精力条宽。这是画好的那张 <c>hud/vigor_tube_track</c> 的宽，有测试拿素材清单对它。</summary>
    public const int VigorTubeWidth = 13;

    /// <summary>资源块的状态位排几列：放在精力管右边，两列。</summary>
    public const int BaseStatusColumns = 2;

    /// <summary>资源块的状态位排几行：两行。</summary>
    public const int BaseStatusRows = 2;

    /// <summary>右上角那一块的内容宽几个基础单位：装得下最长那一行，钱写到几十金币几十银币几十铜币。</summary>
    /// <remarks>临时排的：作者画好那一块之后照画的件定宽。比它长的那一行在框里截掉，不撑开框。</remarks>
    public const int DayPanelUnits = 9;

    /// <summary>精力条的液面上下各空几行透明：画好的那张 <c>hud/vigor_tube_fill</c> 只在中间那一段有像素（实测）。</summary>
    /// <remarks>
    /// 比例对的是有像素的那一段、不是整张图的高。对整张图的话，精力剩一点时露出来的全是透明行、看起来已经见底，
    /// 快满时又提前顶到管顶。作者重画那张液面要回来对这个数，验法是满精力时液面正好整段露出、精力为零时一行都不露。
    /// </remarks>
    public const int VigorLiquidInset = 2;

    /// <summary>资源条前面那个标签多大：一个迷你图标（<c>hud/gauge_icon_*</c>），不写字。</summary>
    public static int GaugeLabelSize => UIMetrics.Mini;

    /// <summary>资源条填充部分的宽。头顶大体型那一档的血条就这么长。</summary>
    public static int GaugeBarWidth => GaugeBarUnits * UIMetrics.BaseUnit;

    /// <summary>资源条填充的高：槽高减去上下两段。画好的那几张填充就这么高，有测试拿素材清单对它。</summary>
    public static int GaugeFillHeight => GaugeBarHeight - (GaugeFillInset * 2);

    /// <summary>一根宽 <paramref name="width"/> 的资源条，填充最长画多长：从放填充那一点一直到槽的右边。</summary>
    /// <remarks>
    /// 画到槽的右边而不是槽里那一片的右边：那一片右端是弯的，条头是斜的，按哪一行算都会在别的行上漏一角。
    /// 出界的像素由槽里那一片裁掉，所以满的时候那一片正好铺满。
    /// </remarks>
    public static int GaugeFillMaxLength(int width) => width - GaugeFillInset;

    /// <summary>资源条按这个比例画多长。比例先钳在 0–1，取整只在这里做。</summary>
    public static int GaugeFillLength(double ratio, int width) =>
        (int)Math.Round(Math.Clamp(ratio, 0.0, 1.0) * GaugeFillMaxLength(width));

    /// <summary>资源块的内容宽：一个标签、组内间距、一根资源条那么长（<see cref="GaugeBarWidth"/>）。</summary>
    /// <remarks>标签、竖管、一个栅格与两行两列状态位排在这么宽里，有测试盯着放得下。</remarks>
    public static int ResourcesContentWidth => GaugeLabelSize + UIMetrics.ItemGap + GaugeBarWidth;

    /// <summary>那条横排格子有几格：随身栏几格就是几格。</summary>
    public static int ActionBarCellCount => CarrySlotBar.SlotCount;

    /// <summary>资源块两行两列状态位占的宽：每格一个小图标，格与格之间一个组内间距。</summary>
    public static int BaseStatusGridWidth =>
        (BaseStatusColumns * UIMetrics.IconSmall) + ((BaseStatusColumns - 1) * UIMetrics.ItemGap);

    /// <summary>资源块两行两列状态位占的高。</summary>
    public static int BaseStatusGridHeight =>
        (BaseStatusRows * UIMetrics.IconSmall) + ((BaseStatusRows - 1) * UIMetrics.ItemGap);

    /// <summary>基地那支竖的精力条拉成多高：与右边那两行状态位一样高。</summary>
    /// <remarks>
    /// 画好的那两张中段按行平铺（空管中间那一段每一行都一样，液面中间那一段首尾接得上），所以多高都画得出来，
    /// 不用照画布的高。平铺那一段在素材资源那一格的九宫格边距里。
    /// </remarks>
    public static int VigorTubeHeight => BaseStatusGridHeight;

    /// <summary>精力条液面那一段有多高：管高减去上下两段透明。</summary>
    public static int VigorLiquidHeight => VigorTubeHeight - (VigorLiquidInset * 2);

    /// <summary>精力条按这个比例该从管子底边往上露出多高。引擎层把液面装进一个这么高、贴着底边的裁剪框。</summary>
    /// <remarks>
    /// 露出的高度含底下那段透明，所以比例为 0 时露的正好是那段透明、液面一行都不显示，为 1 时液面整段露出。
    /// 比例先钳在 0–1，取整只在这里做。
    /// </remarks>
    public static int VigorShownHeight(double ratio) =>
        VigorLiquidInset + (int)Math.Round(Math.Clamp(ratio, 0.0, 1.0) * VigorLiquidHeight);

    /// <summary>资源块装哪几条，顺序就是从上到下：只有精力。</summary>
    /// <remarks>
    /// 精力是经营侧当日的预算；进了战斗区域时钟停着，精力在出征结算时一次扣，所以它只在这里（设计仓
    /// design/界面系统.md 的「位置与显隐」）。
    /// </remarks>
    public static IReadOnlyList<HudGaugeKind> Gauges { get; } = [HudGaugeKind.DailyVigor];

    /// <summary>右上角那一块一行字多宽。</summary>
    public static int DayPanelContentWidth => DayPanelUnits * UIMetrics.BaseUnit;

    /// <summary>有哪几块。</summary>
    public static IReadOnlyList<HudBlock> Blocks { get; } = [HudBlock.Resources, HudBlock.ActionBar, HudBlock.DayPanel];

    /// <summary>取一块的内容区尺寸，不含框边。</summary>
    public static HudRect ContentSizeOf(HudBlock block) => block switch
    {
        // 标签加那支竖的精力条，隔一个栅格是两行两列状态位；精力条与状态位一样高。
        HudBlock.Resources => new HudRect(X: 0, Y: 0, Width: ResourcesContentWidth, Height: VigorTubeHeight),

        // 一行格子，格距照画好的那条栏。
        HudBlock.ActionBar => new HudRect(
            X: 0, Y: 0,
            Width: (ActionBarCellCount * UIMetrics.Cell) + ((ActionBarCellCount - 1) * ActionBarCellGap),
            Height: UIMetrics.Cell),

        // 四行字，一行一个行高，行与行之间不另空。
        HudBlock.DayPanel => new HudRect(
            X: 0, Y: 0, Width: DayPanelContentWidth, Height: DayPanelLines.RowCount * UIMetrics.LineHeight),

        _ => throw new ArgumentOutOfRangeException(nameof(block), $"没有这一块：{block}"),
    };

    /// <summary>
    /// HUD 那几块深色底（<c>kit/frame_thin_dark</c>，作者画的 outer-panel）到里面的东西多远：那张图的放置区域四周各 8。
    /// 讨伐那一屏的技能栏与目标坐在同一张底上，也用这个数。
    /// </summary>
    public const int FrameInset = UIMetrics.Grid;

    /// <summary>右上角那一块上下的框边，比 <see cref="FrameInset"/> 窄。</summary>
    /// <remarks>
    /// 那一块现在是临时排的四行字，64 高；上下也各留 8 的话，屏幕中间那条可读横带只剩 212，到不了五分之三（216，
    /// HudTests 判）。这张底上下的边只有 2 与 4 像素，留 4 字也碰不到边。作者画的那一块换上来之后不坐这张底，
    /// 归设计仓台账 UI-83。
    /// </remarks>
    public const int DayPanelInsetY = UIMetrics.PanelPadding;

    /// <summary>一块的框边：内容离外框多远，横向与纵向各一个数。</summary>
    /// <remarks>
    /// 那条横排格子坐在画好的栏上，框边就是那张图的两头与上下（<see cref="ActionBarCapX"/>、
    /// <see cref="ActionBarCapY"/>）；别的几块坐在深色底上，框边是 <see cref="FrameInset"/>（右上角那一块上下除外）。
    /// </remarks>
    public static (int X, int Y) InsetOf(HudBlock block) => block switch
    {
        HudBlock.ActionBar => (ActionBarCapX, ActionBarCapY),
        HudBlock.DayPanel => (FrameInset, DayPanelInsetY),
        _ => (FrameInset, FrameInset),
    };

    /// <summary>取一块的外框尺寸：内容区加两边框边。这是它在屏幕上真正占的地方。</summary>
    public static HudRect SizeOf(HudBlock block)
    {
        var content = ContentSizeOf(block);
        var (x, y) = InsetOf(block);
        return new HudRect(0, 0, content.Width + (x * 2), content.Height + (y * 2));
    }

    /// <summary>这一块贴哪里、离两条边各多远。引擎层只用这个，不用坐标。</summary>
    /// <remarks>资源左下，随身栏下边正中，与讨伐那一屏的技能栏在同一个位置；季节、时刻与钱那一块右上。</remarks>
    public static HudPlacement PlacementOf(HudBlock block)
    {
        var margin = UIMetrics.SafeMargin;
        return block switch
        {
            HudBlock.Resources => new HudPlacement(HudAnchor.BottomLeft, margin, margin),
            HudBlock.ActionBar => new HudPlacement(HudAnchor.BottomCenter, 0, margin),
            HudBlock.DayPanel => new HudPlacement(HudAnchor.TopRight, margin, margin),
            _ => throw new ArgumentOutOfRangeException(nameof(block), $"没有这一块：{block}"),
        };
    }

    /// <summary>宽 <paramref name="blockWidth"/> 的块在宽 <paramref name="viewportWidth"/> 的视口里居中时，左边离多远：往下取整到整像素。</summary>
    /// <remarks>逻辑宽度为奇数时左边比右边少一像素，看不出来，素材却一直落在整像素上（理由见 <see cref="HudAnchor"/>）。</remarks>
    public static int CenteredX(int viewportWidth, int blockWidth) => (viewportWidth - blockWidth) / 2;

    /// <summary>算一块在给定视口下占哪个矩形。它只是一把尺，节点位置由放置决定、不由这里设。</summary>
    /// <remarks>
    /// 这里按放置算出它应该在哪，引擎层按同一份放置摆，两条路径独立，没有东西自动核对它们一致。
    /// 失效的样子是：锚点摆错在窄窗口上看不出来，只在宽窗口上错位。所以实机确认 HUD 时要拉一下
    /// 窗口宽度，别只在默认尺寸下看。
    /// </remarks>
    public static HudRect RectOf(HudBlock block, int viewportWidth, int viewportHeight)
    {
        var size = SizeOf(block);
        var placement = PlacementOf(block);
        var x = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.BottomLeft => placement.InsetX,
            HudAnchor.BottomCenter => CenteredX(viewportWidth, size.Width) + placement.InsetX,
            _ => viewportWidth - placement.InsetX - size.Width,
        };
        var y = placement.Anchor is HudAnchor.TopLeft or HudAnchor.TopRight
            ? placement.InsetY
            : viewportHeight - placement.InsetY - size.Height;
        return new HudRect(x, y, size.Width, size.Height);
    }

    /// <summary>每一块各占哪个矩形。</summary>
    public static IReadOnlyList<(HudBlock Block, HudRect Rect)> RectsOf(int viewportWidth, int viewportHeight) =>
        [.. Blocks.Select(b => (b, RectOf(b, viewportWidth, viewportHeight)))];

    /// <summary>各块合起来占视口的几成。</summary>
    public static double CoverageRatio(int viewportWidth, int viewportHeight) =>
        (double)RectsOf(viewportWidth, viewportHeight).Sum(r => r.Rect.Area)
        / (viewportWidth * viewportHeight);

    /// <summary>主角可能出现的那一块。HUD 压到它就是压掉了该看的东西。</summary>
    /// <remarks>
    /// 它算的不是「角色现在在哪」，而是「相机死区允许他跑到哪」：相机把角色留在死区内不动镜头，所以
    /// 角色相对屏幕中心的偏移上限就是死区的半宽半高，再各向外扩半个本体。死区那两个数本来就是屏幕
    /// 像素（见 <see cref="CameraFeel"/>）；相机不缩放（设计仓 production/像素绘制原则.md 的
    /// 「像素基准」），俯视本体两个基础单位就是屏上两个基础单位，所以这里不乘缩放。
    /// </remarks>
    public static HudRect ActorBand(int viewportWidth, int viewportHeight)
    {
        var halfW = CameraFeel.DeadzoneHalfWidthScreenPx + (UIMetrics.IconLarge / 2);
        var halfH = CameraFeel.DeadzoneHalfHeightScreenPx + (UIMetrics.IconLarge / 2);
        return new HudRect((viewportWidth / 2) - halfW, (viewportHeight / 2) - halfH, halfW * 2, halfH * 2);
    }

    /// <summary>有没有哪一块压到了 <see cref="ActorBand"/>。这条有单元测试盯着，必须是空的。</summary>
    public static IReadOnlyList<HudBlock> BlocksOverActorBand(int viewportWidth, int viewportHeight)
    {
        var band = ActorBand(viewportWidth, viewportHeight);
        return [.. RectsOf(viewportWidth, viewportHeight)
                   .Where(r => r.Rect.Overlaps(band)).Select(r => r.Block)];
    }

    /// <summary>
    /// 含屏幕中心、占满整幅宽度、且一块 HUD 都不压的最高那条横带。
    /// </summary>
    /// <remarks>
    /// 量的是整幅宽的横带而不是最大空白面积：贴角的块往中间伸，就把这一条切窄。有块横跨中心线时返回高度 0，
    /// 那说明这套放置把可读区切断了。
    /// </remarks>
    public static HudRect ClearBand(int viewportWidth, int viewportHeight)
    {
        var centerY = viewportHeight / 2;
        var top = 0;
        var bottom = viewportHeight;
        foreach (var (_, rect) in RectsOf(viewportWidth, viewportHeight))
        {
            if (rect.Bottom <= centerY)
            {
                top = Math.Max(top, rect.Bottom);
            }
            else if (rect.Y >= centerY)
            {
                bottom = Math.Min(bottom, rect.Y);
            }
            else
            {
                return new HudRect(0, centerY, viewportWidth, 0);   // 横跨中心线，可读区被切断
            }
        }

        return new HudRect(0, top, viewportWidth, bottom - top);
    }
}
