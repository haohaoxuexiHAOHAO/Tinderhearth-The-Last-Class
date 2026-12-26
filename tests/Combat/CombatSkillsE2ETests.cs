using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 讨伐照 desc 的技能与公式算那份需求的端到端：读工程里的角色、技能与配置，准备页上给学生换一个兵器攻击、出发；
/// 烬放标记目标、MP 扣掉、对方闪避降低；拿不同兵器的人各打一下，距离、范围与下数照数据；一直打到分出胜负。
/// </summary>
/// <remarks>
/// 角色、技能、战斗配置、委托、名册与精力都读工程里那几份（代码仓 data/ 下），只读不写；要的数从读进来的那一份里取，
/// 不抄占位值。失败路径在内存里改那几份的副本。随机源由测试给：每下都命中、都不暴击，所以每一条都可重复，
/// 打出来的数就是瞄准时写的数。屋子是测试摆的一间小屋：两名敌人都挨着学生、也都在烬面前那一排里，
/// 所以敌人站着就打得着、不挪，剑扫得到两个。头顶的小图标、说明框与手感在引擎层，由作者照实机清单看。
/// </remarks>
public class CombatSkillsE2ETests
{
    private static readonly CommissionContent Commissions = ShippedCommissions.Content();
    private static readonly CombatContent Combat = ShippedCombat.Content();
    private static readonly EnergyConfig Energy = EnergyConfig.Parse(ShippedFile(EnergyConfig.ContentPath));
    private static readonly RosterConfig Roster = RosterConfig.Parse(ShippedFile(RosterConfig.ContentPath));

    private static CharacterDefinition Jin => Combat.Characters[CharacterDefinition.ProtagonistId];

    private static IReadOnlyList<CharacterDefinition> Students => [.. Roster.StartingStudentIds.Select(id => Combat.Characters[id])];

    private static CharacterDefinition Student => Students[0];

    [Fact]
    public void 主路径_准备页换兵器_烬标记扣MP_闪避降低_几种兵器各打一下_打到分出胜负()
    {
        var spear = Combat.Skills["spear_thrust"];
        var trip = SetOff(spear);
        Assert.Equal(spear.Id, trip.BasicAttacks[Student.Id]);
        Assert.Equal(Combat.BasicAttackOf(Jin).Id, trip.BasicAttacks[Jin.Id]);

        var battle = Start(trip, Combat);
        var (jin, student) = (Get(battle, Jin.Id), Get(battle, Student.Id));
        var (hammer, dagger) = (Get(battle, "diren1"), Get(battle, "diren2"));
        Assert.Same(jin, battle.Current);
        Assert.Equal(spear, student.BasicAttack);
        Assert.Equal(Combat.BasicAttackOf(Combat.Characters["diren1"]), hammer.BasicAttack);
        Assert.Equal(Combat.BasicAttackOf(Combat.Characters["diren2"]), dagger.BasicAttack);

        // 第一轮，烬标记敌人甲：必中、不打人，MP 扣掉数据里写的那么多；他的闪避率降低，瞄他写的命中几率跟着变高。
        var mark = Combat.MarkTarget;
        var ratio = Combat.Config.Statuses.StackRatio;
        var before = battle.Preview(jin.BasicAttack, hammer)!.HitChance;
        var marking = battle.UseSkill(mark, hammer);
        Assert.True(marking.Used);
        Assert.Empty(marking.Strikes);
        Assert.Equal(jin.Panel.MpMax - mark.MpCost, jin.Mp);
        var marked = hammer.StackOf(CombatStatusIds.Marked)!;
        Assert.Equal((mark.TargetStatus!.Layers, mark.TargetStatus.Turns), (marked.Layers, marked.TurnsLeft));
        Assert.Equal(hammer.Panel.DodgeRate - marked.Effect(ratio), hammer.PanelNow(ratio).DodgeRate, precision: 10);
        Assert.True(battle.Preview(jin.BasicAttack, hammer)!.HitChance > before);
        battle.EndTurn();

        // 学生拿换上的矛戳击打敌人甲一下：打出来的就是瞄准时写的那个数。
        Assert.Same(student, battle.Current);
        var odds = battle.Preview(spear, hammer)!;
        var thrust = Assert.Single(battle.UseSkill(spear, hammer).Strikes);
        Assert.Equal((hammer, true, false, odds.Damage), (thrust.Target, thrust.Strike.Hit, thrust.Strike.Critical, thrust.Strike.Damage));
        battle.EndTurn();

        // 敌人照 AI 打，敏捷高的敌人乙先出手：匕首连刺，下数照数据，都刺在学生身上；敌人甲的锤打一下。
        Assert.Same(dagger, battle.Current);
        var stab = Assert.Single(BattleAi.PlayTurn(battle).OfType<AiCast>());
        Assert.Equal(dagger.BasicAttack.Damage!.Hits, stab.Use.Strikes.Count);
        Assert.All(stab.Use.Strikes, s => Assert.Same(student, s.Target));
        Assert.Same(hammer, battle.Current);
        var smash = Assert.Single(BattleAi.PlayTurn(battle).OfType<AiCast>());
        Assert.Same(student, Assert.Single(smash.Use.Strikes).Target);

        // 第二轮，烬的剑攻击点敌人乙：面前那一排里的两个都打到，点的那个在前。
        Assert.Same(jin, battle.Current);
        Assert.Equal(2, battle.Round);
        Assert.Equal([dagger, hammer], battle.StruckBy(jin.BasicAttack, dagger));
        var sweep = battle.UseSkill(jin.BasicAttack, dagger);
        Assert.Equal([dagger, hammer], sweep.Strikes.Select(s => s.Target));

        PlayOut(battle);

        var enemiesDown = battle.Combatants.Where(c => c.Side == CombatSide.Enemy).All(c => c.IsDown);
        Assert.Equal(enemiesDown ? BattleOutcome.Victory : BattleOutcome.Defeat, battle.Outcome);
        Assert.NotEqual(enemiesDown, jin.IsDown || student.IsDown);
    }

