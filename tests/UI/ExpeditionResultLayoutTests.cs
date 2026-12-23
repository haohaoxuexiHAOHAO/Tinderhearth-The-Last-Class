using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 结算那一屏怎么排：与委托板那一页一样大、左边一列放得下四个字、精力与经验那两行一排几块不超过右边的宽、
/// 工程里的委托带满人也放得进外框。
/// </summary>
/// <remarks>放不下不报错：最下面那个按钮会顶出外框，而那只在带的人多了、都升了级又没成的那一趟才看得到，所以照最难排的那一趟判。</remarks>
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

    /// <summary>
    /// 经验那一行一块写「名字 +120」，升了级的下面写「升到 30 级」：四个字的名字、半个字宽的空格与「+999」（两个字宽），
    /// 六个半字宽；下面那一句五个字宽。一个字按 12 宽算，与精力那一块同一套算法。
    /// </summary>
    [Fact]
    public void 经验那一行一块放得下四个字的名字与三位数_升了级那一句也放得下()
    {
        Assert.True(ExpeditionResultLayout.MemberWidth * 2 >= 13 * UIMetrics.FontSize);
        Assert.True(ExpeditionResultLayout.MemberWidth >= 5 * UIMetrics.FontSize);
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

    /// <summary>
    /// 最难排的那一趟：去的人都升了级、又没成。工程里每一条委托最多带几人都要放得进；放不下的话，带满人的那一趟「回家」会顶出外框。
    /// 一人一块、升了级多一行，现在最多放得下 <see cref="ExpeditionResultLayout.MostMembers"/> 人：要带更多人的委托之前先改排法。
    /// </summary>
    [Fact]
    public void 工程里的委托带满人_都升了级又没成_也放得进外框()
    {
        var people = ShippedCommissions.Content().Templates.Values.Max(t => t.MaxParty);

        Assert.True(
            ExpeditionResultLayout.Fits(people, lost: true, leveledUp: true),
            $"{people} 人去了、都升了级又没成，那一屏要 {ExpeditionResultLayout.PageHeight(people, lost: true, leveledUp: true)} 高，"
                + $"外框里只有 {ExpeditionResultLayout.ContentHeight}：最多放得下 {ExpeditionResultLayout.MostMembers} 人");
    }

    /// <summary>最多放得下几个人是数出来的：再多一个就放不下。</summary>
    [Fact]
    public void 最多放得下几个人_再多一个就放不下()
    {
        var most = ExpeditionResultLayout.MostMembers;

        Assert.True(most >= 1);
        Assert.True(ExpeditionResultLayout.Fits(most, lost: true, leveledUp: true));
        Assert.False(ExpeditionResultLayout.Fits(most + 1, lost: true, leveledUp: true));
    }

    /// <summary>经验那几排与精力那一行一样排；有人升了级的那一排多一行。</summary>
    [Theory]
    [InlineData(1, false, 16)]
    [InlineData(1, true, 32)]
    [InlineData(5, false, 16)]
    [InlineData(6, true, 64)]
    public void 经验那几排一排一行_有人升了级多一行(int members, bool leveledUp, int height)
    {
        Assert.Equal(height, ExpeditionResultLayout.ExperienceHeight(members, leveledUp));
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
