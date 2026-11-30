using System.Reflection;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>任务系统那个分片：板上那几条与冒险评级的点数存进去读出来一条不差，读不出来、指不到在册的都被拒并点名第几条。</summary>
/// <remarks>整份世界的往返（连种子一起）在 <c>WorldShardsTests</c>，这里只看这一片。</remarks>
public class CommissionShardTests
{
    private static readonly CommissionBoard Board = CommissionBoard.Restore(
    [
        new PostedCommission(TestCommissions.Free, new GameDate(3, Season.Winter, 30), "busy"),
        new PostedCommission(TestCommissions.HardB, new GameDate(4, Season.Spring, 1), "plain"),
    ]);

    private static JsonObject Written() => CommissionShard.Write(Board, new AdventureRating(73));

    [Fact]
    public void 板上那几条与冒险评级存进去读出来一条不差()
    {
        var (board, rating) = CommissionShard.Read(Written(), TestCommissions.Content);

        Assert.Equal(Board.Posted, board.Posted);
        Assert.Equal(73, rating.Points);
    }

    /// <summary>
    /// 给板上一条加一项而不存它，这一条失败：那一项会在读档之后悄悄回到初始值。分片里也只有这几串与评级的点数：
    /// 手上那一条与一趟出征的账不进正式存档，多出一格这一条也失败。
    /// </summary>
    [Fact]
    public void 分片存的正是板上一条的全部字段与评级的点数()
    {
        string[] postedFields = ["TemplateId", "PostedOn", "TraitId"];
        const int dateColumns = 3;
        var properties = typeof(PostedCommission).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

        Assert.Equal(postedFields.Order(), properties.Order());
        Assert.Equal(postedFields.Length - 1 + dateColumns, CommissionShard.PostedKeys.Count);
        Assert.Equal(
            CommissionShard.PostedKeys.Concat(CommissionShard.RatingKeys).Order(),
            Written().Select(p => p.Key).Order());
    }

    [Fact]
    public void 板上那一条的模板不在册时被拒并点名第几条()
    {
        var shard = Written();
        shard["templateId"]![1] = "ghost";

        var e = Assert.Throws<InvalidDataException>(() => CommissionShard.Read(shard, TestCommissions.Content));

        Assert.Contains("第 2 条", e.Message);
        Assert.Contains("ghost", e.Message);
    }

    [Fact]
    public void 板上那一条的特性不在册时被拒并点名第几条()
    {
        var shard = Written();
        shard["traitId"]![0] = "cursed";

        var e = Assert.Throws<InvalidDataException>(() => CommissionShard.Read(shard, TestCommissions.Content));

        Assert.Contains("第 1 条", e.Message);
        Assert.Contains("cursed", e.Message);
    }

    /// <summary>两处读不出来一次全报：上板那天不是日历上的一天、冒险评级的点数为负。</summary>
    [Fact]
    public void 上板那天不对与点数为负一次全报()
    {
        var shard = Written();
        shard["postedDay"]![0] = 31;
        shard["adventurePoints"] = -4;

        var e = Assert.Throws<InvalidDataException>(() => CommissionShard.Read(shard, TestCommissions.Content));

        Assert.Contains("第 1 条", e.Message);
        Assert.Contains("-4", e.Message);
    }

    [Fact]
    public void 一串的项数对不上时被拒并点名那一串()
    {
        var shard = Written();
        shard["traitId"]!.AsArray().RemoveAt(1);

        var e = Assert.Throws<InvalidDataException>(() => CommissionShard.Read(shard, TestCommissions.Content));

        Assert.Contains("「traitId」", e.Message);
    }
}
