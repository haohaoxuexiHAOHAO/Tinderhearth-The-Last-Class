using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 战斗日志那一页怎么排：字一行不超过 40 个汉字，那一块高是行距的整数倍，右边留着细滚动条那一列，框放得进一屏，
/// 间距与技能说明框一样。几个数是先排的那一版，这里只核它们守着的规矩。
/// </summary>
public class BattleLogLayoutTests
{
    /// <summary>一行不超过 40 个汉字（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」）；一行几个字是先排的数，这里不核它是几。</summary>
    [Fact]
    public void 字一行不超过40个汉字_宽照字数算()
    {
        Assert.InRange(BattleLogLayout.CharsPerLine, 1, 40);
        Assert.Equal(BattleLogLayout.CharsPerLine * UIMetrics.FontSize, BattleLogLayout.TextWidth);
    }

    [Fact]
    public void 那一块的高是行距的整数倍_右边留着细滚动条那一列()
    {
        Assert.Equal(0, BattleLogLayout.BodyHeight % LineScroll.LineStep);
        Assert.Equal(BattleLogLayout.TextWidth, LineScroll.TextWidth(BattleLogLayout.BodyWidth));
    }

    [Fact]
    public void 框放得进一屏()
    {
        Assert.True(
            BattleLogLayout.Fits,
            $"框 {BattleLogLayout.FrameWidth} × {BattleLogLayout.FrameHeight}，一屏 {UIMetrics.BaseWidth} × {UIMetrics.BaseHeight}");
    }

    [Fact]
    public void 框边与组与组之间的间距与技能说明框一样()
    {
        Assert.Equal((SkillInfoLayout.Padding, SkillInfoLayout.GroupGap), (BattleLogLayout.Padding, BattleLogLayout.GroupGap));
        Assert.Equal(
            (2 * BattleLogLayout.Padding) + UIMetrics.LineHeight + BattleLogLayout.GroupGap + BattleLogLayout.BodyHeight,
            BattleLogLayout.FrameHeight);
    }
}
