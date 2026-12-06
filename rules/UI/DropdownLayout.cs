namespace Tinderhearth.Rules.UI;

/// <summary>
/// 下拉框怎么排：按钮上写现在挑的那一样、右边一个朝下的迷你记号；按下去，按钮正下方列出能挑的几样，一样一行。
/// </summary>
/// <remarks>
/// 全部用画好的件拼：按钮是带字的按钮那一套，列表是给小弹层的深色细框，一行是列表行那两张（现在那一样、焦点那一圈）。
/// 列表行那两张只横向拉得开，所以一行的高就是那张件的高，与一行字一样高。
///
/// 按钮的宽照最长的那一样定：挑了哪一样按钮都不变宽窄，后面那几个按钮不跟着挪。列表与按钮一样宽，
/// 一行里放得下最长的那一样（测试判）。
/// </remarks>
public static class DropdownLayout
{
    /// <summary>按钮里的字离按钮的左右边多远：像素主题里带字的按钮那一项取面板内边距。</summary>
    public const int ButtonPadding = UIMetrics.PanelPadding;

    /// <summary>按钮里的字与右边那个朝下的记号隔多远：组内间距。</summary>
    public const int IconGap = UIMetrics.ItemGap;

    /// <summary>列表离按钮多远：按钮与它的列表是一组，取组内间距。</summary>
    public const int ListGap = UIMetrics.ItemGap;

    /// <summary>列表那一圈框到里面那几行多远：小弹层那件深色细框，与面板内边距同一档。</summary>
    public const int ListPadding = UIMetrics.PanelPadding;

    /// <summary>一行里的字离那一行的左右边多远：列表行那两张件的圆角占的那一段。</summary>
    public const int RowPadding = UIMetrics.PanelPadding;

    /// <summary>一行多高：列表行那张件的高（<c>kit/row_selected</c>，竖着不拉）。</summary>
    public static int RowHeight => UIArtManifest.Find("kit", "row_selected").Size.Height;

    /// <summary>按钮多宽：最长那一样的字（一个字按一个全宽字算）、记号与两边的内容边距。</summary>
    /// <param name="longestChars">能挑的几样里最长的那一样几个字。</param>
    public static int ButtonWidth(int longestChars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(longestChars, 1);
        return (2 * ButtonPadding) + (longestChars * UIMetrics.FontSize) + IconGap + UIMetrics.Mini;
    }

    /// <summary>列表里一行放字的那一段多宽：列表与按钮一样宽，去掉框边距与行里的左右边距。</summary>
    /// <param name="longestChars">同 <see cref="ButtonWidth"/>。</param>
    public static int RowTextWidth(int longestChars) => ButtonWidth(longestChars) - (2 * ListPadding) - (2 * RowPadding);

    /// <summary>列表多高：几行，加上下两圈框边距。</summary>
    /// <param name="rows">能挑几样。</param>
    public static int ListHeight(int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        return (2 * ListPadding) + (rows * RowHeight);
    }
}
