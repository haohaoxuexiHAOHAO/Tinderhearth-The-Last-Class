namespace Tinderhearth.Rules.UI;

/// <summary>
/// 技能说明框怎么排：一圈说明框的浅色细框，上面一组是名字、放不了时再一行为什么，下面一组是一块按整行滚的字，
/// 字右边一直留着细滚动条那一列。框摆在屏幕正中。
/// </summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：框是说明框那一件（<c>kit/frame_thin_light</c>），字一行 20 个汉字左右、
/// 成段的字行距 18、组与组之间空 16、组里一行与下一行之间空 8，照设计仓 production/界面绘制约定.md 的
/// 「排版：间距、行宽、行距与字色」；作者实机看了再改这里的数。
///
/// 这里的算式与代码仓 src/UI/SkillInfoDialog.cs 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class SkillInfoLayout
{
    /// <summary>字那一块一行放几个汉字：说明框推荐 20 字左右一行。</summary>
    public const int CharsPerLine = 20;

    /// <summary>字那一块多宽。</summary>
    public const int TextWidth = CharsPerLine * UIMetrics.FontSize;

    /// <summary>字那一块连同右边留给细滚动条的那一列多宽；名字与放不了的那一行也照这个宽折行。</summary>
    public const int BodyWidth = TextWidth + LineScroll.BarColumn;

    /// <summary>字那一块看得见几行。</summary>
    public const int VisibleLines = 10;

    /// <summary>字那一块多高：看得见的行数乘一行的高。</summary>
    public const int BodyHeight = VisibleLines * LineScroll.LineStep;

    /// <summary>框边到里面的字多远：框的内边距那一档。</summary>
    public const int Padding = UIMetrics.Grid;

    /// <summary>名字与放不了的那一行之间：同一组里一行与下一行之间那一档。</summary>
    public const int HeaderRowGap = UIMetrics.Grid;

    /// <summary>左上那个技能图标与名字之间空多少：组内那一档。图标是一个小图标，与名字那一行一样高，直接放在框上、不加框。</summary>
    public const int IconGap = UIMetrics.ItemGap;

    /// <summary>名字那一行多宽：去掉左边的图标与它后面那一段，照这个宽折行。</summary>
    public const int NameWidth = BodyWidth - UIMetrics.IconSmall - IconGap;

    /// <summary>上面那一组与下面那一块字之间：两组之间那一档。</summary>
    public const int GroupGap = 2 * UIMetrics.Grid;

    /// <summary>框多宽。</summary>
    public const int FrameWidth = BodyWidth + (2 * Padding);

    /// <summary>框多高：名字一行，放不了时多一行，加上那一块字与中间的间距。</summary>
    /// <param name="unusable">有没有放不了的那一行。</param>
    public static int FrameHeight(bool unusable) =>
        (2 * Padding) + UIMetrics.LineHeight + (unusable ? HeaderRowGap + UIMetrics.LineHeight : 0) + GroupGap + BodyHeight;

    /// <summary>框放不放得进一屏：四边各留一道安全边距。</summary>
    /// <param name="unusable">有没有放不了的那一行。</param>
    public static bool Fits(bool unusable) =>
        FrameWidth <= UIMetrics.BaseWidth - (2 * UIMetrics.SafeMargin)
            && FrameHeight(unusable) <= UIMetrics.BaseHeight - (2 * UIMetrics.SafeMargin);
}
