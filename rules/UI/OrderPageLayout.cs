namespace Tinderhearth.Rules.UI;

/// <summary>
/// 订货那一页怎么排：顶上一行写哪一家店、订购与件数，右端写有多少钱；下面左边深色厚框里是货架，一样一格，
/// 右边那一列写选中那一样。与背包页同一个骨架，量都从 <see cref="BagPageLayout"/> 取。
/// </summary>
/// <remarks>
/// 货的格子照工作区根 desc/经营规则.md 的「背包与仓库」排成网格：商店的货也是网格，一样占一格，格子挨着格子。
/// 这一页没有参考图，是先排的临时那一版，作者画好界面图之后整体换掉。
/// 与代码仓 <c>src/UI/OrderPageView.cs</c> 里的排法逐项对应：那边多了一行或改了间距，这里要跟着改，否则「放得下」那几条测试判的就不是画出来的那一页。
/// </remarks>
public static class OrderPageLayout
{
    /// <summary>货架一行几格。</summary>
    public const int ShelfColumns = 8;

    /// <summary>右边那一列价钱那几行有几行：每件多少，需求、供给、点差各一行。</summary>
    public const int PriceLineCount = 4;

    /// <summary>价钱那几行下面那几行有几行：一共多少，钱够不够。</summary>
    public const int PayLineCount = 2;

    /// <summary>货架那么多样排成几行：几样不够一行也占一整行，一样都没有也留一行。</summary>
    public static int ShelfRows(int items)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(items);
        return Math.Max(1, (items + ShelfColumns - 1) / ShelfColumns);
    }

    /// <summary>第几样（从 0 数）在第几列、第几行。</summary>
    public static (int Column, int Row) PositionOf(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return (index % ShelfColumns, index / ShelfColumns);
    }

    /// <summary>深色厚框多宽。</summary>
    public static int FrameWidth => BagPageLayout.FrameWidth(ShelfColumns);

    /// <summary>货架那么多样要的高，加上下两圈厚框边距：放得进 <see cref="BagPageLayout.BodyHeight"/> 才画得下（测试判）。</summary>
    public static int FrameHeightNeeded(int items) =>
        BagPageLayout.GridHeight(ShelfRows(items)) + (2 * BagPageLayout.FramePadding);

    /// <summary>这一页不滚也放得下几样：厚框里排得下几行，每行 <see cref="ShelfColumns"/> 格。</summary>
    public static int MaxShelfItems =>
        (BagPageLayout.BodyHeight - (2 * BagPageLayout.FramePadding)) / UIMetrics.Cell * ShelfColumns;

    /// <summary>右边那一列多宽：内容区去掉厚框与它们之间那一段。</summary>
    public static int DetailWidth => BagPageLayout.DetailWidth(ShelfColumns);

    /// <summary>右边那一列要多高：头上那一块，隔一组，价钱那几行，隔一组，下面那两行。放得进按钮那一行下面那一块才画得下（测试判）。</summary>
    public static int DetailHeight =>
        BagPageLayout.DetailHeaderHeight + BagPageLayout.GroupGap + (PriceLineCount * UIMetrics.LineHeight)
            + BagPageLayout.GroupGap + (PayLineCount * UIMetrics.LineHeight);
}
