using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 第一份讨伐需求的端到端：读工程里那一份角色、技能与配置，摆一间屋；第一轮烬先动、接管学生、走过去打一下，学生走两格、防御，
/// 敌方阶段 AI 动；之后谁都交给 AI，一轮轮打到敌人全死，判胜利。再走几条失败的路。
/// </summary>
/// <remarks>
/// 角色、技能与配置读的都是工程里那一份（<see cref="ShippedCombat"/>，只读不写）。那里的数是占位、会改，所以这里只写死站位，
/// HP、伤害与几轮打完都不写死：打多少拿瞄准时写的数对，扣多少拿面板对。随机源由用例给，主路径里我方每一下都命中、不暴击，
/// 敌人每一下都未命中，所以打得到胜利。各一环自己的边界在各自的测试类里，这里只把它们串起来。
/// 进屋与回基地那一半在引擎层，不在这里，由作者实机验收。
/// </remarks>
public class FirstBattleE2ETests
{
    /// <summary>打了这么多轮还没分出胜负，就是哪里卡住了。工程里那一份占位数几轮就打完。</summary>
    private const int RoundCap = 30;

    /// <summary>主角那一份角色定义在内容目录里的相对路径。</summary>
    private const string JinFile = "characters/jin.json";

    [Fact]
    public void 主路径_烬先动接管学生走过去打一下_学生走两格防御_敌方阶段AI动_一轮轮打到敌人全死判胜利()
    {
        var content = ShippedCombat.Content();
        var rolls = new AlliesHitEnemiesMiss();
        var battle = Start(content, 8, 5, Lineup(), rolls.Next);
        rolls.Battle = battle;
        var (jin, student, near) = (Get(battle, "jin"), Get(battle, "xuesheng"), Get(battle, "diren1"));
        var enemies = battle.Combatants.Where(c => c.Side == CombatSide.Enemy).ToList();

        // 开打时每个人的 MP 都是满的。
        Assert.All(battle.Combatants, c => Assert.Equal(c.Panel.MpMax, c.Mp));

        // 第一轮：我方阶段烬第一个、学生跟着，敌方阶段按敏捷从高到低。
        Combatant[] order = [jin, student, .. enemies.OrderByDescending(e => e.Agility).ThenBy(e => e.Index)];
        Assert.Equal(1, battle.Round);
        Assert.Equal(order, battle.Order);
        Assert.Same(jin, battle.Current);
        Assert.Equal(BattlePhase.Ally, battle.Phase);

        // 对学生用指挥接管他：不用掉烬那一件占回合的事，行动力也不动。
        TestBattles.CommandOn(battle, student);
        Assert.Same(student, battle.TakenOver);
        Assert.False(battle.TurnActionUsed);
        Assert.Equal(jin.FullActionPoints, battle.ActionPoints);

        // 烬走到敌人甲旁边：走的就是指着那一格时画的那条路，扣的就是那一格要花的。
        var beside = new GridCell(5, 1);
        var reach = battle.Reach();
        Assert.Contains(beside, reach.WithRemaining);
        var planned = reach.PathTo(beside);
        var cost = reach.CostTo(beside);
        Assert.Equal(planned, battle.MoveTo(beside));
        Assert.Equal(beside, jin.Cell);
        Assert.Equal(jin.FullActionPoints - cost, battle.ActionPoints);

        // 打敌人甲：命中、不暴击，打多少就是瞄准时写的那个数；那一件用掉，剩下的行动力减半。
        var odds = battle.Preview(jin.BasicAttack, near);
        Assert.NotNull(odds);
        var left = battle.ActionPoints;
        var attack = battle.UseSkill(jin.BasicAttack, near);
        Assert.Equal(new Strike(Hit: true, Critical: false, Damage: odds.Damage), Assert.Single(attack.Strikes).Strike);
        Assert.Equal(near.Panel.HpMax - odds.Damage, near.Hp);
        Assert.True(battle.TurnActionUsed);
        Assert.Equal(left / 2, battle.ActionPoints);
        Assert.Equal(jin.Panel.MpMax, jin.Mp);

        // 还剩行动力，这一回合不自动结束；点结束回合，轮到被接管的学生，AI 不替他打。
        Assert.Same(jin, battle.Current);
        battle.EndTurn();
        Assert.Same(student, battle.Current);
        Assert.Throws<InvalidOperationException>(() => BattleAi.PlayTurn(battle));

        // 学生由玩家走两格、防御：挂上「格挡」，这一下不打人。普通攻击与防御都不花 MP。
        Assert.NotNull(battle.MoveTo(new GridCell(4, 3)));
        var defend = battle.UseSkill(student.Defend!, student);
        Assert.True(defend.Used);
        Assert.Empty(defend.Strikes);
        Assert.Equal(student.Panel.MpMax, student.Mp);
        Assert.Contains(CombatStatusIds.Block, student.Statuses);
        Assert.Same(student, battle.Current);
        battle.EndTurn();

        // 敌方阶段：挂着「格挡」，敌人瞄他写的数比没挂时小；敌人先打这一回合打得着的学生，敌人甲挨着烬也不打烬。
        Assert.Equal(BattlePhase.Enemy, battle.Phase);
        var first = battle.Current;
        var unblocked = StrikeOdds.Compute(
            first.Panel,
            first.Attributes,
            student.Panel,
            student.Attributes,
            defenderBlocking: false,
            first.BasicAttack,
            GridDistance.Between(first.Cell, student.Cell),
            content.Config);
        Assert.True(battle.Preview(first.BasicAttack, student)?.Damage < unblocked.Damage);
        var enemyPhase = new List<AiStep>();
        while (battle.Round == 1 && battle.Outcome is null)
        {
            enemyPhase.AddRange(BattleAi.PlayTurn(battle));
        }

        // 每个敌人打一回：拿匕首的那个连刺三下，下下未命中，没倒下的人剩下那几下照打。
        var casts = enemyPhase.OfType<AiCast>().ToList();
        Assert.Equal(enemies.Count, casts.Count);
        Assert.All(casts, cast => Assert.Same(student, cast.Target));
        Assert.All(casts, cast => Assert.Equal(cast.Skill.Damage!.Hits, cast.Use.Strikes.Count));
        Assert.All(casts.SelectMany(cast => cast.Use.Strikes), on => Assert.Equal(new Strike(Hit: false, Critical: false, Damage: 0), on.Strike));

        // 第二轮：接管清掉，学生回到 AI；「格挡」到他自己的回合才解除。
        Assert.Equal(2, battle.Round);
        Assert.Null(battle.TakenOver);
        Assert.Same(jin, battle.Current);
        Assert.Contains(CombatStatusIds.Block, student.Statuses);
        Assert.NotEmpty(BattleAi.PlayTurn(battle));
        Assert.Same(student, battle.Current);
        Assert.DoesNotContain(CombatStatusIds.Block, student.Statuses);

        // 之后谁都交给 AI，打到敌人全死：死了的从格子上拿掉，胜负一出不再有人行动。
        PlayUntilDecided(battle, b => BattleAi.PlayTurn(b));

        Assert.Equal(BattleOutcome.Victory, battle.Outcome);
        Assert.All(enemies, enemy => Assert.False(enemy.OccupiesCell));
        Assert.False(jin.IsDown);
        Assert.False(student.IsDown);
        Assert.Empty(BattleAi.PlayTurn(battle));
    }

