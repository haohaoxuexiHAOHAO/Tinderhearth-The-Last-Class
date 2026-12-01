using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>结算那一屏怎么排：与委托板那一页一样大、左边一列放得下四个字、精力那一行一排几块不超过右边的宽、最多的人去了也放得进外框。</summary>
/// <remarks>放不下不报错：最下面那个按钮会顶出外框，而那只在带的人多了、又没成的那一趟才看得到，所以照最多带的人数判一次。</remarks>
public class ExpeditionResultLayoutTests
{
    [Fact]
    public void 与委托板那一页一样大()
    {
        Assert.Equal(CommissionBoardLayout.FrameWidth, ExpeditionResultLayout.FrameWidth);
        Assert.Equal(CommissionBoardLayout.FrameHeight, ExpeditionResultLayout.FrameHeight);
    }

    /// <summary>页顶那张结局小图与右边两行字一样高。</summary>
    [Fact]
    public void 页顶的小图与右边两行字一样高()
    {
        Assert.Equal(UIMetrics.IconLarge, ExpeditionResultLayout.HeaderHeight);
        Assert.Equal(2 * UIMetrics.LineHeight, ExpeditionResultLayout.HeaderHeight);
    }

    [Fact]
    public void 左边那一列放得下四个字()
    {
        Assert.True(ExpeditionResultLayout.LabelColumnWidth >= 4 * UIMetrics.FontSize);
    }

    [Fact]
    public void 精力那一行一排几块加上块间距不超过右边的宽()
    {
        var row = (ExpeditionResultLayout.MemberColumns * ExpeditionResultLayout.MemberWidth)
            + ((ExpeditionResultLayout.MemberColumns - 1) * ExpeditionResultLayout.MemberGap);

        Assert.InRange(
            row, ExpeditionResultLayout.ValueColumnWidth - ExpeditionResultLayout.MemberColumns, ExpeditionResultLayout.ValueColumnWidth);
    }

    /// <summary>一块写「名字 -30」：四个字的名字、一个空格与「-99」，一个字按 12 宽宽松算，六个字宽。</summary>
    [Fact]
    public void 精力那一行一块放得下四个字的名字与扣了几点()
    {
        Assert.True(ExpeditionResultLayout.MemberWidth >= 6 * UIMetrics.FontSize);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(10, 2)]
    public void 去了几个人在精力那一行排成几排(int members, int rows)
    {
        Assert.Equal(rows, ExpeditionResultLayout.MemberRows(members));
    }

    [Fact]
    public void 最多带的人都去了_又有丢了什么那一行_也放得进外框()
    {
        var people = CommissionTemplate.LargestParty;

        Assert.True(
            ExpeditionResultLayout.Fits(people, lost: true),
            $"{people} 人去了又没成，那一屏要 {ExpeditionResultLayout.PageHeight(people, lost: true)} 高，外框里只有 {ExpeditionResultLayout.ContentHeight}");
    }

    [Fact]
    public void 间距只用排版那三档()
    {
        int[] allowed = [UIMetrics.ItemGap, UIMetrics.Grid, 2 * UIMetrics.Grid];

        Assert.All(
            new[]
            {
                ExpeditionResultLayout.MarkGap, ExpeditionResultLayout.GroupGap, ExpeditionResultLayout.RowGap,
                ExpeditionResultLayout.ColumnGap, ExpeditionResultLayout.MemberGap,
            },
            gap => Assert.Contains(gap, allowed));
    }
}
