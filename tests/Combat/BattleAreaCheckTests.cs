using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 战斗区域装不装得下这一趟：没有入口、我方的格子不够这一条最多带的人数、一个要清的目标都没有，都被拒并点名；
/// 区域里只摆敌人；带去的每个人要有自己那一份站位场景与小头像。几处不对一次全报。
/// </summary>
public class BattleAreaCheckTests
{
    private static readonly string[] Party = [CharacterDefinition.ProtagonistId, "a"];

    private static readonly AreaSpot TargetA = new("EnemyA", "diren1", CombatSide.Enemy, Target: true);
    private static readonly AreaSpot PlainB = new("EnemyB", "diren2", CombatSide.Enemy, Target: false);

    private static BattleAreaLayout Area(bool entrance = true, int? cells = 4, AreaSpot[]? spots = null, string[]? heads = null) => new(
        entrance,
        cells,
        spots ?? [TargetA, PlainB],
        new HashSet<string>(heads ?? [CharacterDefinition.ProtagonistId, "a", "diren1", "diren2"], StringComparer.Ordinal));

    private static IReadOnlyList<string> Problems(BattleAreaLayout area, int maxParty = 4, Func<string, bool>? sceneExists = null) =>
        BattleAreaCheck.Problems(area, maxParty, Party, sceneExists ?? (_ => true));

    [Fact]
    public void 摆全了的一块装得下这一趟()
    {
        Assert.Empty(Problems(Area()));
    }

    [Fact]
    public void 没有入口被拒并点名()
    {
        Assert.Contains("Entrance", Assert.Single(Problems(Area(entrance: false))));
    }

    [Fact]
    public void 我方的格子没接上被拒并点名()
    {
        Assert.Contains("AllyCells", Assert.Single(Problems(Area(cells: null))));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public void 我方的格子要至少有这一条最多带的人数(int cells, bool fits)
    {
        var problems = Problems(Area(cells: cells), maxParty: 4);

        if (fits)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Contains($"只有 {cells} 格", Assert.Single(problems));
        }
    }

    [Fact]
    public void 一个要清的目标都没有被拒()
    {
        Assert.Contains("Target", Assert.Single(Problems(Area(spots: [PlainB]))));
    }

    [Fact]
    public void 区域里摆了我方的站位被拒并点名_勾了目标也不算目标()
    {
        var problems = Problems(Area(spots: [new AreaSpot("Jin", CharacterDefinition.ProtagonistId, CombatSide.Ally, Target: true), PlainB]));

        Assert.Collection(
            problems,
            p => Assert.Contains("「Jin」", p),
            p => Assert.Contains("Target", p));
    }

    [Fact]
    public void 带去的人没有站位场景被拒并点名()
    {
        var missing = BattleAreaCheck.ActorSceneOf("a");

        var problem = Assert.Single(Problems(Area(), sceneExists: path => path != missing));

        Assert.Contains("「a」", problem);
        Assert.Contains(missing, problem);
    }

    [Fact]
    public void 带去的人在这块区域里没有小头像被拒并点名()
    {
        Assert.Contains("「a」", Assert.Single(Problems(Area(heads: [CharacterDefinition.ProtagonistId, "diren1", "diren2"]))));
    }

    [Fact]
    public void 几处不对一次全报()
    {
        var problems = Problems(Area(entrance: false, cells: 1, spots: []), sceneExists: _ => false);

        Assert.Collection(
            problems,
            p => Assert.Contains("Entrance", p),
            p => Assert.Contains("只有 1 格", p),
            p => Assert.Contains("Target", p),
            p => Assert.Contains($"「{CharacterDefinition.ProtagonistId}」", p),
            p => Assert.Contains("「a」", p));
    }

    /// <summary>主角与开局名册里的学生都带得去，所以每人都要有那一份站位场景：名册里添了人、忘了这一份，这里先判出来。</summary>
    [Fact]
    public void 工程里带得去的每个人都有站位场景()
    {
        var root = RepoFiles.Root();
        var roster = RosterConfig.Parse(File.ReadAllText(Path.Combine(root, "data", "config", "roster.json")));
        string[] going = [CharacterDefinition.ProtagonistId, .. roster.StartingStudentIds];

        Assert.All(going, id => Assert.True(File.Exists(Path.Combine(root, BattleAreaCheck.ActorSceneOf(id)["res://".Length..])), id));
    }
}