    [Fact]
    public void 烬HP到0判失败_学生还站着也一样()
    {
        // 学生关在左下角那一格，另外三面是墙，敌人走不到他旁边，只能打烬。随机源总给 0：敌人每一下都命中，也都暴击。
        var battle = Start(
            ShippedCombat.Content(),
            8,
            5,
            [Ally("jin", 3, 1), Ally("xuesheng", 0, 4), Foe("diren1", 6, 1), Foe("diren2", 6, 3)],
            static () => 0.0,
            walls: [new(0, 3), new(1, 3), new(1, 4)]);
        var (jin, student) = (Get(battle, "jin"), Get(battle, "xuesheng"));

        // 我方什么都不做，敌人交给 AI。
        PlayUntilDecided(battle, b =>
        {
            if (b.Phase == BattlePhase.Ally)
            {
                b.EndTurn();
            }
            else
            {
                BattleAi.PlayTurn(b);
            }
        });

        Assert.Equal(BattleOutcome.Defeat, battle.Outcome);
        Assert.Equal(0, jin.Hp);
        Assert.True(jin.IsDown);
        Assert.False(student.IsDown);
        Assert.Equal(student.Panel.HpMax, student.Hp);
    }

    [Fact]
    public void 从两堵斜着挨着的墙中间斜穿被拒_人不动行动力不扣()
    {
        // 烬在左上角，右边与下边各一堵墙，唯一的出路是从两堵墙中间斜穿过去。
        var battle = Start(
            ShippedCombat.Content(),
            8,
            5,
            [Ally("jin", 0, 0), Ally("xuesheng", 3, 3), Foe("diren1", 6, 1), Foe("diren2", 6, 3)],
            TestBattles.NoRolls,
            walls: [new(1, 0), new(0, 1)]);
        var jin = battle.Current;

        Assert.Null(battle.MoveTo(new GridCell(1, 1)));

        Assert.Equal(new GridCell(0, 0), jin.Cell);
        Assert.Equal(jin.FullActionPoints, battle.ActionPoints);
        Assert.False(battle.TurnActionUsed);
        Assert.Empty(battle.Reach().WithRemaining);
        Assert.Empty(battle.Reach().OnlyByConverting);
    }

