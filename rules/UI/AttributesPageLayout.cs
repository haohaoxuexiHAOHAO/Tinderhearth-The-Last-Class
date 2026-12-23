namespace Tinderhearth.Rules.UI;

/// <summary>
/// 游戏菜单角色面板的属性子页怎么排：左右两栏。左边从上到下：换人那两个按钮、这个人几级、经验条、点数、四项属性一项一行（后面一个加一点的按钮）、
/// 重置与确认加点那两个按钮，几组之间隔开。右边是面板上的数，一行一两项，放不下按整行滚。
/// </summary>
/// <remarks>
/// 照紫色晶石的角色页排：纯文字一行一项，左边属性与加点，右边一列数。这是先排的那一版，作者画好界面再整体换掉，
/// 间距照设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」。
/// 这里的算式与代码仓 <c>src/UI/AttributesPageView.cs</c> 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class AttributesPageLayout
{
    /// <summary>右边一行放几个汉字：一行写两项数，与角色信息面板同一个口径还多一个字。</summary>
    public const int PanelChars = 23;

    /// <summary>右边字占多宽。</summary>
    public const int PanelTextWidth = PanelChars * UIMetrics.FontSize;

    /// <summary>右边连同细滚动条那一列多宽。</summary>
    public const int PanelWidth = PanelTextWidth + LineScroll.BarColumn;

    /// <summary>左右两栏之间：两组之间那一档。</summary>
    public const int ColumnGap = 2 * UIMetrics.Grid;

    /// <summary>左边那几组之间：两组之间那一档。</summary>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>同一排两个按钮之间：组里那一档。</summary>
    public const int ButtonGap = UIMetrics.Grid;

    /// <summary>换人那一排与下面写着是谁的那几行之间：它们是一组，组里那一档。</summary>
    public const int SwitchGap = UIMetrics.Grid;

    /// <summary>左边写着是谁的那几行里写字的：几级与点数那两行，中间夹着经验条。</summary>
    public const int SummaryLines = 2;

    /// <summary>经验条多高：16 高那一档资源条。</summary>
    public const int ExperienceBarHeight = HudLayout.LargeGaugeHeight;

    /// <summary>经验条多宽：与下面一项属性那一行一样宽，右端对齐加一点的那个按钮。</summary>
    public static int ExperienceBarWidth => AttributeLabelWidth + ButtonGap + AddButtonWidth;

    /// <summary>一项属性那一行的字占多宽：放得下「体质 999（+99）」，后面紧跟着那个按钮。</summary>
    public const int AttributeLabelWidth = 8 * UIMetrics.FontSize;

    /// <summary>加一点的那个按钮多宽：一个字加两边的内边距。</summary>
    public static int AddButtonWidth => ButtonWidthFor(1);

    /// <summary>按钮多高。</summary>
    public const int ButtonHeight = ButtonLayout.Height;

    /// <summary>左边多宽：内容区的宽减去右边与中间那一段。</summary>
    public static int LeftWidth => GameMenuLayout.ContentWidth - PanelWidth - ColumnGap;

    /// <summary>右边看得见几行：内容区的高能放几整行。</summary>
    public static int PanelLines => GameMenuLayout.ContentHeight / LineScroll.LineStep;

    /// <summary>
    /// 左边那一栏多高：换人那一排紧跟着几级、经验条与点数是一组，隔一组是四项属性（一项一个按钮高），再隔一组是最下面那一排。
    /// </summary>
    public static int LeftHeight =>
        ButtonHeight + SwitchGap + (SummaryLines * UIMetrics.LineHeight) + ExperienceBarHeight + GroupGap + (4 * ButtonHeight) + GroupGap
        + ButtonHeight;

    /// <summary>写着 <paramref name="chars"/> 个字的按钮多宽：字加两边的内边距。</summary>
    public static int ButtonWidthFor(int chars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chars, 1);
        return (chars * UIMetrics.FontSize) + (2 * ButtonLayout.PaddingX);
    }
}