    /// <summary>标记目标要的 MP 比烬的 MP 上限还多：开打就放不出来，原因是 MP 不够，MP 不动、谁都没挂上「标记」。</summary>
    [Fact]
    public void 失败路径_MP不够的技能被拒_MP不动_谁都没挂上标记()
    {
        var files = ShippedCombat.Files();
        var cost = $"\"mpCost\": {Combat.MarkTarget.MpCost}";
        Assert.Contains(cost, files["skills/mark_target.json"], StringComparison.Ordinal);
        var jinMax = Combat.PanelOf(Jin).MpMax;
        files["skills/mark_target.json"] = files["skills/mark_target.json"].Replace(cost, $"\"mpCost\": {jinMax + 1}", StringComparison.Ordinal);
        var content = ShippedCombat.Content(files);
        var battle = Start(SetOff(Combat.Skills["spear_thrust"]), content);
        var jin = battle.Current;
        var mark = jin.Skills.Single(s => s.Id == content.MarkTarget.Id);
        var hammer = Get(battle, "diren1");

        Assert.Equal(SkillRefusal.NotEnoughMp, battle.RefusalFor(mark));
        Assert.Equal(SkillRefusal.NotEnoughMp, battle.UseSkill(mark, hammer).Refusal);
        Assert.Equal(jinMax, jin.Mp);
        Assert.Null(hammer.StackOf(CombatStatusIds.Marked));
    }

    /// <summary>学生带角色定义上那一个（弓箭射击）：隔得正好是施放距离的那个打得着，再远一格的被拒，被拒的那一下什么都不改。</summary>
    [Fact]
    public void 失败路径_够不着被拒()
    {
        var bow = Combat.BasicAttackOf(Student);
        var range = Assert.IsType<int>(bow.Range);
        var battle = Start(
            SetOff(bow), Combat, width: range + 2, jinCell: new(0, 1), studentCell: new(0, 0),
            hammerCell: new(range, 0), daggerCell: new(range + 1, 1));
        battle.EndTurn();
        var (near, far) = (Get(battle, "diren1"), Get(battle, "diren2"));
        Assert.Equal(Student.Id, battle.Current.Character.Id);
        var hp = far.Hp;

        Assert.Null(battle.RefusalFor(bow, near));
        Assert.Equal(SkillRefusal.OutOfRange, battle.RefusalFor(bow, far));
        Assert.Equal(SkillRefusal.OutOfRange, battle.UseSkill(bow, far).Refusal);
        Assert.Equal(hp, far.Hp);
    }

    /// <summary>烬的角色定义上那一格换成一个不是普通攻击的技能：他一个普通攻击都没有，载入被拒，点名是他。</summary>
    [Fact]
    public void 失败路径_角色定义的普通攻击不是普通攻击_载入被拒()
    {
        var files = ShippedCombat.Files();
        files["skills/focus.json"] = files["skills/mark_target.json"]
            .Replace("\"id\": \"mark_target\"", "\"id\": \"focus\"", StringComparison.Ordinal);
        var weapon = $"\"skillIds\": [\"{Combat.BasicAttackOf(Jin).Id}\"]";
        Assert.Contains(weapon, files["characters/jin.json"], StringComparison.Ordinal);
        files["characters/jin.json"] = files["characters/jin.json"].Replace(weapon, "\"skillIds\": [\"focus\"]", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => ShippedCombat.Content(files));

        Assert.Contains($"角色 {Jin.Id} 会的技能里没有普通攻击", error.Message, StringComparison.Ordinal);
    }

