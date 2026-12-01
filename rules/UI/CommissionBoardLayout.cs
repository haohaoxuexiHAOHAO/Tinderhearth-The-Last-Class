namespace Tinderhearth.Rules.UI;

/// <summary>委托板那一页怎么排：外框多大、页顶那一行与下面那几条隔多远、一条里左右两列多宽、最多几行、放不放得下。</summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：照设计仓 design/界面系统.md 的「游戏菜单上：派工、委托板、订货与建造下单」一节里委托板页要写的那几样排，作者实机看了再改这里的数。
/// 外框与游戏菜单外壳一样大、同一圈厚框与浅底（游戏菜单里委托板那一页归设计仓台账 UI-26，两处看着是同一种面板）。
/// 一条是一块：左边一列写难度，无门槛那一条在它下面写「无门槛」；右边一行目标、一行代价，接不下的再多一行原因。
/// 间距只用排版那三档（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」一节）。
///
/// 这里的算式与代码仓 <c>src/UI/CommissionBoardPanel.cs</c> 里那几层容器逐项对应：那边加一层或改了间距，这里要跟着改，
/// 否则「放得下」那几条测试判的就不是画出来的那一页。
/// </remarks>
public static class CommissionBoardLayout
{
    /// <summary>外框多宽，与游戏菜单外壳一样。</summary>
    public const int FrameWidth = GameMenuLayout.ShellWidth;

    /// <summary>外框多高，与游戏菜单外壳一样。这一页没有页签，整块都是外框。</summary>
    public const int FrameHeight = GameMenuLayout.ShellHeight;

    /// <summary>浅底里放得下多宽：外框与浅底的内边距照游戏菜单那两档。</summary>
    public const int ContentWidth = FrameWidth - (2 * GameMenuLayout.FramePadding) - (2 * GameMenuLayout.InsetPadding);

    /// <summary>浅底里放得下多高。</summary>
    public const int ContentHeight = FrameHeight - (2 * GameMenuLayout.FramePadding) - (2 * GameMenuLayout.InsetPadding);

    /// <summary>页顶那一行与下面那几条之间：两组之间那一档。</summary>
    public const int HeaderGap = 2 * UIMetrics.Grid;

    /// <summary>一条与下一条之间：同一组里一行与下一行那一档。</summary>
    public const int RowGap = UIMetrics.Grid;

    /// <summary>一条的亮边到里面的字：组内那一档。</summary>
    public const int RowPadding = UIMetrics.ItemGap;

    /// <summary>左边那一列多宽：放得下三个字的难度名与「无门槛」。</summary>
    public const int LabelColumnWidth = 6 * UIMetrics.Grid;

    /// <summary>左边那一列与右边之间。</summary>
    public const int ColumnGap = UIMetrics.Grid;

    /// <summary>代价那一行里一样与下一样之间：两组之间那一档，比一样里面字与数之间的空格宽得多，看得出哪几个字是一样。</summary>
    public const int FieldGap = 2 * UIMetrics.Grid;

    /// <summary>原因那一行前面那把锁与字之间：组内那一档。</summary>
    public const int MarkGap = UIMetrics.ItemGap;

    /// <summary>右边那一列多宽：目标、代价与原因都在这么宽里排，放不下就折到下一行。</summary>
    public const int TextColumnWidth = ContentWidth - (2 * RowPadding) - LabelColumnWidth - ColumnGap;

    /// <summary>一条最多几行：目标一行、代价一行、原因一行，每一行都不折。</summary>
    public const int MaxRowLines = 3;

    /// <summary>一条多高：几行字，加上下的内边距。</summary>
    public static int RowHeight(int lines)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        return (lines * UIMetrics.LineHeight) + (2 * RowPadding);
    }

    /// <summary>板上 <paramref name="count"/> 条每一条都是最高那种时，页顶那一行加下面那几条一共多高。</summary>
    public static int WorstPageHeight(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return UIMetrics.LineHeight + HeaderGap + (count * RowHeight(MaxRowLines)) + (Math.Max(count - 1, 0) * RowGap);
    }

    /// <summary>板上 <paramref name="count"/> 条放不放得进外框里：每一条都是最高那种也放得下。</summary>
    public static bool Fits(int count) => WorstPageHeight(count) <= ContentHeight;
}
