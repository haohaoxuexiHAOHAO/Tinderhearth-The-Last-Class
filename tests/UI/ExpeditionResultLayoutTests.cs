using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 结算那一屏怎么排：与委托板那一页一样大、左边一列放得下四个字、精力与经验那几行一排几块不超过右边的宽、
/// 页顶、中间那一块与按钮放得进外框，中间那一块一共几行照这一趟的账算。
/// </summary>
/// <remarks>
/// 中间那一块按整行滚，带的人多、都升了级又没成的那一趟也读得全，所以不再判「最多带几人放得下」；
/// 要判的是看得见的那几行加上页顶与按钮放得进外框（放不下的话「回家」会顶出去），以及行数算得对：算少了，最后几行滚不到。
/// </remarks>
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

    /// <summary>中间那一块的高是整数行：滚到底时最上面那一行也完整。页顶、它与按钮连同两段间距放得进外框。</summary>
    [Fact]
    public void 中间那一块是整数行_连同页顶与按钮放得进外框()
    {
        Assert.True(ExpeditionResultLayout.BodyLines >= 1);
        Assert.Equal(ExpeditionResultLayout.BodyLines * LineScroll.LineStep, ExpeditionResultLayout.BodyHeight);
        Assert.True(
            ExpeditionResultLayout.HeaderHeight + ExpeditionResultLayout.GroupGap + ExpeditionResultLayout.BodyHeight
                + ExpeditionResultLayout.GroupGap + ExpeditionResultLayout.ButtonHeight
                <= ExpeditionResultLayout.ContentHeight);
    }

    /// <summary>一行连同右边一直留着的细滚动条那一列，正好是浅底的宽。</summary>
    [Fact]
    public void 一行连同细滚动条那一列正好是浅底的宽()
    {
        Assert.Equal(ExpeditionResultLayout.ContentWidth, ExpeditionResultLayout.RowWidth + LineScroll.BarColumn);
    }

    [Fact]
    public void 精力那一行一排几块加上块间距不超过右边的宽()
    {
        var row = (ExpeditionResultLayout.MemberColumns * ExpeditionResultLayout.MemberWidth)
            + ((ExpeditionResultLayout.MemberColumns - 1) * ExpeditionResultLayout.MemberGap);

        Assert.InRange(
            row, ExpeditionResultLayout.ValueColumnWidth - ExpeditionResultLayout.MemberColumns, ExpeditionResultLayout.ValueColumnWidth);
    }

    /// <summary>
    /// 经验那一行一块写「名字 +120」，升了级的下面写「升到 30 级」：四个字的名字、半个字宽的空格与「+999」（两个字宽），
    /// 六个半字宽；下面那一句五个字宽。一个字按 12 宽宽松算。精力那一块写「名字 -30」，比它窄。
    /// </summary>
    [Fact]
    public void 经验那一行一块放得下四个字的名字与三位数_升了级那一句也放得下()
    {
        Assert.True(ExpeditionResultLayout.MemberWidth * 2 >= 13 * UIMetrics.FontSize);
        Assert.True(ExpeditionResultLayout.MemberWidth >= 5 * UIMetrics.FontSize);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(10, 3)]
    public void 去了几个人在精力那一行排成几排(int members, int rows)
    {
        Assert.Equal(rows, ExpeditionResultLayout.MemberRows(members));
    }

    /// <summary>一人一块照先后一排几块；一排里有人升了级那一排占两行，别的排一行。一个人都没有是 0 行。</summary>
    [Fact]
    public void 一人一块的几排_有人升了级的那一排占两行()
    {
        Assert.Equal(0, ExpeditionResultLayout.GridLines([]));
        Assert.Equal(1, ExpeditionResultLayout.GridLines([false, false]));
        Assert.Equal(2, ExpeditionResultLayout.GridLines([false, true]));
        Assert.Equal(3, ExpeditionResultLayout.GridLines([false, false, false, false, true]));
        Assert.Equal(4, ExpeditionResultLayout.GridLines([true, false, false, false, true]));
    }

    /// <summary>
    /// 两个人去、委托完成、没人升级、没人在家：时间、精力一排，空一行，钱与物品、经验一排、押金、冒险评级，一共 7 行。
    /// 有人在家多一排他们的；没成的再空一行写丢了什么。
    /// </summary>
    [Theory]
    [InlineData(false, false, 0, 7)]
    [InlineData(true, false, 0, 8)]
    [InlineData(false, false, 1, 8)]
    [InlineData(false, true, 0, 9)]
    [InlineData(true, true, 1, 11)]
    public void 中间那一块几行照这一趟的账算(bool leveledUp, bool lost, int home, int lines)
    {
        Assert.Equal(lines, ExpeditionResultLayout.LinesOf(2, [false, leveledUp], [.. Enumerable.Repeat(false, home)], lost));
    }

    /// <summary>
    /// 带满人、都升了级、名册里还有人在家、又没成的那一趟：行数比看得见的多，要滚；工程里最多带几人都照这一条算得出来，不抛。
    /// </summary>
    [Fact]
    public void 带满人都升了级又没成的那一趟要滚_照样算得出几行()
    {
        var people = CommissionTemplate.LargestParty;

        var lines = ExpeditionResultLayout.LinesOf(people, [.. Enumerable.Repeat(true, people)], [true], lost: true);

        Assert.True(lines > ExpeditionResultLayout.BodyLines, $"{people} 人那一趟 {lines} 行，看得见 {ExpeditionResultLayout.BodyLines} 行");
        Assert.True(LineScroll.BarShown(lines, ExpeditionResultLayout.BodyLines));
    }

    [Fact]
    public void 经验给的块数与去了几个人对不上当场报错()
    {
        Assert.Throws<ArgumentException>(() => ExpeditionResultLayout.LinesOf(2, [false], [], lost: false));
    }

    [Fact]
    public void 间距只用排版那三档()
    {
        int[] allowed = [UIMetrics.ItemGap, UIMetrics.Grid, 2 * UIMetrics.Grid];

        Assert.All(
            new[]
            {
                ExpeditionResultLayout.MarkGap, ExpeditionResultLayout.GroupGap, ExpeditionResultLayout.ColumnGap,
                ExpeditionResultLayout.MemberGap,
            },
            gap => Assert.Contains(gap, allowed));
    }
}