    /// <summary>剑攻击的式子里写了一项认不出的属性：载入被拒，报错点名那一份文件与那一项。</summary>
    [Fact]
    public void 失败路径_式子里认不出的属性_载入被拒()
    {
        var files = ShippedCombat.Files();
        const string strength = "\"attribute\": \"Strength\"";
        Assert.Contains(strength, files["skills/sword_attack.json"], StringComparison.Ordinal);
        files["skills/sword_attack.json"] = files["skills/sword_attack.json"]
            .Replace(strength, "\"attribute\": \"Charm\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => ShippedCombat.Content(files));

        Assert.Contains("skills/sword_attack.json", error.Message, StringComparison.Ordinal);
        Assert.Contains("terms[0].attribute", error.Message, StringComparison.Ordinal);
    }

    /// <summary>新开一局，接下无门槛的那一条，给名册里第一名学生换上这个兵器攻击、带上他出发。换之前他带的是角色定义上那一个。</summary>
    private static Expedition SetOff(SkillDefinition studentWeapon)
    {
        var state = WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), TestBags.Empty(), Commissions, TestEconomy.Config,
            TestCommissions.Seed, Students);
        var posted = state.Commissions.Posted.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));
        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);
        var member = prep.Members[1];
        Assert.Equal(Combat.BasicAttackOf(member.Character), prep.BasicAttackOf(member));
        Assert.True(prep.ChooseBasicAttack(member, studentWeapon));
        Assert.True(prep.Toggle(member));
        return prep.Depart();
    }

    /// <summary>
    /// 一间小屋，带去的人照这一趟带的兵器攻击上场，两名占位敌人用各自角色定义上写的。不给格子就是 5 × 3 那一间：
    /// 烬 (2,1)、学生 (2,0)、敌人甲 (3,0)、敌人乙 (3,1)。
    /// </summary>
    private static Battle Start(
        Expedition trip,
        CombatContent content,
        int width = 5,
        GridCell? jinCell = null,
        GridCell? studentCell = null,
        GridCell? hammerCell = null,
        GridCell? daggerCell = null)
    {
        GridCell[] allyCells = [jinCell ?? new(2, 1), studentCell ?? new(2, 0)];
        var room = BattleRoom.Create(
            TestBattles.Floor(width, 3),
            [],
            [
                .. trip.Party.Select((id, i) => new StartingPosition(allyCells[i], id, CombatSide.Ally, BasicAttackId: trip.BasicAttacks[id])),
                new StartingPosition(hammerCell ?? new(3, 0), "diren1", CombatSide.Enemy),
                new StartingPosition(daggerCell ?? new(3, 1), "diren2", CombatSide.Enemy),
            ],
            content.Characters);
        return Battle.Start(room, content, AlwaysHitNeverCrit(), new PartyGrowth(), loot: null);
    }

    /// <summary>
    /// 一直打到分出胜负：我方轮到的人拿普通攻击打一个打得着的对方，打不着就结束回合；敌人照 AI 打。打了 30 轮还没分出来就算失败。
    /// </summary>
    private static void PlayOut(Battle battle)
    {
        while (battle.Outcome is null)
        {
            Assert.True(battle.Round <= 30, "打了 30 轮还没分出胜负");
            var current = battle.Current;
            if (current.Side == CombatSide.Enemy)
            {
                BattleAi.PlayTurn(battle);
                continue;
            }

            var target = battle.Combatants.FirstOrDefault(
                c => c.Side == CombatSide.Enemy && battle.RefusalFor(current.BasicAttack, c) is null);
            if (target is not null)
            {
                Assert.True(battle.UseSkill(current.BasicAttack, target).Used);
            }

            if (battle.Outcome is null && battle.Current == current)
            {
                battle.EndTurn();
            }
        }
    }

    /// <summary>每下都命中、都不暴击：命中那一掷给 0，暴击那一掷给 0.999。未命中才不掷暴击，所以每下都命中时两掷一组轮着来。</summary>
    private static Func<double> AlwaysHitNeverCrit()
    {
        var rolled = 0;
        return () => rolled++ % 2 == 0 ? 0.0 : 0.999;
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);

    private static string ShippedFile(string contentPath) => File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", contentPath));
}
