namespace Tinderhearth.Rules.UI;

/// <summary>
/// 讨伐那一屏上一直在的那几块怎么排：上面正中一队出手顺序，最多 <see cref="TurnOrderCapacity"/> 个人；左上角是作者画的那一张，
/// 放天气、白天黑夜、委托特性与第几轮（<see cref="BattleInfoPanelLayout"/>）；战斗区域里右上角一块羊皮纸写任务目标；
/// 下面正中是技能栏，它上方一行最左边写轮到的人还剩几点行动力，后面是他身上的状态；右下角一排撤离、移动重置与结束回合，左下角是藏起头顶的条那个开关、倍速按钮与「日志」，
/// 战斗区域里日志右边还有「背包」。
/// </summary>
/// <remarks>
/// 四个角各一块、技能栏居中；同类游戏怎么排在设计仓 reference/同类游戏怎么做战棋.md 的「战斗那一屏怎么排」。
/// 技能栏是作者画的那一格（<c>hud/slot_*</c>），一格挨一格、不垫底；按钮是带字的按钮（24 高），开关是作者画的那三张（<c>hud/bars_toggle_*</c>），
/// 倍速按钮是作者画的三档、每档三张（<c>hud/speed1_*</c>–<c>hud/speed3_*</c>）。
/// 与代码仓 <c>src/UI/BattleHud.cs</c> 里那几层容器逐项对应：那边改了间距或多了一样，这里跟着改。放不放得进屏幕、两两重不重叠由测试判；
/// 技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public static class BattleScreenLayout
{
    /// <summary>
    /// 出手顺序那一队最多几个人：轮到的人与这一轮接下来的六个。人再多也不加长，动完的从左边出去、这一轮后面的从右边进来
    /// （<see cref="Combat.Battle.ToActThisRound"/>），于是左上角与右上角那两块一直压不到。
    /// </summary>
    public const int TurnOrderCapacity = 7;

    /// <summary>出手顺序里人与人之间空多少：组内那一档。</summary>
    public const int TurnOrderGap = UIMetrics.ItemGap;

    /// <summary>技能栏与左下、右下那两组之间至少空多少：两样东西隔一个栅格。组里的格子一格挨一格，不留空。</summary>
    public const int BottomGap = UIMetrics.Grid;

    /// <summary>一组里按钮与按钮之间空多少：组内那一档。</summary>
    public const int ButtonGap = UIMetrics.ItemGap;

    /// <summary>状态那一行与下面那一格格子之间空多少：组内那一档。</summary>
    public const int StatusLineGap = UIMetrics.ItemGap;

    /// <summary>状态那一行里样与样之间空多少：组内那一档。</summary>
    public const int StatusGap = UIMetrics.ItemGap;

    /// <summary>
    /// 状态那一行最多放几样：挂得再多，前 8 个画图标、第 9 样写「+N」（<see cref="StatusLineSplit"/>），
    /// 全部的只在角色信息面板上看，这一行不越排越长。
    /// </summary>
    public const int MaxStatusesShown = 9;

    /// <summary>
    /// 写「+N」那一格多宽：「+」与两位数，各一个半宽字（12 像素那款字里「+」与数字都是 6 宽，实测）。比一个小图标宽 2，N 是一位数时字居中。
    /// </summary>
    public const int StatusMoreWidth = 3 * (UIMetrics.FontSize / 2);

    /// <summary>
    /// 右上角那块羊皮纸一行最多几个全宽字：再宽就碰上站满七个人的出手顺序。宽照这个定，换一条委托也不跳。
    /// </summary>
    public const int ObjectiveChars = 13;

    /// <summary>任务目标那一句最多折成几行：「任务目标：清掉废弃车站里那一窝（占位）（0/1）」是两行。</summary>
    public const int ObjectiveGoalLines = 2;

    /// <summary>羊皮纸的边到里面的字多远：那张图四个角各 8 像素，字落在角里面。</summary>
    public const int ObjectivePadding = UIMetrics.Grid;

    /// <summary>左下角那个开关多大：作者画的那三张那么大，与带字按钮一样高。有测试拿素材清单对它。</summary>
    public const int ToggleSide = ButtonLayout.Height;

    /// <summary>开关右边那个倍速按钮多大：作者画的那三档九张那么大，与开关一样。有测试拿素材清单对它。</summary>
    public const int SpeedSide = ButtonLayout.Height;

    /// <summary>出手顺序里一个人那一列多高：上面一个迷你记号（轮到他时的箭头）、头像框、下面一个迷你记号（被接管时的指针）。</summary>
    public static int TurnOrderHeight => UIMetrics.Mini + HudLayout.PortraitSize + UIMetrics.Mini;

    /// <summary>
    /// 这一轮那一队占几个人那么宽：这一轮开始时站着几个人，最多 <see cref="TurnOrderCapacity"/> 个。一轮里不变：人动完一个，后面的往左挪一格，
    /// 轮到的人一直在最左边那一格；这一轮后面没人补进来了，右边就空着。下一轮开始时照那一轮的人数重排、横着居中。
    /// </summary>
    /// <param name="roundSize">这一轮开始时排了几个人（<see cref="Combat.Battle.Order"/> 有几个）。</param>
    public static int TurnOrderSlots(int roundSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(roundSize, 1);
        return Math.Min(roundSize, TurnOrderCapacity);
    }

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

    /// <summary>右下角那一组按钮多宽：每个按钮的字数，按钮之间空 <see cref="ButtonGap"/>。</summary>
    public static int ButtonGroupWidth(IReadOnlyList<int> chars)
    {
        ArgumentNullException.ThrowIfNull(chars);
        ArgumentOutOfRangeException.ThrowIfZero(chars.Count);
        return chars.Sum(ButtonWidth) + ((chars.Count - 1) * ButtonGap);
    }

    /// <summary>左下角那一组多宽：开关、倍速按钮、日志按钮，战斗区域里日志右边再加一个背包按钮，中间各空一个组内间距。</summary>
    /// <param name="logChars">日志按钮上几个字。</param>
    /// <param name="bagChars">背包按钮上几个字；讨伐那一间屋没有它，是 <c>null</c>。</param>
    public static int ViewGroupWidth(int logChars, int? bagChars = null) =>
        ToggleSide + ButtonGap + SpeedSide + ButtonGap + ButtonWidth(logChars) + (bagChars is { } bag ? ButtonGap + ButtonWidth(bag) : 0);

    /// <summary>
    /// 屏幕上边那一排界面多高：出手顺序那一排、左上角与右上角那两块都在这么高以内，取最高的那一块。
    /// 讨伐时镜头的中间那一块从它下面算起（<see cref="BattleCamera"/>）。
    /// </summary>
    public static int HudTopBand =>
        UIMetrics.SafeMargin + Math.Max(TurnOrderHeight, Math.Max(BattleInfoPanelLayout.Height, ObjectiveSize.Height));

    /// <summary>屏幕下边那一排多高：技能栏、它上方状态那一行、左下与右下那两组都在这么高以内。</summary>
    public static int HudBottomBand => UIMetrics.SafeMargin + UIMetrics.BarCell + StatusLineGap + UIMetrics.IconSmall;

    /// <summary>
    /// 挂着 <paramref name="statuses"/> 个状态时那一行画几个图标、末一格写不写「+N」：不多过 <see cref="MaxStatusesShown"/> 个就全画，
    /// More 是 0；多了画前 8 个，第 9 格写「+N」，N 是没画的那几个。
    /// </summary>
    public static (int Icons, int More) StatusLineSplit(int statuses)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(statuses);
        return statuses <= MaxStatusesShown ? (statuses, 0) : (MaxStatusesShown - 1, statuses - (MaxStatusesShown - 1));
    }

    /// <summary>
    /// 状态那一行里状态那几样多宽：照 <see cref="StatusLineSplit"/> 画的那几个图标与「+N」那一格，样与样之间空 <see cref="StatusGap"/>；
    /// 没挂状态是 0。挂多了一样宽：第 9 格以后不再加长。
    /// </summary>
    public static int StatusesWidth(int statuses)
    {
        var (icons, more) = StatusLineSplit(statuses);
        var items = icons + (more > 0 ? 1 : 0);
        return items == 0
            ? 0
            : (icons * UIMetrics.IconSmall) + (more > 0 ? StatusMoreWidth : 0) + ((items - 1) * StatusGap);
    }

    /// <summary>
    /// 状态那一行多宽：最左边写还剩几点行动力那一句，<paramref name="actionPointsWidth"/> 宽、照字算；挂着状态时空一个
    /// <see cref="StatusGap"/>，后面排状态那几样（<see cref="StatusesWidth"/>）。那一句一直在，没挂状态时这一行只有它。
    /// </summary>
    /// <param name="statuses">挂着几个状态。</param>
    /// <param name="actionPointsWidth">那一句多宽，像素：12 像素的字里汉字 12 宽，数字、空格与斜杠 6 宽。</param>
    public static int StatusLineWidth(int statuses, int actionPointsWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actionPointsWidth);
        var shown = StatusesWidth(statuses);
        return actionPointsWidth + (shown > 0 ? StatusGap + shown : 0);
    }

    /// <summary>右上角那块羊皮纸里字那一块多宽：<see cref="ObjectiveChars"/> 个全宽字，任务目标那一句照它折行。</summary>
    public static int ObjectiveTextWidth => ObjectiveChars * UIMetrics.FontSize;

    /// <summary>
    /// 右上角那块羊皮纸多大：任务目标最多 <see cref="ObjectiveGoalLines"/> 行，一行一个字高，四周各让 <see cref="ObjectivePadding"/>。
    /// 任务目标短、只折成一行时那一块跟着矮一行，最高就这么高。委托的特性画在左上角那一块（<see cref="BattleInfoPanelLayout.Trait"/>）。
    /// </summary>
    public static PixelSize ObjectiveSize => new(
        (2 * ObjectivePadding) + ObjectiveTextWidth,
        (2 * ObjectivePadding) + (ObjectiveGoalLines * UIMetrics.LineHeight));

    /// <summary>出手顺序那一排在宽 <paramref name="viewportWidth"/> 的屏上占哪个矩形：贴上边、横着居中。</summary>
    public static HudRect TurnOrderRect(int people, int viewportWidth) =>
        new(HudLayout.CenteredX(viewportWidth, TurnOrderWidth(people)), UIMetrics.SafeMargin, TurnOrderWidth(people), TurnOrderHeight);

    /// <summary>左上角那一块占哪个矩形：作者画的那一张原尺寸，贴着左边与上边的安全边距。</summary>
    public static HudRect InfoRect =>
        new(UIMetrics.SafeMargin, UIMetrics.SafeMargin, BattleInfoPanelLayout.Width, BattleInfoPanelLayout.Height);

    /// <summary>右上角那块羊皮纸在宽 <paramref name="viewportWidth"/> 的屏上最大占哪个矩形：贴着右边与上边的安全边距。</summary>
    public static HudRect ObjectiveRect(int viewportWidth) =>
        new(viewportWidth - UIMetrics.SafeMargin - ObjectiveSize.Width, UIMetrics.SafeMargin, ObjectiveSize.Width, ObjectiveSize.Height);

    /// <summary>
    /// 技能栏一页几格（工作区根 desc/战斗规则.md 的「技能栏与操作」）。数字键 1 到 9 各对一格，从左数（<see cref="InputActions.SkillSlots"/>）；
    /// 一排放不下一页时要翻页（设计仓台账 UI-81）。
    /// </summary>
    public const int SkillsPerPage = 9;

    /// <summary>技能栏有 <paramref name="skills"/> 格时占哪个矩形：贴下边、横着居中。</summary>
    public static HudRect SkillBarRect(int skills, int viewportWidth, int viewportHeight) =>
        new(HudLayout.CenteredX(viewportWidth, SlotsWidth(skills)), viewportHeight - UIMetrics.SafeMargin - UIMetrics.BarCell,
            SlotsWidth(skills), UIMetrics.BarCell);

    /// <summary>
    /// 状态那一行占哪个矩形：贴着技能栏的上边、空一个组内间距，从技能栏的左边起，行动力那一句加上挂着 <paramref name="statuses"/> 个状态
    /// 那么宽（最多画 <see cref="MaxStatusesShown"/> 个，<see cref="StatusLineWidth"/>）。状态多了往右伸，不挪技能栏。
    /// </summary>
    public static HudRect StatusLineRect(int skills, int statuses, int actionPointsWidth, int viewportWidth, int viewportHeight)
    {
        var bar = SkillBarRect(skills, viewportWidth, viewportHeight);
        return new HudRect(
            bar.X, bar.Y - StatusLineGap - UIMetrics.IconSmall, StatusLineWidth(statuses, actionPointsWidth), UIMetrics.IconSmall);
    }

    /// <summary>右下角那一组按钮占哪个矩形：贴着右边与下边的安全边距，按钮比技能格矮，底边对齐。</summary>
    /// <param name="actionChars">那一组每个按钮几个字：讨伐那一间屋是移动重置与结束回合，战斗区域里撤离在它们左边。</param>
    public static HudRect ActionsRect(IReadOnlyList<int> actionChars, int viewportWidth, int viewportHeight)
    {
        var width = ButtonGroupWidth(actionChars);
        return new HudRect(viewportWidth - UIMetrics.SafeMargin - width, viewportHeight - UIMetrics.SafeMargin - ButtonLayout.Height,
            width, ButtonLayout.Height);
    }

    /// <summary>左下角那一组占哪个矩形：贴着左边与下边的安全边距，开关在前、日志在后。</summary>
    public static HudRect ViewsRect(int logChars, int viewportHeight, int? bagChars = null) =>
        new(UIMetrics.SafeMargin, viewportHeight - UIMetrics.SafeMargin - ToggleSide, ViewGroupWidth(logChars, bagChars), ToggleSide);

    /// <summary>
    /// 一排最多放几格技能：技能栏横着居中，两边离左下、右下那两组各至少空 <see cref="BottomGap"/>。再多就要翻页（设计仓台账 UI-81）。
    /// </summary>
    public static int MaxSkillsInRow(
        int logChars, IReadOnlyList<int> actionChars, int viewportWidth, int viewportHeight, int? bagChars = null)
    {
        var left = ViewsRect(logChars, viewportHeight, bagChars).Right + BottomGap;
        var right = ActionsRect(actionChars, viewportWidth, viewportHeight).X - BottomGap;
        var slots = 0;
        while (SkillBarRect(slots + 1, viewportWidth, viewportHeight) is var bar && bar.X >= left && bar.Right <= right)
        {
            slots++;
        }

        return slots;
    }
}
