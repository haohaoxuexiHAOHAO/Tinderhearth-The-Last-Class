using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 技能说明框怎么排：字一行不超过 40 个汉字，那一块高是行距的整数倍，右边留着细滚动条那一列，
/// 放不了那一行有没有，框都放得进一屏。几个数是先排的那一版，这里只核它们守着的规矩。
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 放不了那一行有没有_框都放得进一屏(bool unusable)
    {
        Assert.True(
            SkillInfoLayout.Fits(unusable),
            $"框 {SkillInfoLayout.FrameWidth} × {SkillInfoLayout.FrameHeight(unusable)}，一屏 {UIMetrics.BaseWidth} × {UIMetrics.BaseHeight}");
    }

    [Fact]
    public void 间距照三档_组里8_组与组之间16()
    {
        Assert.Equal(UIMetrics.Grid, SkillInfoLayout.HeaderRowGap);
        Assert.Equal(2 * UIMetrics.Grid, SkillInfoLayout.GroupGap);
        Assert.Equal(
            SkillInfoLayout.FrameHeight(false) + SkillInfoLayout.HeaderRowGap + UIMetrics.LineHeight,
            SkillInfoLayout.FrameHeight(true));
    }
}
