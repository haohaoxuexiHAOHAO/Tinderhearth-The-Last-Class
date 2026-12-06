using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>准备页怎么排：与委托板那一页一样大、一排几格加格间距不超过浅底、名册满了也放得进外框。</summary>
/// <remarks>放不下不报错：最下面那一排与出发按钮会顶出外框，而那只在名册里学生多了以后才看得到，所以照配置里的名册容量判一次。</remarks>
public class ExpeditionPrepLayoutTests
{
    [Fact]
    public void 与委托板那一页一样大_压在上面正好盖住()
    {
        Assert.Equal(CommissionBoardLayout.FrameWidth, ExpeditionPrepLayout.FrameWidth);
        Assert.Equal(CommissionBoardLayout.FrameHeight, ExpeditionPrepLayout.FrameHeight);
    }

    [Fact]
    public void 一排几格加上格间距不超过浅底的宽()
    {
        var row = (ExpeditionPrepLayout.Columns * ExpeditionPrepLayout.CellWidth)
            + ((ExpeditionPrepLayout.Columns - 1) * ExpeditionPrepLayout.CellGap);

        Assert.InRange(row, ExpeditionPrepLayout.ContentWidth - ExpeditionPrepLayout.Columns, ExpeditionPrepLayout.ContentWidth);
    }

    /// <summary>名字那一行放得下勾选框加七个字（「某某某（主角）」那么长）。</summary>
    [Fact]
    public void 一格放得下勾选框加七个字()
    {
        Assert.True(ExpeditionPrepLayout.CellWidth - (2 * ExpeditionPrepLayout.CellPadding)
            >= UIMetrics.IconSmall + ExpeditionPrepLayout.MarkGap + (7 * UIMetrics.FontSize));
    }

    [Fact]
    public void 一格三行字高加上下的内边距()
    {
        Assert.Equal((3 * UIMetrics.LineHeight) + (2 * ExpeditionPrepLayout.CellPadding), ExpeditionPrepLayout.CellHeight);
    }

    /// <summary>一格分上下两块、各点各的：上面两行、下面一行，两块加起来正好一格，不叠也不留缝。</summary>
    [Fact]
    public void 一格上面两行下面一行_两块加起来正好一格()
    {
        Assert.Equal(ExpeditionPrepLayout.CellPadding + (2 * UIMetrics.LineHeight), ExpeditionPrepLayout.CellTopHeight);
        Assert.Equal(UIMetrics.LineHeight + ExpeditionPrepLayout.CellPadding, ExpeditionPrepLayout.CellBottomHeight);
        Assert.Equal(ExpeditionPrepLayout.CellHeight, ExpeditionPrepLayout.CellTopHeight + ExpeditionPrepLayout.CellBottomHeight);
    }

    /// <summary>一排排满了才换下一排：一个人一排，正好一排那么多人还是一排，多一个人就两排。一排几格是先排的数，这里照它算。</summary>
    [Fact]
    public void 一排排满了才换下一排()
    {
        var columns = ExpeditionPrepLayout.Columns;

        Assert.Equal(1, ExpeditionPrepLayout.Rows(1));
        Assert.Equal(1, ExpeditionPrepLayout.Rows(columns));
        Assert.Equal(2, ExpeditionPrepLayout.Rows(columns + 1));
        Assert.Equal(3, ExpeditionPrepLayout.Rows((2 * columns) + 1));
    }

    [Fact]
    public void 名册满了主角加名册容量那么多人也放得进外框()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "config", "game.json");
        var people = GameConfig.Parse(File.ReadAllText(path)).RosterCapacity + 1;

        Assert.True(
            ExpeditionPrepLayout.Fits(people),
            $"主角加 {people - 1} 名学生，那一页要 {ExpeditionPrepLayout.PageHeight(people)} 高，外框里只有 {ExpeditionPrepLayout.ContentHeight}");
    }

    [Fact]
    public void 间距只用排版那三档()
    {
        int[] allowed = [UIMetrics.ItemGap, UIMetrics.Grid, 2 * UIMetrics.Grid];

        Assert.All(
            new[]
            {
                ExpeditionPrepLayout.CellGap, ExpeditionPrepLayout.CellPadding, ExpeditionPrepLayout.MarkGap,
                ExpeditionPrepLayout.HeaderGap, ExpeditionPrepLayout.FooterGap,
            },
            gap => Assert.Contains(gap, allowed));
    }
}
