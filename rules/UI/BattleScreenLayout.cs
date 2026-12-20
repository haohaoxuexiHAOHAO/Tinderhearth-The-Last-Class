namespace Tinderhearth.Rules.UI;

/// <summary>
/// 讨伐那一屏上一直在的那几块怎么排：上面正中一排出手顺序；下面正中一排，左边一个「日志」按钮，中间是技能栏，右边是撤离、
/// 移动重置与结束回合那几个按钮，技能栏上方一行写一个人身上的状态；战斗区域里左上角一块写要清的目标还剩几个。
/// </summary>
/// <remarks>
/// 技能栏是作者画的那一格（<c>hud/slot_*</c>），一格挨一格、不垫底，跟基地的随身栏一个样子；两边的按钮是带字的按钮（24 高，
/// 比技能格矮、底边对齐），宽照字数算。一组与一组之间空一道。状态那一行开头是那个人的小头像，后面是他挂着的状态，从技能栏的左边起往右排。
/// 没有参考图，是先排的那一版，作者实机看了再改这里的数。与代码仓 <c>src/UI/BattleHud.cs</c> 里那几层容器逐项对应：那边改了间距
/// 或多了一样，这里跟着改。放不放得进屏幕、两两重不重叠由测试判；技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public static class BattleScreenLayout
{
    /// <summary>出手顺序里人与人之间空多少：组内那一档。</summary>
    public const int TurnOrderGap = UIMetrics.ItemGap;

    /// <summary>下面那一排里组与组之间空多少：两样东西隔一个栅格。组里的格子一格挨一格，不留空。</summary>
    public const int BottomGap = UIMetrics.Grid;

    /// <summary>右边那一组里按钮与按钮之间空多少：组内那一档。</summary>
    public const int ButtonGap = UIMetrics.ItemGap;
    /// <summary>状态那一行与下面那一格格子之间空多少：组内那一档。</summary>
    public const int StatusLineGap = UIMetrics.ItemGap;

    /// <summary>状态那一行里样与样之间空多少：组内那一档。</summary>
    public const int StatusGap = UIMetrics.ItemGap;

    /// <summary>左上角那个数最多几位：要清的目标不会上百个。每一位按一个全宽字算宽，宽出来的那一截空着。</summary>
    public const int ObjectiveDigits = 2;

    /// <summary>出手顺序里一个人那一列多高：上面一个迷你记号（轮到他时的箭头）、头像框、下面一个迷你记号（被接管时的指针）。</summary>
    public static int TurnOrderHeight => UIMetrics.Mini + HudLayout.PortraitSize + UIMetrics.Mini;

    /// <summary>出手顺序那一排有 <paramref name="people"/> 个人时多宽。</summary>
    public static int TurnOrderWidth(int people)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(people, 1);
        return (people * HudLayout.PortraitSize) + ((people - 1) * TurnOrderGap);
    }

    /// <summary><paramref name="slots"/> 格一格挨一格多宽：技能栏是这样排的。</summary>
    public static int SlotsWidth(int slots)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slots);
        return slots * UIMetrics.BarCell;
    }
    /// <summary>一个带字的按钮多宽：每个字按一个全宽字算，左右各留 <see cref="ButtonLayout.PaddingX"/>。</summary>
    public static int ButtonWidth(int chars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chars, 1);
        return (chars * UIMetrics.FontSize) + (2 * ButtonLayout.PaddingX);
    }
    /// <summary>右边那一组按钮多宽：每个按钮的字数，按钮之间空 <see cref="ButtonGap"/>。</summary>
    public static int ButtonGroupWidth(IReadOnlyList<int> chars)
    {
        ArgumentNullException.ThrowIfNull(chars);
        ArgumentOutOfRangeException.ThrowIfZero(chars.Count);
        return chars.Sum(ButtonWidth) + ((chars.Count - 1) * ButtonGap);
    }

    /// <summary>状态那一行多宽：小头像一个小图标，后面 <paramref name="statuses"/> 个状态，样与样之间空 <see cref="StatusGap"/>。</summary>
    public static int StatusLineWidth(int statuses)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(statuses);
        return UIMetrics.IconSmall + (statuses * (StatusGap + UIMetrics.IconSmall));
    }

    /// <summary>
    /// 下面那一排多大：日志按钮、技能栏、右边那一组按钮，组与组之间隔 <see cref="BottomGap"/>；高是一格（按钮比它矮、底边对齐），
    /// 再加技能栏上方的状态那一行。
    /// </summary>
    /// <param name="skills">技能栏上几个技能。</param>
    /// <param name="logChars">日志按钮上几个字。</param>
    /// <param name="actionChars">右边那一组每个按钮几个字：讨伐那一间屋是移动重置与结束回合，战斗区域里撤离在它们左边。</param>
    public static PixelSize BottomRowSize(int skills, int logChars, IReadOnlyList<int> actionChars)
    {
        var width = ButtonWidth(logChars) + BottomGap + SlotsWidth(skills) + BottomGap + ButtonGroupWidth(actionChars);
        return new PixelSize(width, UIMetrics.BarCell + StatusLineGap + UIMetrics.IconSmall);
    }

    /// <summary>左上角写目标还剩几个那一块多大：小旗、组内间距、那个数，四周各让 <see cref="HudLayout.FrameInset"/>。</summary>
    public static PixelSize ObjectiveSize => new(
        (2 * HudLayout.FrameInset) + UIMetrics.IconSmall + UIMetrics.ItemGap + ObjectiveNumberWidth,
        (2 * HudLayout.FrameInset) + UIMetrics.LineHeight);

    /// <summary>那个数那一格多宽：<see cref="ObjectiveDigits"/> 个全宽字那么宽，数短了也不缩，于是那一块大小不跳。</summary>
    public static int ObjectiveNumberWidth => ObjectiveDigits * UIMetrics.FontSize;

    /// <summary>出手顺序那一排在宽 <paramref name="viewportWidth"/> 的屏上占哪个矩形：贴上边、横着居中。</summary>
    public static HudRect TurnOrderRect(int people, int viewportWidth) =>
        new(HudLayout.CenteredX(viewportWidth, TurnOrderWidth(people)), UIMetrics.SafeMargin, TurnOrderWidth(people), TurnOrderHeight);

    /// <summary>左上角那一块占哪个矩形。</summary>
    public static HudRect ObjectiveRect => new(UIMetrics.SafeMargin, UIMetrics.SafeMargin, ObjectiveSize.Width, ObjectiveSize.Height);

    /// <summary>下面那一排在 <paramref name="viewportWidth"/>×<paramref name="viewportHeight"/> 的屏上占哪个矩形：贴下边、横着居中。</summary>
    public static HudRect BottomRowRect(PixelSize row, int viewportWidth, int viewportHeight) =>
        new(HudLayout.CenteredX(viewportWidth, row.Width), viewportHeight - UIMetrics.SafeMargin - row.Height, row.Width, row.Height);

    /// <summary>
    /// 状态那一行占哪个矩形：贴着下面那一排的上边，从技能栏的左边起，挂着 <paramref name="statuses"/> 个状态那么宽。
    /// 状态多了往右伸，不挪技能栏。
    /// </summary>
    public static HudRect StatusLineRect(PixelSize row, int logChars, int statuses, int viewportWidth, int viewportHeight)
    {
        var bottom = BottomRowRect(row, viewportWidth, viewportHeight);
        return new HudRect(bottom.X + ButtonWidth(logChars) + BottomGap, bottom.Y, StatusLineWidth(statuses), UIMetrics.IconSmall);
    }
}
