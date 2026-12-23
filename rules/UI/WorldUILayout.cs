using Tinderhearth.Rules.Foundation.Actors;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 世界空间 UI 的几何：读条圆环、当前操作格、头顶的血条与蓝条、头顶的记号、瞄准时写的数、伤害数字与按键提示的尺寸与偏移，
/// 单位是世界像素。
/// </summary>
/// <remarks>
/// 与 <see cref="HudLayout"/>、<see cref="UIMetrics"/> 同理放在规则层：这些数之间的关系能用单元
/// 测试盯住（圆环与画好的那张一样大、居中不落半格，两根条按目标报的头顶摆、宽按体型档给），引擎层于是一个数字字面量都不用写。
///
/// 这里全是排版与表现量，不是玩法数值 —— 线宽、飘字距离、飘字时长与 <see cref="CameraFeel"/>
/// 的震动幅度同类，所以也不外置成配置文件，mod 不该改表现。
///
/// 头顶从下往上依次是蓝条、血条、记号那一排（现在只有要清的目标那面小旗）、瞄准时写的数（设计仓 production/像素绘制原则.md 的
/// 「战斗表现」）。状态小图标不在头顶，在技能栏上方那一排（<see cref="BattleScreenLayout"/>），人挨着站时头顶才不挤。
/// </remarks>
public static class WorldUILayout
{
    // ── 读条圆环（画在执行者身上，居中）──────────────────────────────
    /// <summary>读条圆环的宽。照画好的那张 <c>world/ring_cast</c>，有测试拿素材清单对它。</summary>
    public const int RingWidth = 14;

    /// <summary>读条圆环的高：小图标那一档。照画好的那张 <c>world/ring_cast</c>，有测试拿素材清单对它。</summary>
    public const int RingHeight = UIMetrics.IconSmall;

    // ── 当前操作格（勾在俯视那一格地外面）────────────────────────────
    /// <summary>
    /// 当前操作格那两张比一格地大一圈：四边各往外这么多。照画好的 <c>world/cell_usable</c> 与 <c>world/cell_blocked</c>，
    /// 有测试拿素材清单对它。
    /// </summary>
    public const int CellCursorOutset = 1;

    /// <summary>一格地边长 <paramref name="tileSide"/> 时，当前操作格那两张该多大：两边各大出 <see cref="CellCursorOutset"/>。</summary>
    public static int CellCursorSide(int tileSide) => tileSide + (CellCursorOutset * 2);

    // ── 战斗格子上代码画的记号（能走到的、换了才走得到的、要走的路、轮到谁、能打谁）──────
    /// <summary>
    /// 能走到的那几格画的那一圈，四边各往格子里缩多少；换了才走得到的那几格画四个角，也缩这么多。两种形状不同，不只换色。
    /// </summary>
    public const int ReachMarkInset = UIMetrics.CellInset;

    /// <summary>四个角那种记号，每一个角两条边各多长。</summary>
    public const int CornerTickLength = UIMetrics.CellInset;

    /// <summary>要走的那条路上，每一格正中画的那个点多大。一格边长减去它是偶数，点落在正中、不落半格（有测试判）。</summary>
    public const int PathDotSide = UIMetrics.CellPadding;

    // ── 头顶的两根条（每个人都有，浮在目标报的头顶上方：血条在上，蓝条叠在它下面）──────────
    /// <summary>血条高：资源条的槽高，用的是 <c>hud/bar_track</c> 那一套槽与生命那张填充。</summary>
    public const int HealthBarHeight = HudLayout.GaugeBarHeight;

    /// <summary>蓝条高：与血条同一套槽，填的是法力那一张。</summary>
    public const int ManaBarHeight = HudLayout.GaugeBarHeight;

    /// <summary>
    /// 两根条上下叠几行：槽 <c>hud/bar_track</c> 最上一行与最下一行都是同一条描边，血条最下面那一行就是蓝条最上面那一行，
    /// 不叠就是两道描边并排，夹成一条深色的带子。叠的那几行在槽的上下两头一模一样，有测试拿那张图对它。
    /// </summary>
    public const int GaugeStackOverlap = 1;

