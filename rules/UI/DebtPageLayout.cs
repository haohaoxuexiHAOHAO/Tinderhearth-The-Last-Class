namespace Tinderhearth.Rules.UI;

/// <summary>
/// 债务那一页怎么排：顶上一行左边写欠的是谁的钱、右端写有多少钱；隔一组是债那几行；再隔一组是「还多少」那几种，
/// 一种一行，左边一个按钮、右边一行写这一下怎么抵或为什么还不了。按钮那一行的高与组间距照 <see cref="BagPageLayout"/>。
/// </summary>
/// <remarks>
/// 这一页没有参考图，是先排的临时那一版，作者画好界面图之后整体换掉。都排在内容区那一块浅底上，不另套一层框。
/// 与代码仓 <c>src/UI/DebtPageView.cs</c> 里的排法逐项对应：那边多了一行或改了间距，这里要跟着改，否则「放得下」那一条测试判的就不是画出来的那一页。
/// </remarks>
public static class DebtPageLayout
{
    /// <summary>债那几行有几行：还欠本金、欠着的利息、每季利率、这一季末会记多少。</summary>
    public const int FactLineCount = 4;

    /// <summary>「还多少」那几行之间隔多少。</summary>
    public const int ChoiceGap = UIMetrics.ItemGap;

    /// <summary>按钮上最长那一句有几个字：「能还多少还多少」。</summary>
    public const int ChoiceLabelChars = 7;

    /// <summary>「还多少」那几个按钮一样宽：最长那一句的字，左右各留一圈内边距。</summary>
    public const int ChoiceButtonWidth = (ChoiceLabelChars * UIMetrics.FontSize) + (2 * UIMetrics.PanelPadding);

    /// <summary>按钮右边那一行多宽：内容区去掉按钮与它们之间那一段；写不下时末尾写省略号，全句在还之前那一问里。</summary>
    public static int ChoiceLineWidth => GameMenuLayout.ContentWidth - ChoiceButtonWidth - BagPageLayout.GroupGap;

    /// <summary>这一页要多高：顶上一行，隔一组，债那几行，隔一组，「还多少」那几行。放得进内容区才画得下（测试判）。</summary>
    /// <param name="choices">「还多少」有几种，至少一种。</param>
    public static int Height(int choices)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(choices, 1);
        return BagPageLayout.ToolbarHeight + BagPageLayout.GroupGap + (FactLineCount * UIMetrics.LineHeight) + BagPageLayout.GroupGap
            + (choices * BagPageLayout.ButtonHeight) + ((choices - 1) * ChoiceGap);
    }
}
