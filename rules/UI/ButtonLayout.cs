namespace Tinderhearth.Rules.UI;

/// <summary>
/// 带字的按钮怎么排：字摆在作者画的按钮面上（素材清单里 <c>kit/button_*</c> 那四张，24×24，面 20×16 在 (2,2)）。
/// </summary>
/// <remarks>
/// 面以下那 6 行是按钮的厚边，字不压上去。按下那一张的面多出底下三行，字跟着往下挪一像素，跟图标按钮按下时图标往下挪
/// 一格一样。上下这两个数是那几张图的九宫格上下边距，有测试拿素材清单对它们：作者重画按钮、面挪了，这里先红。
/// </remarks>
public static class ButtonLayout
{
    /// <summary>按钮面的上边离按钮顶多远，像素。</summary>
    public const int FaceTop = 2;

    /// <summary>按钮面的下边离按钮底多远，像素：底下那一截厚边。</summary>
    public const int FaceBottom = 6;

    /// <summary>按下那一态字往下挪几像素。</summary>
    public const int PressedShift = 1;

    /// <summary>字离按钮左右两边多远，像素：面的左右各 2，再空 2。</summary>
    public const int PaddingX = UIMetrics.PanelPadding;

    /// <summary>带字的按钮多高：一行字加上下，正好是那几张图的高。</summary>
    public const int Height = FaceTop + UIMetrics.LineHeight + FaceBottom;
}
