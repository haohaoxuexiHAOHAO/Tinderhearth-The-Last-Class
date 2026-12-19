using Tinderhearth.Rules.Foundation.Config;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 家旁边的货物箱那一页怎么排：外框与委托板一样大；页顶一行写这是哪儿、手上或指着的那一堆是什么；
/// 下面左边是箱里的网格，右边是背包，两块各有一行名字在上面。
/// </summary>
/// <remarks>
/// 这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。格子、底板与细滚动条都是作者画的件，量从
/// <see cref="BagPageLayout"/> 与 <see cref="LineScroll"/> 取。
/// 箱里的网格一行 <see cref="Columns"/> 格，东西多了往下多一行；看得见的那几行放不下时按整行竖着滚，一次一行
/// （设计仓 design/经济系统.md 的「货物箱」一节）。背包那一边照背包这一级画：随身栏那一排在上，隔一组是网格，
/// 与背包页同一个排法；背包各级里最大的那一级也要放得下（测试判）。
/// 与代码仓 <c>src/UI/CargoBoxPanel.cs</c> 里的排法逐项对应：那边多了一行或改了间距，这里要跟着改。
/// </remarks>
public static class CargoBoxLayout
{
    /// <summary>箱里的网格一行几格：与背包第一级一样宽。</summary>
    public const int Columns = 6;

    /// <summary>外框多宽，与委托板那一页一样。</summary>
    public const int FrameWidth = CommissionBoardLayout.FrameWidth;

    /// <summary>外框多高，与委托板那一页一样。</summary>
    public const int FrameHeight = CommissionBoardLayout.FrameHeight;

    /// <summary>页顶那一行与下面之间：两组之间那一档。</summary>
    public const int HeaderGap = BagPageLayout.GroupGap;

    /// <summary>每一块网格上面那一行名字与网格之间：组内那一档。</summary>
    public const int LabelGap = UIMetrics.ItemGap;

    /// <summary>页顶那一行下面那一块多高：浅底里去掉页顶那一行与它下面那一段。</summary>
    public const int BodyHeight = CommissionBoardLayout.ContentHeight - UIMetrics.LineHeight - HeaderGap;

    /// <summary>两块底板多高：下面那一块去掉名字那一行与它下面那一段。</summary>
    public const int GridFrameHeight = BodyHeight - UIMetrics.LineHeight - LabelGap;

    /// <summary>箱里看得见几行：底板上排得下几整行。</summary>
    public const int VisibleRows = (GridFrameHeight - (2 * BagPageLayout.FramePadding)) / UIMetrics.Cell;

    /// <summary>箱里看得见的那一片多宽：一行几格，加上右边一直留着的那一列细滚动条。</summary>
    public static int BoxViewWidth => BagPageLayout.GridWidth(Columns) + LineScroll.BarColumn;

    /// <summary>箱里看得见的那一片多高：看得见的那几行。</summary>
    public static int BoxViewHeight => BagPageLayout.GridHeight(VisibleRows);

    /// <summary>箱那一块底板多宽。</summary>
    public static int BoxFrameWidth => BoxViewWidth + (2 * BagPageLayout.FramePadding);

    /// <summary>背包那一块底板多宽：页上几列（背包这一级与随身栏那一排取宽的那个，见 <see cref="BagPageLayout.PageColumns"/>）。</summary>
    public static int BagFrameWidth(int columns) => BagPageLayout.FrameWidth(columns);

    /// <summary>
    /// 背包这么大时放不放得下：两块底板并排加上中间那一段不比浅底宽，背包那一块（随身栏那一排、那一段、网格）放得进底板里。
    /// </summary>
    /// <param name="bag">背包这一级的网格。</param>
    /// <param name="carryCount">随身栏几格。</param>
    public static bool Fits(GridSize bag, int carryCount)
    {
        var columns = BagPageLayout.PageColumns(bag.Width, carryCount);
        var rows = BagPageLayout.PageRows(bag.Height, carryCount);
        return BoxFrameWidth + BagPageLayout.GroupGap + BagFrameWidth(columns) <= CommissionBoardLayout.ContentWidth
            && BagPageLayout.FrameHeightNeeded(rows, BagPageLayout.CarryRows(carryCount)) <= GridFrameHeight;
    }

    /// <summary>
    /// 要看见从第 <paramref name="row"/> 行起、<paramref name="height"/> 行高的那一块，最上面该是第几行：
    /// 已经看得见就不动；在上面就滚到它在最上面，在下面就滚到它的最后一行在最下面。焦点走到看不见的那几行时照它滚。
    /// </summary>
    /// <param name="top">现在最上面是第几行。</param>
    /// <param name="row">那一块从第几行起，从 0 数。</param>
    /// <param name="height">那一块几行高，至少 1。</param>
    /// <param name="rows">箱里一共几行。</param>
    public static int Follow(int top, int row, int height, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        var wanted = row < top ? row : row + height > top + VisibleRows ? row + height - VisibleRows : top;
        return LineScroll.Clamp(wanted, rows, VisibleRows);
    }
}