    [Fact]
    public void 剩下的加上再走满一次也走不到的那一格走不过去_差一格的换了就走得到()
    {
        // 一条走廊，烬在最左边；敌人在最右边，路上不贴着他们。
        var content = ShippedCombat.Content();
        var full = content.Characters["jin"].ActionPoints;
        var length = (full * 2) + 5;
        var battle = Start(
            content,
            length,
            3,
            [Ally("jin", 0, 1), Ally("xuesheng", 0, 0), Foe("diren1", length - 1, 0), Foe("diren2", length - 1, 2)],
            TestBattles.NoRolls);
        var jin = battle.Current;
        var farthest = new GridCell(full * 2, 1);
        var beyond = new GridCell((full * 2) + 1, 1);
        var reach = battle.Reach();

        Assert.Contains(new GridCell(full, 1), reach.WithRemaining);
        Assert.Contains(farthest, reach.OnlyByConverting);
        Assert.DoesNotContain(beyond, reach.WithRemaining);
        Assert.DoesNotContain(beyond, reach.OnlyByConverting);

        Assert.Null(battle.MoveTo(beyond));
        Assert.Equal(new GridCell(0, 1), jin.Cell);
        Assert.Equal(full, battle.ActionPoints);
        Assert.False(battle.TurnActionUsed);

        // 差一格的那一格换成再走满一次就走得到：走完行动力用完、那一件也用掉了，这一回合当场结束。
        Assert.Equal(full * 2, battle.MoveTo(farthest)?.Count);
        Assert.Equal(farthest, jin.Cell);
        Assert.Same(Get(battle, "xuesheng"), battle.Current);
    }

    [Fact]
    public void 一回合第二件占回合的事被拒_什么都不改也不掷骰()
    {
        // 敌人甲就挨着烬。随机源只给一下命中、不暴击那两个数，再掷就让用例失败。
        var battle = Start(
            ShippedCombat.Content(),
            8,
            5,
            [Ally("jin", 2, 1), Ally("xuesheng", 2, 3), Foe("diren1", 3, 1), Foe("diren2", 6, 3)],
            TestBattles.Rolls(0.0, 0.99));
        var (jin, near) = (battle.Current, Get(battle, "diren1"));
        Assert.True(battle.UseSkill(jin.BasicAttack, near).Used);
        var (hp, left) = (near.Hp, battle.ActionPoints);

        var again = battle.UseSkill(jin.Defend!, jin);

        Assert.Equal(SkillRefusal.TurnActionUsed, again.Refusal);
        Assert.Empty(again.Strikes);
        Assert.DoesNotContain(CombatStatusIds.Block, jin.Statuses);
        Assert.Equal(SkillRefusal.TurnActionUsed, battle.UseSkill(jin.BasicAttack, near).Refusal);
        Assert.Equal(hp, near.Hp);
        Assert.Equal(left, battle.ActionPoints);
        Assert.Same(jin, battle.Current);
    }

