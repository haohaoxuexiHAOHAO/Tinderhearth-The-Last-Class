using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>委托板的一天：上板满几天作废、补满到配置里那个条数、保底一条无门槛的、照种子与日期掷；冒险评级从点数推出档位。</summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「接委托」与「冒险评级与押金」，结构在设计仓 design/任务系统.md 的「委托板」一节。
/// 用的是测试用的那一份委托内容（<see cref="TestCommissions"/>）：板上三条，无门槛的模板一份、高那一档的两份。
/// </remarks>
public class CommissionBoardTests
{
    private static readonly GameDate Day5 = new(1, Season.Spring, 5);

    /// <summary>学生的平均等级：测试那一份委托从 1 级起两档都出，所以只关心别的那几条拿它。</summary>
    private const double AnyLevel = 1;

    private static CommissionContent Content => TestCommissions.Content;

    /// <summary>板上出到哪一档跟着学生等级：平均不到 3 级只出低那一档，到了 3 级两档都出。</summary>
    private static readonly CommissionContent Tiered = CommissionContent.Build(
        TestCommissions.Content.Templates,
        TestCommissions.Config with
        {
            BoardTiers =
            [
                new BoardTier { MinAverageLevel = 1, MaxDifficultyId = TestCommissions.Low },
                new BoardTier { MinAverageLevel = 3, MaxDifficultyId = TestCommissions.High },
            ],
        });

    /// <summary>学生平均不到 3 级，板上只有无门槛那一档：几个种子补出来都一样。</summary>
    [Theory]
    [InlineData(1, 1.0)]
    [InlineData(42, 2.5)]
    [InlineData(-7, 2.99)]
    public void 学生等级不够时板上只出低那几档(int seed, double averageLevel)
    {
        var board = new CommissionBoard();

        board.Refill(Tiered, seed, Day5, averageLevel);

        Assert.Equal(TestCommissions.Config.BoardSize, board.Posted.Count);
        Assert.All(board.Posted, p => Assert.Equal(TestCommissions.Free, p.TemplateId));
    }

    /// <summary>平均到了 3 级，高那一档也上得了板：换几个种子，总有一块板上有高那一档的。</summary>
    [Fact]
    public void 学生练上去以后难的也上板()
    {
        var hard = Enumerable.Range(0, 20).Any(seed =>
        {
            var board = new CommissionBoard();
            board.Refill(Tiered, seed, Day5, averageStudentLevel: 3);
            return board.Posted.Any(p => p.TemplateId != TestCommissions.Free);
        });

        Assert.True(hard);
    }

