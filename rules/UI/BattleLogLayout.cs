namespace Tinderhearth.Rules.UI;

/// <summary>
/// 战斗日志那一页怎么排：一圈说明框的浅色细框，上面一行「战斗日志」，下面一块按整行滚的字，一件事一行，
/// 字右边一直留着细滚动条那一列。框摆在屏幕正中。
/// </summary>
/// <remarks>
/// 这是先排的那一版，作者没给参考图：框与技能说明框是同一件（<c>kit/frame_thin_light</c>），框边到字、上面那一行到下面那一块
/// 隔多少也照它（<see cref="SkillInfoLayout"/>）。一行比说明框宽：一下打成什么样那一句有三十来个字，20 个一行的话差不多每一条
/// 都折成两行；一条一行的单子不是成段的字，眼睛不用找下一行的开头，所以放宽到 32 个，仍在一行 40 个汉字的上限里
/// （设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」）。作者实机看了再改这里的数。
///
/// 这里的算式与代码仓 src/UI/BattleLogDialog.cs 里那几层容器逐项对应：那边改了间距或加了一行，这里要跟着改。
/// </remarks>
public static class BattleLogLayout
{
    /// <summary>字那一块一行放几个汉字。</summary>
    public const int CharsPerLine = 32;

    /// <summary>字那一块多宽。</summary>
    public const int TextWidth = CharsPerLine * UIMetrics.FontSize;

    /// <summary>字那一块连同右边留给细滚动条的那一列多宽；上面那一行也照这个宽。</summary>
    public const int BodyWidth = TextWidth + LineScroll.BarColumn;

    /// <summary>字那一块看得见几行。</summary>
    public const int VisibleLines = 12;

    /// <summary>字那一块多高：看得见的行数乘一行的高。</summary>
    public const int BodyHeight = VisibleLines * LineScroll.LineStep;

    /// <summary>框边到里面的字多远，与技能说明框一样。</summary>
    public const int Padding = SkillInfoLayout.Padding;

    /// <summary>上面那一行与下面那一块字之间，与技能说明框一样。</summary>
    public const int GroupGap = SkillInfoLayout.GroupGap;

    /// <summary>框多宽。</summary>
    public const int FrameWidth = BodyWidth + (2 * Padding);

    /// <summary>框多高：上面一行，加上那一块字与中间的间距。</summary>
    public const int FrameHeight = (2 * Padding) + UIMetrics.LineHeight + GroupGap + BodyHeight;

    /// <summary>框放不放得进一屏：四边各留一道安全边距。</summary>
    public static bool Fits =>
        FrameWidth <= UIMetrics.BaseWidth - (2 * UIMetrics.SafeMargin)
            && FrameHeight <= UIMetrics.BaseHeight - (2 * UIMetrics.SafeMargin);
}