    [Fact]
    public void 角色定义缺会哪几个技能_载入被拒并点名那一份()
    {
        var files = ShippedCombat.Files();
        var jin = JsonNode.Parse(files[JinFile])!.AsObject();
        Assert.True(jin.Remove("skillIds"));
        files[JinFile] = jin.ToJsonString();

        var error = Assert.Throws<InvalidDataException>(() => ShippedCombat.Content(files));

        Assert.Contains(JinFile, error.Message, StringComparison.Ordinal);
        Assert.Contains("skillIds", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 同一局面_同一串随机数_打出来的每一步都一样()
    {
        var first = PlayOut(seed: 7);
        var again = PlayOut(seed: 7);

        Assert.Equal(first, again);
        Assert.Contains(first, line => line.Contains(" 命中 ", StringComparison.Ordinal));
        Assert.Contains(first, line => line.Contains(" 未命中", StringComparison.Ordinal));
        Assert.StartsWith("收场：", first[^1], StringComparison.Ordinal);
    }

    /// <summary>主路径那一间屋，谁都交给 AI，掷骰照这个种子，打到分出胜负，把每一步写成一行字。</summary>
    private static List<string> PlayOut(int seed)
    {
        var random = new Random(seed);
        var battle = Start(ShippedCombat.Content(), 8, 5, Lineup(), random.NextDouble);
        var log = new List<string>();
        PlayUntilDecided(battle, b =>
        {
            var round = b.Round;
            log.AddRange(BattleAi.PlayTurn(b).Select(step => $"第 {round} 轮：{Describe(step)}"));
        });

        log.Add($"收场：{battle.Outcome}");
        return log;
    }

    private static string Describe(AiStep step) => step switch
    {
        AiWalk walk => $"{walk.Actor.Character.Id} 走到 {walk.Path[^1]}",
        AiCast { Use.Strikes.Count: > 0 } cast =>
            $"{cast.Actor.Character.Id} 打 {cast.Target.Character.Id}：" + string.Join("；", cast.Use.Strikes.Select(on =>
                $"{on.Target.Character.Id} {(on.Strike.Hit ? $"命中 {on.Strike.Damage}{(on.Strike.Critical ? "（暴击）" : "")}" : "未命中")}，还剩 {on.HpAfter}")),
        AiCast cast => $"{cast.Actor.Character.Id} 放 {cast.Skill.Id}",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "没见过的一步"),
    };

    /// <summary>一个回合一个回合地打，直到分出胜负；打满 <see cref="RoundCap"/> 轮还没分出就让用例失败。</summary>
    private static void PlayUntilDecided(Battle battle, Action<Battle> playTurn)
    {
        while (battle.Outcome is null)
        {
            Assert.True(battle.Round <= RoundCap, $"打了 {RoundCap} 轮还没分出胜负");
            playTurn(battle);
        }
    }

    /// <summary>8 × 5 的一间空屋：烬 (2,1)、学生 (2,3) 在左边，敌人甲 (6,1)、敌人乙 (6,3) 在右边。</summary>
    private static StartingPosition[] Lineup() => [Ally("jin", 2, 1), Ally("xuesheng", 2, 3), Foe("diren1", 6, 1), Foe("diren2", 6, 3)];

    /// <summary>width × height 的一间屋，照给的先后摆站位，用这一份内容开打。</summary>
    private static Battle Start(
        CombatContent content,
        int width,
        int height,
        StartingPosition[] positions,
        Func<double> roll,
        IReadOnlyCollection<GridCell>? walls = null)
    {
        var room = BattleRoom.Create(TestBattles.Floor(width, height).Except(walls ?? []), walls ?? [], positions, content.Characters);
        return Battle.Start(room, content, roll, new PartyGrowth(), loot: null);
    }

    private static StartingPosition Ally(string id, int x, int y) => new(new GridCell(x, y), id, CombatSide.Ally);

    private static StartingPosition Foe(string id, int x, int y) => new(new GridCell(x, y), id, CombatSide.Enemy);

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    /// <summary>我方每一下都命中、不暴击，敌人每一下都未命中：看掷骰那一刻轮到的是哪一边。开打之后把那一场交给它。</summary>
    private sealed class AlliesHitEnemiesMiss
    {
        private int _allyRolls;

        public Battle? Battle { get; set; }

        public double Next()
        {
            var side = (Battle ?? throw new InvalidOperationException("还没把那一场交给它就掷骰了")).Current.Side;

            // 先掷命中、命中了再掷暴击。我方那一对给 0 与 0.99：0 小于任何命中几率（有下限），0.99 比工程里那一份的暴击几率大。
            // 敌人给 0.99，比命中几率的上限大，未命中不再掷暴击。
            return side == CombatSide.Enemy ? 0.99 : _allyRolls++ % 2 == 0 ? 0.0 : 0.99;
        }
    }
}
