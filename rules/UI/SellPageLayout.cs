using Tinderhearth.Rules.Foundation.Config;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 星空补给队跟前打开的收购那一页怎么排：外框与委托板一样大；顶上一行写跟谁交易、出售，右端写有多少钱；
/// 下面左边底板上是背包这一级，右边那一列写选中那一堆。
/// </summary>
/// <remarks>
/// 这一页没有参考图，是先拼的临时那一版，作者画好界面图之后整体换掉。骨架与背包页、订货页一样（<see cref="BagPageLayout"/>），
/// 只是它不在游戏菜单里，外框照委托板（<see cref="CommissionBoardLayout"/>）。背包那一边照背包这一级画，最大那一级也要放得下、
/// 右边那一列也要留得出一行字那么宽（测试判）。
/// 与代码仓 <c>src/UI/SellPanel.cs</c> 里的排法逐项对应：那边多了一行或改了间距，这里要跟着改。
/// </remarks>
public static class SellPageLayout
{
    /// <summary>外框多宽，与委托板那一页一样。</summary>
    public const int FrameWidth = CommissionBoardLayout.FrameWidth;

    /// <summary>外框多高，与委托板那一页一样。</summary>
    public const int FrameHeight = CommissionBoardLayout.FrameHeight;

    /// <summary>顶上那一行多高：一行带字的按钮。</summary>
    public const int ToolbarHeight = BagPageLayout.ButtonHeight;

    /// <summary>顶上那一行下面那一块多高：浅底里去掉顶上那一行与它下面那一段。底板与右边那一列都这么高。</summary>
    public const int BodyHeight = CommissionBoardLayout.ContentHeight - ToolbarHeight - BagPageLayout.GroupGap;

    /// <summary>价钱那几行有几行：每件多少，需求、供给、点差各一行，与订货页同几行。</summary>
    public const int PriceLineCount = OrderPageLayout.PriceLineCount;

    /// <summary>右边那一列头上那一块下面有几行：几件，价钱那几行，一共多少。</summary>
    public const int DetailLineCount = 1 + PriceLineCount + 1;

    /// <summary>右边那一列至少多宽：放得下一行 12 个全宽字，「这一样还没有价，卖不了」那一句不折行。</summary>
    public const int DetailMinWidth = 12 * UIMetrics.FontSize;

    /// <summary>右边那一列要多高：头上那一块，隔一组，下面那几行。</summary>
    public const int DetailHeight = BagPageLayout.DetailHeaderHeight + BagPageLayout.GroupGap + (DetailLineCount * UIMetrics.LineHeight);

    /// <summary>背包那一块几列宽时（<see cref="BagPageLayout.PageColumns"/>），右边那一列有多宽：浅底去掉底板与它们之间那一段。</summary>
    public static int DetailWidth(int bagColumns) =>
        CommissionBoardLayout.ContentWidth - BagPageLayout.FrameWidth(bagColumns) - BagPageLayout.GroupGap;

    /// <summary>背包这么大时放不放得下：右边那一列留得出 <see cref="DetailMinWidth"/>，背包那一块放得进下面那一块的高。</summary>
    /// <param name="bag">背包这一级的网格。</param>
    /// <param name="carryCount">随身栏几格。</param>
    public static bool Fits(GridSize bag, int carryCount)
    {
        var columns = BagPageLayout.PageColumns(bag.Width, carryCount);
        var rows = BagPageLayout.PageRows(bag.Height, carryCount);
        return DetailWidth(columns) >= DetailMinWidth
            && BagPageLayout.FrameHeightNeeded(rows, BagPageLayout.CarryRows(carryCount)) <= BodyHeight;
    }
}
