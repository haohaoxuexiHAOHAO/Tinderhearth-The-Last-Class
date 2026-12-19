namespace Tinderhearth.Rules.UI;

/// <summary>
/// 游戏菜单那一套的外壳怎么排：多大、顶层页签怎么压在外框顶边上、子页签多宽多高。
/// </summary>
/// <remarks>
/// 照设计仓 production/界面绘制约定.md「游戏菜单那一套」。外壳尺寸含顶上那排页签；页签最下面一行压在外框顶边那条线上，
/// 所以页签那一排与外框叠一行。页签是作者画的那四张（素材清单 <c>kit/tab_*</c>），像牌子一样放在面板上，子页签是同一组
/// 横着拉宽。各页里面怎么排跟各自的编号走，本类只管外壳与页签。
/// </remarks>
public static class GameMenuLayout
{
    /// <summary>外壳左右各离屏幕边多远。界面绘制约定定的推荐值，它让地图页那张城区底图放得下。</summary>
    public const int ScreenMarginX = 40;

    /// <summary>外壳上下各离屏幕边多远。</summary>
    public const int ScreenMarginY = 16;

    /// <summary>外壳宽，含顶上那排页签。改它要回去重算界面绘制约定里那个推荐尺寸的理由。</summary>
    public const int ShellWidth = UIMetrics.BaseWidth - (2 * ScreenMarginX);

    /// <summary>外壳高，含顶上那排页签。</summary>
    public const int ShellHeight = UIMetrics.BaseHeight - (2 * ScreenMarginY);

    /// <summary>顶层页签的图标放在页签底里的 (2,2)：底的一圈边框加一像素留白。</summary>
    public const int TabIconInset = 2;

    /// <summary>页签底多宽：小图标两侧各加一个图标内边距。作者画的页签底照这个数（测试判）。</summary>
    public const int TabWidth = UIMetrics.IconSmall + (2 * TabIconInset);

    /// <summary>页签底多高：比宽多一行，图标下面空三行（作者那四张，测试判）。</summary>
    public const int TabHeight = TabWidth + 1;

    /// <summary>页签之间空几像素，顶层与子页签一样（照模板量的）。</summary>
    public const int TabGap = 2;

    /// <summary>页签那一排与外框叠几行：页签最下面一行压在外框顶边那条线上。</summary>
    public const int TabOverlap = 1;

    /// <summary>第一个顶层页签离外框左边多远：外框左上那个角（作者那张外框的九宫格左边距 8）之后空一像素。</summary>
    /// <remarks>有测试拿素材清单里那张外框的左边距对它：作者重画外框、角变大，这里跟着改。</remarks>
    public const int TabRowInsetX = 9;

    /// <summary>子页签里字的左右留白，一个两字标签的子页签因此是 40 宽（界面绘制约定）。</summary>
    public const int SubTabPaddingX = UIMetrics.Grid;

    /// <summary>
    /// 外框到里面的东西多远：排版那一节「两组之间、面板外框到里面的东西」那一档。作者那张外框的放置区域四周各 8，
    /// 这个数不比它小。
    /// </summary>
    public const int FramePadding = 2 * UIMetrics.Grid;

    /// <summary>内容区（子页签下面那一大块羊皮纸）到里面的东西多远：那张图的放置区域四周各 8。</summary>
    public const int InsetPadding = UIMetrics.Grid;

    /// <summary>页签名字那个小窗到里面的字多远：作者画的深色小弹层，放置区域四周各 8。</summary>
    public const int TabNamePadding = UIMetrics.Grid;

    /// <summary>子页签那一行多高：页签那张图的高，子页签只横着拉宽。</summary>
    public const int SubTabRowHeight = TabHeight;

    /// <summary>子页签里那一行字离页签顶多远：跟顶层页签的图标一样摆在描边里面一像素；下面剩的那几行是页签的底边。</summary>
    public const int SubTabTextTop = TabIconInset;

    /// <summary>
    /// 有子页签的那几页，内容区里面放得下多高：外框去掉压着页签的那一截、外框的内边距、子页签那一行与内容区自己的内边距。
    /// </summary>
    /// <remarks>
    /// 这个算式与游戏菜单里那几层容器的实际排法逐项对应（代码仓 <c>src/UI/GameMenuPanel.cs</c> 与 <c>src/UI/PixelTheme.cs</c>）：
    /// 改了那边的间距或内边距，这里要跟着改，否则「放得下」那几条测试判的就不是画出来的那一块。
    /// </remarks>
    public static int ContentHeight =>
        ShellHeight - (TabHeight - TabOverlap) - (2 * FramePadding) - SubTabRowHeight - (2 * InsetPadding);

    /// <summary>内容区里面放得下多宽。</summary>
    public static int ContentWidth => ShellWidth - (2 * FramePadding) - (2 * InsetPadding);
}
