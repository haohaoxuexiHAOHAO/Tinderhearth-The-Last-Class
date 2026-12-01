using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>委托板那一页怎么排：外框与游戏菜单外壳一样大、一条几行就几行字高、左右两列加起来正好是浅底那么宽、板上那几条放得进外框。</summary>
/// <remarks>
/// 放不下不报错：最下面那几条会顶出外框，而那只在板上条数多、每一条都接不了的那一天才看得到。所以按工程里配置的条数、每一条都是最高那种判一次。
/// 间距只用排版那三档（设计仓 production/界面绘制约定.md 的「排版：间距、行宽、行距与字色」一节）。
/// </remarks>
public class CommissionBoardLayoutTests
{
    [Fact]
    public void 外框与游戏菜单外壳一样大()
    {
        Assert.Equal(GameMenuLayout.ShellWidth, CommissionBoardLayout.FrameWidth);
        Assert.Equal(GameMenuLayout.ShellHeight, CommissionBoardLayout.FrameHeight);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void 一条几行就几行字高_加上下的内边距(int lines)
    {
        Assert.Equal((lines * UIMetrics.LineHeight) + (2 * CommissionBoardLayout.RowPadding), CommissionBoardLayout.RowHeight(lines));
        Assert.Throws<ArgumentOutOfRangeException>(() => CommissionBoardLayout.RowHeight(0));
    }

    [Fact]
    public void 左右两列加上间距与内边距正好是浅底那么宽()
    {
        Assert.Equal(
            CommissionBoardLayout.ContentWidth,
            CommissionBoardLayout.LabelColumnWidth + CommissionBoardLayout.ColumnGap + CommissionBoardLayout.TextColumnWidth
                + (2 * CommissionBoardLayout.RowPadding));
    }

    /// <summary>左边那一列放得下三个字的难度名，也放得下无门槛那个小记号加三个字。</summary>
    [Fact]
    public void 左边那一列放得下记号加三个字()
    {
        Assert.True(CommissionBoardLayout.LabelColumnWidth >= UIMetrics.Mini + CommissionBoardLayout.MarkGap + (3 * UIMetrics.FontSize));
    }

    [Fact]
    public void 间距只用排版那三档()
    {
        int[] allowed = [UIMetrics.ItemGap, UIMetrics.Grid, 2 * UIMetrics.Grid];

        Assert.All(
            new[]
            {
                CommissionBoardLayout.HeaderGap, CommissionBoardLayout.RowGap, CommissionBoardLayout.RowPadding,
                CommissionBoardLayout.ColumnGap, CommissionBoardLayout.FieldGap, CommissionBoardLayout.MarkGap,
            },
            gap => Assert.Contains(gap, allowed));
    }

    [Fact]
    public void 工程里配置的条数每一条都接不了时也放得进外框()
    {
        var size = ShippedCommissions.Content().Config.BoardSize;

        Assert.True(
            CommissionBoardLayout.Fits(size),
            $"委托板每天补满到 {size} 条，每一条都最高时那一页要 {CommissionBoardLayout.WorstPageHeight(size)} 高，"
                + $"外框里只有 {CommissionBoardLayout.ContentHeight}：条数改小，或者那一页改成按整行滚");
    }

    [Fact]
    public void 多一条放不下时判得出来()
    {
        var most = Enumerable.Range(1, 20).Last(CommissionBoardLayout.Fits);

        Assert.False(CommissionBoardLayout.Fits(most + 1));
        Assert.Equal(UIMetrics.LineHeight + CommissionBoardLayout.HeaderGap, CommissionBoardLayout.WorstPageHeight(0));
    }
}
