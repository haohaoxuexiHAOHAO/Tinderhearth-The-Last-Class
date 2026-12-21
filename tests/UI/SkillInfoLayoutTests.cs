using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 技能说明框怎么排：字一行不超过 40 个汉字，那一块高是行距的整数倍，右边留着细滚动条那一列，框放得进一屏。
/// 几个数是先排的那一版，这里只核它们守着的规矩。
/// </summary>
public class SkillInfoLayoutTests
{
    /// <summary>一行不超过 40 个汉字（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」）；一行几个字是先排的数，这里不核它是几。</summary>
    [Fact]
    public void 字一行不超过40个汉字_宽照字数算()
    {
        Assert.InRange(SkillInfoLayout.CharsPerLine, 1, 40);
        Assert.Equal(SkillInfoLayout.CharsPerLine * UIMetrics.FontSize, SkillInfoLayout.TextWidth);
    }

    [Fact]
    public void 那一块的高是行距的整数倍_右边留着细滚动条那一列()
    {
        Assert.Equal(0, SkillInfoLayout.BodyHeight % LineScroll.LineStep);
        Assert.Equal(SkillInfoLayout.TextWidth, LineScroll.TextWidth(SkillInfoLayout.BodyWidth));
    }

    [Fact]
    public void 框放得进一屏()
    {
        Assert.True(
            SkillInfoLayout.Fits,
            $"框 {SkillInfoLayout.FrameWidth} × {SkillInfoLayout.FrameHeight}，一屏 {UIMetrics.BaseWidth} × {UIMetrics.BaseHeight}");
    }

    [Fact]
    public void 名字那一行与下面那一块字之间空两组之间那一档()
    {
        Assert.Equal(2 * UIMetrics.Grid, SkillInfoLayout.GroupGap);
        Assert.Equal(
            (2 * SkillInfoLayout.Padding) + UIMetrics.LineHeight + SkillInfoLayout.GroupGap + SkillInfoLayout.BodyHeight,
            SkillInfoLayout.FrameHeight);
    }
}