    /// <summary>血条宽，按目标的体型档给：小与中一档，大一档。蓝条与它一样宽。</summary>
    /// <remarks>
    /// 中取剪影宽的上限（设计仓 production/像素绘制原则.md 的「像素基准」：中那一档本体两个基础单位，人形都在这一档）。
    /// 大取资源条那一档的长（<see cref="HudLayout.GaugeBarWidth"/>）：剪影宽出一截，条也长一档。
    /// 小的不另窄一档：再窄，一像素就代表太多血，看不出掉了多少。
    /// </remarks>
    public static int HealthBarWidthOf(BodyTier tier) => tier switch
    {
        BodyTier.Small or BodyTier.Medium => UIMetrics.IconLarge,
        BodyTier.Large => HudLayout.GaugeBarWidth,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "体型档没报，血条给不出宽"),
    };

    /// <summary>两根条左边相对目标脚底的横向偏移：横着居中在脚底上。两档宽都是偶数，挪半根仍在整像素上（有测试判）。</summary>
    public static int HealthBarLeftX(BodyTier tier) => -(HealthBarWidthOf(tier) / 2);

    /// <summary>蓝条下沿离头顶几像素：一个组内间距。状态在头顶的记号摆在这一条里，不碰蓝条（<see cref="StatusLookMath.MarkTop"/>）。</summary>
    public const int BarsGapAboveHead = UIMetrics.ItemGap;

    /// <summary>
    /// 蓝条顶边相对目标脚底的纵向偏移，向上为负：头顶往上空 <see cref="BarsGapAboveHead"/>，再往上一根条高，整根浮在头顶以上。
    /// </summary>
    public static int ManaBarTopY(WorldUIAnchor anchor) =>
        -(anchor.HeadHeightWorldPx + BarsGapAboveHead + ManaBarHeight);

    /// <summary>血条顶边相对目标脚底的纵向偏移，向上为负：在蓝条上面，最下面那一行描边与蓝条最上面那一行叠在一起（<see cref="GaugeStackOverlap"/>）。</summary>
    public static int HealthBarTopY(WorldUIAnchor anchor) => ManaBarTopY(anchor) - HealthBarHeight + GaugeStackOverlap;

    // ── 头顶的记号（血条上面一排：现在只有要清的目标那面小旗）──────────────────
    /// <summary>一个记号的边长：小图标那一档。</summary>
    public const int HeadMarkSide = UIMetrics.IconSmall;

    /// <summary>记号那一排的顶边相对目标脚底的纵向偏移，向上为负：血条往上空一个组内间距。</summary>
    public static int HeadMarkTopY(WorldUIAnchor anchor) =>
        HealthBarTopY(anchor) - UIMetrics.ItemGap - HeadMarkSide;

    /// <summary>一排 <paramref name="count"/> 个记号时，第 <paramref name="index"/> 个（从 0 数）的左边相对目标脚底的横向偏移。</summary>
    /// <remarks>整排横着居中在脚底上，两个之间空一个组内间距。一排的宽是两个偶数之和，挪半排仍在整像素上（有测试判）。</remarks>
    public static int HeadMarkLeftX(int count, int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        var row = (count * HeadMarkSide) + ((count - 1) * UIMetrics.ItemGap);
        return -(row / 2) + (index * (HeadMarkSide + UIMetrics.ItemGap));
    }

    // ── 瞄准时写的数（头顶最上面那一样再往上一行）──────────────────────────────
    /// <summary>
    /// 瞄准时写的那一行字的基线相对目标脚底的纵向偏移，向上为负：头顶有记号的从记号那一排往上，没有的从血条往上，各空一个组内间距。
    /// </summary>
    /// <remarks>
    /// 记号一场下来不变（要清的目标从开打起就是），所以这一行不会打着打着跳一下。数字的笔画都在基线以上
    /// （设计仓 production/界面绘制约定.md 的「12 像素字落在哪几行」一节），所以基线压在那一段空当的底下，字不压住下面那一样。
    /// </remarks>
    public static int AimTextBaselineY(WorldUIAnchor anchor, bool hasHeadMarks) =>
        (hasHeadMarks ? HeadMarkTopY(anchor) : HealthBarTopY(anchor)) - UIMetrics.ItemGap;

    /// <summary>
    /// 头顶那几行字（瞄准时写的数、伤害数字）放在多宽的框里横着居中：两个大图标那么宽。最宽的那一种是打几下的瞄准，
    /// 「100% 999×3」照像素字体实测 62 像素，放得下；「未命中」更窄。
    /// </summary>
    public const int HeadTextWidth = UIMetrics.IconLarge * 2;

    /// <summary>那个框的左边相对目标脚底的横向偏移：框横着居中在脚底上。</summary>
    public const int HeadTextLeftX = -(HeadTextWidth / 2);

    // ── 按键提示（走到门、委托板、床跟前时它上方那一行：一个键，后面一句按了做什么）──────────
    /// <summary>按键提示多高：一行字的行高。键帽那张件也是这么高，有测试拿素材清单对它。</summary>
    public const int PromptHeight = UIMetrics.LineHeight;

    /// <summary>按键提示的顶边相对那一样的提示点的纵向偏移，向上为负：底边落在提示点上，整行在它上方。</summary>
    public const int PromptTopY = -PromptHeight;

    /// <summary>键与后面那一句之间隔多远：同一组里挨着的两样，组内那一档。</summary>
    public const int PromptKeyGap = UIMetrics.ItemGap;

    /// <summary>键帽那张件（<c>glyph/keycap</c>）浅色的键面从第几行起，从 0 数（实测）。上面那一行是描边。</summary>
    public const int KeycapFaceTop = 1;

    /// <summary>键帽浅色的键面到第几行为止（实测）。再往下三行是深一档的边与描边，键名压上去读不清。</summary>
    public const int KeycapFaceBottom = 11;

    /// <summary>
    /// 西文大写的墨迹在一行里从第几行到第几行，从 0 数：设计仓 production/界面绘制约定.md 的「12 像素字落在哪几行」一节（实测）。
    /// </summary>
    public const int CapInkTop = 4;

    /// <summary>西文大写的墨迹到一行里的第几行为止，出处同 <see cref="CapInkTop"/>。再下一行是基线。</summary>
    public const int CapInkBottom = 12;

    /// <summary>
    /// 键帽里键名那一行的顶边相对键帽顶边的偏移：大写字母的墨迹竖着居中在浅色的键面上，不压到下面那一条深色的边。
    /// </summary>
    public const int KeyLabelTopY = ((KeycapFaceTop + KeycapFaceBottom) - (CapInkTop + CapInkBottom)) / 2;

    /// <summary>键帽多宽：键名多宽，两头再加键帽那张件九宫格的左右边距。</summary>
    /// <param name="labelWidth">键名的字宽。</param>
    /// <param name="left">键帽左边那一截，九宫格的左边距。</param>
    /// <param name="right">键帽右边那一截，九宫格的右边距。</param>
    public static int KeycapWidth(int labelWidth, int left, int right)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(labelWidth, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfNegative(right);
        return left + labelWidth + right;
    }

    /// <summary>按键提示整行多宽：有键时是键、间距与那一句，没键（手柄上）只有那一句。左边照 <see cref="CenteredLeftX"/> 摆。</summary>
    /// <param name="keycapWidth">键帽多宽；不画键时是 0。</param>
    /// <param name="wordsWidth">那一句的字宽。</param>
    public static int PromptWidth(int keycapWidth, int wordsWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(keycapWidth);
        ArgumentOutOfRangeException.ThrowIfLessThan(wordsWidth, 1);
        return keycapWidth == 0 ? wordsWidth : keycapWidth + PromptKeyGap + wordsWidth;
    }

    // ── 出口旁写的那边的名字（横竖都居中在出口那个节点上）──────────────────
    /// <summary>出口旁那一行字的顶边相对出口那个节点的纵向偏移：往上半个行高，那一行竖着居中在节点上。</summary>
    public const int ExitLabelTopY = -(UIMetrics.LineHeight / 2);

    /// <summary>一行宽 <paramref name="width"/> 像素的字横着居中在一点上时，左边相对那一点的横向偏移。宽是奇数时多出的那一像素落在右边。</summary>
    public static int CenteredLeftX(int width) => -(width / 2);

    // ── 伤害数字（从头顶冒出、向上飘一段后消失）────────────────────────
    /// <summary>伤害数字起始的纵向偏移，向上为负：正好在目标报的头顶。</summary>
    public static int DamageStartOffsetY(WorldUIAnchor anchor) => -anchor.HeadHeightWorldPx;

    /// <summary>飘升距离，一个基础单位。</summary>
    public const int DamageFloatDistancePx = UIMetrics.BaseUnit;

    /// <summary>
    /// 飘字活多久，单位是秒。它是表现时长不是玩法数值，短到够看清一次跳字就行。到期直接消失。
    /// </summary>
    public const double DamageLifetimeSeconds = 0.6;

    /// <summary>
    /// 飘字在生命周期某一刻相对目标脚底的纵向偏移。<paramref name="lifeFraction"/> 是 0 到 1 的已过比例；
    /// 从 <see cref="DamageStartOffsetY"/> 线性上升 <see cref="DamageFloatDistancePx"/>。
    /// </summary>
    public static double DamageRiseAt(double lifeFraction, WorldUIAnchor anchor) =>
        DamageStartOffsetY(anchor) - DamageFloatDistancePx * System.Math.Clamp(lifeFraction, 0.0, 1.0);

    /// <summary>
    /// 同一下同时冒两个数时（扣的 HP 与「屏障」挡下的「挡 N」），第 <paramref name="row"/> 个往上让多少，向上为负：一行一个行高，
    /// 第 0 个就在 <see cref="DamageStartOffsetY"/>。
    /// </summary>
    public static int DamageRowOffsetY(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        return -row * UIMetrics.LineHeight;
    }

    // ── 头顶的气泡（一行字装在气泡框里，框横着居中在人身上，尾巴尖朝下对着人）──────────
    /// <summary>尾巴尖与头顶之间空几像素。</summary>
    public const int BubbleGapAboveHead = UIMetrics.ItemGap;

    /// <summary>尾巴最上面那一行压在气泡框最下面那一行上（素材资源里 world/bubble_tail 那一格的说明）。</summary>
    public const int BubbleTailOverlap = 1;

    /// <summary>字离框的描边多远：四边各一个内边距。作者画的那一张 26 高，正好是一行字加上下各这么多再加两条描边。</summary>
    public const int BubblePadding = UIMetrics.PanelPadding;

    /// <summary>气泡露多久再收起，单位是秒：读完一句短话的时长。它是表现时长不是玩法数值，起步值，作者实机看了再调。</summary>
    public const double BubbleSeconds = 2.0;

    /// <summary>气泡框多宽：字宽、左右两个内边距，加左右两条边（框那张件九宫格的左右两格）。左边照 <see cref="CenteredLeftX"/> 摆。</summary>
    public static int BubbleWidth(int textWidth, int left, int right)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(textWidth, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfNegative(right);
        return left + BubblePadding + textWidth + BubblePadding + right;
    }

    /// <summary>气泡框多高：一行字的行高、上下两个内边距，加上下两条边（框那张件九宫格的上下两格）。</summary>
    public static int BubbleHeight(int top, int bottom)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(top);
        ArgumentOutOfRangeException.ThrowIfNegative(bottom);
        return top + BubblePadding + UIMetrics.LineHeight + BubblePadding + bottom;
    }

    /// <summary>
    /// 尾巴的尖在那张图里的第几列：最下面一行不透明的那一段的正中，往左取整。作者的尾巴是斜的，尖不在图的正中，所以照图量。
    /// </summary>
    /// <param name="bottomRowOpaque">尾巴那张图最下面一行，每一列不透明没有。</param>
    public static int BubbleTailTipX(IReadOnlyList<bool> bottomRowOpaque)
    {
        ArgumentNullException.ThrowIfNull(bottomRowOpaque);
        var first = bottomRowOpaque.ToList().IndexOf(true);
        if (first < 0)
        {
            throw new ArgumentException("尾巴那张图最下面一行全是透明的，找不到尖", nameof(bottomRowOpaque));
        }

        var last = bottomRowOpaque.ToList().LastIndexOf(true);
        return (first + last) / 2;
    }

    /// <summary>
    /// 尾巴那张图的左边相对说话那个人的横向偏移：尖对着人；框挪开了也跟着挪，但不压到框的两个角（框那张件九宫格的左右两格）。
    /// </summary>
    /// <param name="tipX">尖在尾巴那张图里的第几列（<see cref="BubbleTailTipX"/>）。</param>
    /// <param name="tailWidth">尾巴那张图多宽。</param>
    /// <param name="bubbleLeft">框的左边相对说话那个人的横向偏移。</param>
    /// <param name="bubbleWidth">框多宽。</param>
    /// <param name="cornerLeft">框左边那一角多宽。</param>
    /// <param name="cornerRight">框右边那一角多宽。</param>
    public static int BubbleTailLeftX(int tipX, int tailWidth, int bubbleLeft, int bubbleWidth, int cornerLeft, int cornerRight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tailWidth, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(tipX);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tipX, tailWidth);
        var min = bubbleLeft + cornerLeft;
        var max = bubbleLeft + bubbleWidth - cornerRight - tailWidth;
        if (max < min)
        {
            throw new ArgumentOutOfRangeException(nameof(bubbleWidth), $"框只有 {bubbleWidth} 宽，放不下 {tailWidth} 宽的尾巴又不压到两个角");
        }

        return Math.Clamp(-tipX, min, max);
    }

    /// <summary>气泡框顶边相对头顶的纵向偏移，向上为负：尾巴尖离头顶空 <see cref="BubbleGapAboveHead"/>，尾巴顶上那几行压进框里。</summary>
    /// <param name="bubbleHeight">气泡框多高（<see cref="BubbleHeight"/>）。</param>
    /// <param name="tailHeight">尾巴那张图多高，要比压进框里的那几行高。</param>
    public static int BubbleTopY(int bubbleHeight, int tailHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bubbleHeight, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(tailHeight, BubbleTailOverlap);
        return -(BubbleGapAboveHead + tailHeight - BubbleTailOverlap + bubbleHeight);
    }

    /// <summary>尾巴那张图顶边相对头顶的纵向偏移，向上为负：尾巴尖离头顶空 <see cref="BubbleGapAboveHead"/>。</summary>
    public static int BubbleTailTopY(int tailHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tailHeight, 1);
        return -(BubbleGapAboveHead + tailHeight);
    }
}
