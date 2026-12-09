namespace Tinderhearth.Rules.UI;

/// <summary>准备页怎么排：外框与委托板那一页一样大，页顶一行，中间每人一格排成几列，最下面一行原因、一排按钮。</summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：照设计仓 design/界面系统.md 的「准备页」一节排，作者实机看了再改这里的数。
/// 一格三行：名字（前面一个勾选框）、还有几点精力与要花几点、带的兵器攻击（精力不够的写差多少）；格子一样大，
/// 不够的那一格不会把别的挤歪。一格分上下两块、各点各的：上面两行点了带上或放下这个人，下面那一行点了换兵器攻击。
/// 两块不叠在一起，十字键照位置在它们之间走。
/// 名册满了（主角加名册容量那么多人）也要放得下，由测试判。间距只用排版那三档。
///
/// 这里的算式与代码仓 <c>src/UI/ExpeditionPrepPanel.cs</c> 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class ExpeditionPrepLayout
{
    /// <summary>外框多宽，与委托板那一页一样：准备页压在它上面，正好盖住。</summary>
    public const int FrameWidth = CommissionBoardLayout.FrameWidth;

    /// <summary>外框多高。</summary>
    public const int FrameHeight = CommissionBoardLayout.FrameHeight;

    /// <summary>浅底里放得下多宽。</summary>
    public const int ContentWidth = CommissionBoardLayout.ContentWidth;

    /// <summary>浅底里放得下多高。</summary>
    public const int ContentHeight = CommissionBoardLayout.ContentHeight;

    /// <summary>一排几格。</summary>
    public const int Columns = 4;

    /// <summary>格与格之间，横竖一样：同一组里一行与下一行那一档。</summary>
    public const int CellGap = UIMetrics.Grid;

    /// <summary>一格的亮边到里面的字：组内那一档。</summary>
    public const int CellPadding = UIMetrics.ItemGap;

    /// <summary>一格几行字：名字、精力、带的兵器攻击或差多少。</summary>
    public const int CellLines = 3;

    /// <summary>勾选框与名字之间。</summary>
    public const int MarkGap = UIMetrics.ItemGap;

    /// <summary>一格多宽：一排几格加上格间距正好不超过浅底的宽。</summary>
    public const int CellWidth = (ContentWidth - ((Columns - 1) * CellGap)) / Columns;

    /// <summary>一格多高：几行字加上下的内边距。</summary>
    public const int CellHeight = (CellLines * UIMetrics.LineHeight) + (2 * CellPadding);

    /// <summary>一格上面那一块多高：上边的内边距加名字与精力两行。</summary>
    public const int CellTopHeight = CellPadding + (2 * UIMetrics.LineHeight);

    /// <summary>一格下面那一块多高：带的兵器攻击（或差多少）那一行加下边的内边距。两块加起来正好一格。</summary>
    public const int CellBottomHeight = UIMetrics.LineHeight + CellPadding;

    /// <summary>页顶那一行与下面那些格子之间：两组之间那一档。</summary>
    public const int HeaderGap = 2 * UIMetrics.Grid;

    /// <summary>格子与最下面那一组之间：两组之间那一档。</summary>
    public const int FooterGap = 2 * UIMetrics.Grid;

    /// <summary>最下面那一组多高：出不了发的原因一行（出得去时空着，位置留着），隔一个组内间距，一排带字的按钮。</summary>
    public const int FooterHeight = UIMetrics.LineHeight + UIMetrics.ItemGap + BagPageLayout.ButtonHeight;

    /// <summary><paramref name="count"/> 个人排成几排。</summary>
    public static int Rows(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return (count + Columns - 1) / Columns;
    }

    /// <summary>格子那一片多高。</summary>
    public static int GridHeight(int count)
    {
        var rows = Rows(count);
        return (rows * CellHeight) + ((rows - 1) * CellGap);
    }

    /// <summary>整页多高：页顶一行、格子那一片、最下面那一组，加两组之间的间距。</summary>
    public static int PageHeight(int count) => UIMetrics.LineHeight + HeaderGap + GridHeight(count) + FooterGap + FooterHeight;

    /// <summary><paramref name="count"/> 个人放不放得进外框里。</summary>
    public static bool Fits(int count) => PageHeight(count) <= ContentHeight;
}
