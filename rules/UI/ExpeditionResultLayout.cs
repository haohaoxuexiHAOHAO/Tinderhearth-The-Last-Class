namespace Tinderhearth.Rules.UI;

/// <summary>
/// 结算那一屏怎么排：外框与委托板那一页一样大；页顶一张画好的结局小图，右边两行字；下面几组，一行一样，左边一列写是什么、
/// 右边写多少；去了的人一人一块，一排几块；右下角一个按钮。
/// </summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：照设计仓 spec/prd-first-expedition.md 的「界面与表现考虑」里结算那一屏那一条的先后排，
/// 作者实机看了再改这里的数。三组之间隔开、不加小标题：付了什么（时间、精力），拿到了什么与冒险评级，没成的才有丢了什么。
///
/// 最多带的人数都去了、又有丢了什么那一行，也要放得进外框，由测试判。这里的算式与代码仓 <c>src/UI/ExpeditionResultPanel.cs</c>
/// 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class ExpeditionResultLayout
{
    /// <summary>外框多宽，与委托板那一页一样：出征那几页看着是同一种面板。</summary>
    public const int FrameWidth = CommissionBoardLayout.FrameWidth;

    /// <summary>外框多高。</summary>
    public const int FrameHeight = CommissionBoardLayout.FrameHeight;

    /// <summary>浅底里放得下多宽。</summary>
    public const int ContentWidth = CommissionBoardLayout.ContentWidth;

    /// <summary>浅底里放得下多高。</summary>
    public const int ContentHeight = CommissionBoardLayout.ContentHeight;

    /// <summary>页顶多高：那张结局小图，右边两行字正好一样高。</summary>
    public const int HeaderHeight = UIMetrics.IconLarge;

    /// <summary>结局小图与右边那两行之间。</summary>
    public const int MarkGap = UIMetrics.Grid;

    /// <summary>页顶、各组与最下面那个按钮之间：两组之间那一档。</summary>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>同一组里一行与下一行之间。</summary>
    public const int RowGap = UIMetrics.Grid;

    /// <summary>左边那一列多宽：放得下四个字（「钱与物品」「冒险评级」）。</summary>
    public const int LabelColumnWidth = 6 * UIMetrics.Grid;

    /// <summary>左边那一列与右边之间。</summary>
    public const int ColumnGap = UIMetrics.Grid;

    /// <summary>右边多宽。</summary>
    public const int ValueColumnWidth = ContentWidth - LabelColumnWidth - ColumnGap;

    /// <summary>精力那一行一排几人。</summary>
    public const int MemberColumns = 5;

    /// <summary>精力那一行里一人与下一人之间：两样之间那一档，看得出哪个数是谁的。</summary>
    public const int MemberGap = 2 * UIMetrics.Grid;

    /// <summary>精力那一行里一人那一块多宽：一排几块加上块间距正好不超过右边的宽。</summary>
    public const int MemberWidth = (ValueColumnWidth - ((MemberColumns - 1) * MemberGap)) / MemberColumns;

    /// <summary>拿到了什么那一组几行：钱与物品、经验、押金、冒险评级。</summary>
    public const int GainedRows = 4;

    /// <summary>最下面那个按钮多高。</summary>
    public const int ButtonHeight = BagPageLayout.ButtonHeight;

    /// <summary><paramref name="members"/> 个人在精力那一行排成几排。</summary>
    public static int MemberRows(int members)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(members, 1);
        return (members + MemberColumns - 1) / MemberColumns;
    }

    /// <summary>付了什么那一组多高：时间一行，精力那几排紧挨着，像一段字里的几行。</summary>
    public static int PaidHeight(int members) => UIMetrics.LineHeight + RowGap + (MemberRows(members) * UIMetrics.LineHeight);

    /// <summary>拿到了什么那一组多高。</summary>
    public static int GainedHeight => (GainedRows * UIMetrics.LineHeight) + ((GainedRows - 1) * RowGap);

    /// <summary>整页多高：页顶、付了什么、拿到了什么、没成的再一行丢了什么、最下面那个按钮，加组与组之间的间距。</summary>
    /// <param name="members">去了几个人，主角算在内。</param>
    /// <param name="lost">有没有丢了什么那一行：委托完成没有。</param>
    public static int PageHeight(int members, bool lost) =>
        HeaderHeight + GroupGap + PaidHeight(members) + GroupGap + GainedHeight + (lost ? GroupGap + UIMetrics.LineHeight : 0)
            + GroupGap + ButtonHeight;

    /// <summary><paramref name="members"/> 个人去了、有没有丢了什么那一行，放不放得进外框里。</summary>
    public static bool Fits(int members, bool lost) => PageHeight(members, lost) <= ContentHeight;
}
