using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 技能说明框怎么排：字一行 20 个汉字、不超过 40 个，那一块高是行距的整数倍，右边留着细滚动条那一列，
/// 放不了那一行有没有，框都放得进一屏。
/// </summary>
public class SkillInfoLayoutTests
{
    [Fact]
    public void 字一行20个汉字_不超过40个()
    {
        Assert.Equal(20 * UIMetrics.FontSize, SkillInfoLayout.TextWidth);
        Assert.True(SkillInfoLayout.CharsPerLine <= 40);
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