    [Fact]
    public void 学生的平均等级不到1当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CommissionBoard().Refill(Tiered, 1, Day5, averageStudentLevel: 0.5));
    }

    private static PostedCommission Hard(string id, GameDate postedOn) => new(id, postedOn, "plain");

    /// <summary>第五天往后数给定那么多天的那一天。</summary>
    private static GameDate Later(int days)
    {
        var date = Day5;
        for (var i = 0; i < days; i++)
        {
            date = date.Next();
        }

        return date;
    }

    private static bool IsFree(PostedCommission posted) => Content.IsNoThreshold(CommissionBoard.TemplateOf(posted, Content));

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void 还剩几天从上板那天算_今天算一天(int daysLater, int left)
    {
        var posted = Hard(TestCommissions.HardA, Day5);

        Assert.Equal(left, posted.DaysLeftOn(Later(daysLater)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    public void 上板满三天还没人接的作废(int daysLater, bool expired)
    {
        var board = CommissionBoard.Restore([Hard(TestCommissions.HardA, Day5)]);

        var gone = board.Expire(Later(daysLater));

        Assert.Equal(expired, gone.Count == 1);
        Assert.Equal(expired, board.Posted.Count == 0);
    }

    [Fact]
    public void 空板补满到配置里那个条数_都记今天上板()
    {
        var board = new CommissionBoard();

        var added = board.Refill(Content, TestCommissions.Seed, Day5, AnyLevel);

        Assert.Equal(TestCommissions.Config.BoardSize, board.Posted.Count);
        Assert.Equal(board.Posted, added);
        Assert.All(board.Posted, p => Assert.Equal(Day5, p.PostedOn));
        Assert.All(board.Posted, p => Assert.Contains(Content.Config.Traits, t => t.Id == p.TraitId));
    }

    /// <summary>
    /// 板上那两条都是有门槛的，空着的那一格必须补无门槛的：换几个种子都一样。不保底的话，三份模板里挑一份，几个种子下来总有挑到有门槛的。
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(42)]
    [InlineData(-7)]
    [InlineData(20261130)]
    public void 板上一条无门槛的都没有时补上的第一条是无门槛的(int seed)
    {
        var board = CommissionBoard.Restore([Hard(TestCommissions.HardA, Day5), Hard(TestCommissions.HardB, Day5)]);

        var added = board.Refill(Content, seed, Later(1), AnyLevel);

        var only = Assert.Single(added);
        Assert.True(IsFree(only));
    }

    [Fact]
    public void 板上已经有无门槛的就只补到条数()
    {
        var board = CommissionBoard.Restore([new PostedCommission(TestCommissions.Free, Day5, "plain")]);

        board.Refill(Content, TestCommissions.Seed, Later(1), AnyLevel);

        Assert.Equal(TestCommissions.Config.BoardSize, board.Posted.Count);
    }

    /// <summary>配置里的条数改小了那样的少见情形：板上已经满了、一条无门槛的都没有，照样补上那一条。</summary>
    [Fact]
    public void 板上满了而一条无门槛的都没有时照样补上那一条()
    {
        var full = Enumerable.Range(0, TestCommissions.Config.BoardSize).Select(_ => Hard(TestCommissions.HardA, Day5));
        var board = CommissionBoard.Restore(full);

        var added = board.Refill(Content, TestCommissions.Seed, Later(1), AnyLevel);

        Assert.True(IsFree(Assert.Single(added)));
        Assert.Equal(TestCommissions.Config.BoardSize + 1, board.Posted.Count);
    }

    [Fact]
    public void 同一个种子同一天同一块板补出来的一模一样()
    {
        var first = CommissionBoard.Restore([Hard(TestCommissions.HardB, Day5)]);
        var second = CommissionBoard.Restore([Hard(TestCommissions.HardB, Day5)]);

        first.Refill(Content, TestCommissions.Seed, Later(1), AnyLevel);
        second.Refill(Content, TestCommissions.Seed, Later(1), AnyLevel);

        Assert.Equal(first.Posted, second.Posted);
    }

    /// <summary>挑模板按标识排好再掷：模板读进来的先后换了，同一个种子补出来的还是那几条。</summary>
    [Fact]
    public void 补出来的不随模板读进来的先后变()
    {
        var reversed = CommissionContent.Build(
            Content.Templates.Reverse().ToDictionary(p => p.Key, p => p.Value), TestCommissions.Config);
        var forward = new CommissionBoard();
        var backward = new CommissionBoard();

        forward.Refill(Content, TestCommissions.Seed, Day5, AnyLevel);
        backward.Refill(reversed, TestCommissions.Seed, Day5, AnyLevel);

        Assert.Equal(forward.Posted, backward.Posted);
    }

    /// <summary>
    /// 特性上板那天定下：第三天上板的那条无门槛的到期作废、补上一条，留在板上的那两条连特性一字不改，换个种子也一样。
    /// </summary>
    [Fact]
    public void 留在板上的那几条之后补满时一字不改()
    {
        PostedCommission[] kept =
        [
            new(TestCommissions.HardA, Day5, "busy"),
            new(TestCommissions.HardB, Day5, "busy"),
        ];
        var board = CommissionBoard.Restore([kept[0], new PostedCommission(TestCommissions.Free, new GameDate(1, Season.Spring, 3), "plain"), kept[1]]);

        Assert.Single(board.Expire(Later(1)));
        var added = board.Refill(Content, 99, Later(1), AnyLevel);

        Assert.Single(added);
        Assert.Equal(kept, board.Posted.Take(kept.Length));
    }

    [Fact]
    public void 开新的一局第一天板上已经补满()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

        Assert.Equal(TestCommissions.Config.BoardSize, world.Commissions.Posted.Count);
        Assert.All(world.Commissions.Posted, p => Assert.Equal(Calendar.StartDate, p.PostedOn));
        Assert.Contains(world.Commissions.Posted, IsFree);
        Assert.Equal(AdventureRating.Start, world.Rating);
    }

    [Theory]
    [InlineData(0, "e")]
    [InlineData(39, "e")]
    [InlineData(40, "d")]
    [InlineData(5000, "d")]
    public void 冒险评级的档位从点数推出来(int points, string rank)
    {
        Assert.Equal(rank, new AdventureRating(points).RankIn(TestCommissions.Config).Id);
    }

    [Fact]
    public void 开局在最低那一档_点数不得为负()
    {
        Assert.Equal("e", AdventureRating.Start.RankIn(TestCommissions.Config).Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdventureRating(-1));
    }

    /// <summary>加点照加；扣点最低扣到 0，在最低那一档失败不再往下扣。加扣的点数本身不得为负。</summary>
    [Fact]
    public void 冒险评级加点照加_扣点最低扣到零()
    {
        Assert.Equal(45, new AdventureRating(35).Plus(10).Points);
        Assert.Equal(37, new AdventureRating(42).Minus(5).Points);
        Assert.Equal(0, new AdventureRating(3).Minus(5).Points);
        Assert.Throws<ArgumentOutOfRangeException>(() => AdventureRating.Start.Plus(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdventureRating.Start.Minus(-1));
    }
}
