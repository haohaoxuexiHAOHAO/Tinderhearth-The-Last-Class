namespace Tinderhearth.Rules.UI;

/// <summary>
/// 讨伐那一屏上一直在的那几块怎么排：上面正中一排出手顺序；下面正中一排，左边一块深色底装「日志」，中间是技能栏，右边一块深色底
/// 装撤离与结束回合；战斗区域里左上角一块写要清的目标还剩几个。
/// </summary>
/// <remarks>
/// 技能栏是作者画的那一格（<c>hud/slot_*</c>）一格挨一格、不垫底，跟基地的随身栏一个样子；几块底边对齐，贴着屏幕下边留一道安全边距。
/// 没有参考图，是先排的那一版，作者实机看了再改这里的数。与代码仓 <c>src/UI/BattleHud.cs</c> 里那几层容器逐项对应：那边改了间距
/// 或多了一样，这里跟着改。放不放得进屏幕、两两重不重叠由测试判；技能多到一排放不下要翻页，归设计仓台账 UI-81。
/// </remarks>
public static class BattleScreenLayout
{
    /// <summary>出手顺序里人与人之间空多少：组内那一档。</summary>
    public const int TurnOrderGap = UIMetrics.ItemGap;

    /// <summary>下面那一排里块与块之间空多少：两样东西隔一个栅格。</summary>
    public const int BottomGap = UIMetrics.Grid;

    /// <summary>一块深色底里按钮与按钮之间空多少：组内那一档。</summary>
    public const int ButtonGap = UIMetrics.ItemGap;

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

    /// <summary>带字的按钮多宽：<paramref name="fullWidthChars"/> 个全宽字，加左右两边的空（<see cref="ButtonLayout.PaddingX"/>）。</summary>
    public static int ButtonWidth(int fullWidthChars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(fullWidthChars, 1);
        return (fullWidthChars * UIMetrics.FontSize) + (2 * ButtonLayout.PaddingX);
    }

    /// <summary>装几个按钮的那块深色底多大：按钮横着排、隔一个组内间距，四周各让 <see cref="HudLayout.FrameInset"/>。</summary>
    /// <param name="buttonChars">每个按钮上几个全宽字，照从左到右的先后。</param>
    public static PixelSize ButtonBlockSize(IReadOnlyList<int> buttonChars)
    {
        ArgumentNullException.ThrowIfNull(buttonChars);
        ArgumentOutOfRangeException.ThrowIfLessThan(buttonChars.Count, 1);
        var buttons = buttonChars.Sum(ButtonWidth) + ((buttonChars.Count - 1) * ButtonGap);
        return new PixelSize(buttons + (2 * HudLayout.FrameInset), ButtonLayout.Height + (2 * HudLayout.FrameInset));
    }

    /// <summary>技能栏多宽：<paramref name="skills"/> 格一格挨一格。</summary>
    public static int SkillBarWidth(int skills)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skills);
        return skills * UIMetrics.BarCell;
    }

    /// <summary>下面那一排多大：日志那一块、技能栏、撤离与结束回合那一块，隔着 <see cref="BottomGap"/>，高照最高的那一块。</summary>
    /// <param name="skills">技能栏上几个技能。</param>
    /// <param name="logChars">「日志」那个按钮上几个全宽字。</param>
    /// <param name="actionChars">右边那一块每个按钮上几个全宽字：讨伐那一间屋只有结束回合，战斗区域里撤离在它左边。</param>
    public static PixelSize BottomRowSize(int skills, int logChars, IReadOnlyList<int> actionChars)
    {
        var log = ButtonBlockSize([logChars]);
        var actions = ButtonBlockSize(actionChars);
        var width = log.Width + BottomGap + SkillBarWidth(skills) + BottomGap + actions.Width;
        return new PixelSize(width, Math.Max(Math.Max(log.Height, actions.Height), UIMetrics.BarCell));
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
}
