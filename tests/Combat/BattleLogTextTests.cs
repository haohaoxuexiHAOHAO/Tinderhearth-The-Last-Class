using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 战斗日志那一页上一条写成哪一句：每一下写谁用什么技能打谁、命中几率、掷出的数、中没中、暴击没有、打了多少；
/// 挂上与解除状态、自然恢复、谁倒下、每一轮开头各一句。
/// </summary>
/// <remarks>
/// 拼法用一份假文本表看，每一句写成看得出填了什么的样子；工程里那一份另有一条，核每一句都在、拼出来的中文读得通。
/// 记下的那几条直接造：哪一下记成什么样由 <c>BattleLogTests</c> 管，这里只管写成哪一句。
/// </remarks>
public class BattleLogTextTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        ["character.jin.name"] = "Jin",
        ["character.xuesheng.name"] = "Stu",
        ["character.diren1.name"] = "Foe",
        ["skill.basic_attack.name"] = "Hit",
        ["skill.mark_target.name"] = "Mark",
        ["skill.defend.name"] = "Guard",
        ["skill.condense_barrier.name"] = "Shield",
        ["skill.emergency_treatment.name"] = "Mend",
        ["skill.command.name"] = "Command",
        ["status.block.name"] = "Block",
        ["status.marked.name"] = "Marked",
        ["status.barrier.name"] = "Barrier",
        ["status.commanded.name"] = "Led",
        [BattleLogText.StatusOtherKey] = "{0} {1} {2}. {2} gains {3}",
        [BattleLogText.DamageKey] = "{0} takes {1}",
        [BattleLogText.AbsorbedKey] = "{0} took {1}, {2} takes {3}",
        [BattleLogText.AbsorbedAllKey] = "{0} took {1}, {2} unhurt",
        [BattleLogText.HealKey] = "{0} {1} {2}{3}: +{4}hp +{5}mp",
        [BattleLogText.HealSelfKey] = "{0} {1}{2}: self +{3}hp +{4}mp",
        [BattleLogText.BarrierKey] = "{0} {1} {2}{3}: {4} {5}",
        [BattleLogText.BarrierSelfKey] = "{0} {1}{2}: self {3} {4}",
        [BattleLogText.CriticalTagKey] = " (crit)",
        [BattleLogText.TitleKey] = "Log",
        [BattleLogText.RoundKey] = "round {0}",
        [BattleLogText.HitKey] = "{0} {1} {2}: {3}% rolled {4}, hit. {5}",
        [BattleLogText.CriticalKey] = "{0} {1} {2}: {3}% rolled {4}, crit. {5}",
        [BattleLogText.MissKey] = "{0} {1} {2}: {3}% rolled {4}, miss",
        [BattleLogText.StatusOnKey] = "{0} {1} on {2}: {3}x {4} for {5}",
        [BattleLogText.StatusSelfKey] = "{0} {1}: gains {2}",
        [BattleLogText.StatusOffKey] = "{0} loses {1}",
        [BattleLogText.RegenKey] = "{0} +{1}hp +{2}mp",
        [BattleLogText.RegenHpKey] = "{0} +{1}hp",
        [BattleLogText.RegenMpKey] = "{0} +{1}mp",
        [BattleLogText.DownedKey] = "{0} down",
    });

    [Fact]
    public void 每一下写谁用什么技能打谁_命中几率_掷出的数_中没中_暴击没有_打了多少()
    {
        var (jin, enemy) = People();

        Assert.Equal(
            "Jin Hit Foe: 80% rolled 35, hit. Foe takes 30",
            Line(new BattleEvent.Struck(jin, TestBattles.BasicAttack, enemy, 80, 35, new Strike(Hit: true, Critical: false, Damage: 30))));
        Assert.Equal(
            "Jin Hit Foe: 80% rolled 3, crit. Foe takes 45",
            Line(new BattleEvent.Struck(jin, TestBattles.BasicAttack, enemy, 80, 3, new Strike(Hit: true, Critical: true, Damage: 45))));
        Assert.Equal(
            "Foe Hit Jin: 75% rolled 92, miss",
            Line(new BattleEvent.Struck(enemy, TestBattles.BasicAttack, jin, 75, 92, new Strike(Hit: false, Critical: false, Damage: 0))));
    }

    [Fact]
    public void 挂上状态写给谁挂了几层什么_几回合_给自己挂的只写获得了什么()
    {
        var (jin, enemy) = People();

        Assert.Equal(
            "Jin Mark on Foe: 1x Marked for 3",
            Line(new BattleEvent.StatusApplied(jin, TestBattles.MarkTarget, enemy, CombatStatusIds.Marked, Layers: 1, Turns: 3)));
        Assert.Equal(
            "Jin Guard: gains Block",
            Line(new BattleEvent.StatusApplied(jin, TestBattles.Defend, jin, CombatStatusIds.Block, Layers: 1, Turns: null)));
    }

    /// <summary>
    /// 屏障挡下了一截的那一下：后一句先写屏障挡下几点，再写打到身上的那几点，两个数加起来是打了多少；全挡住的写没受伤。
    /// </summary>
    [Fact]
    public void 屏障挡下了一截的那一下_先写挡下几点_再写打到身上几点()
    {
        var (jin, enemy) = People();

        Assert.Equal(
            "Foe Hit Jin: 80% rolled 35, hit. Barrier took 15, Jin takes 15",
            Line(new BattleEvent.Struck(enemy, TestBattles.BasicAttack, jin, 80, 35, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 15))));
        Assert.Equal(
            "Foe Hit Jin: 80% rolled 3, crit. Barrier took 45, Jin unhurt",
            Line(new BattleEvent.Struck(enemy, TestBattles.BasicAttack, jin, 80, 3, new Strike(Hit: true, Critical: true, Damage: 45, Absorbed: 45))));
        Assert.Equal("Jin loses Barrier", Line(new BattleEvent.StatusRemoved(jin, CombatStatusIds.Barrier)));
    }

    /// <summary>
    /// 治疗与挂屏障先写谁对谁用了什么，暴击了接在这一句后面；再写那个人回了几点、能挡几点。给自己的合成一句，人名只写一次。
    /// </summary>
    [Fact]
    public void 治疗与挂屏障写对谁用了什么_那个人得了多少_给自己的合成一句_暴击了接在用技能后面()
    {
        var (jin, enemy) = People();
        var student = Get(Start(), "xuesheng");

        Assert.Equal(
            "Jin Mend Stu: +25hp +0mp",
            Line(new BattleEvent.Healed(jin, TestBattles.EmergencyTreatment, student, Critical: false, Hp: 25, Mp: 0)));
        Assert.Equal(
            "Jin Mend (crit): self +30hp +7mp",
            Line(new BattleEvent.Healed(jin, TestBattles.EmergencyTreatment, jin, Critical: true, Hp: 30, Mp: 7)));
        Assert.Equal(
            "Jin Shield: self Barrier 15",
            Line(new BattleEvent.BarrierRaised(jin, TestBattles.CondenseBarrier, jin, Critical: false, Barrier: 15)));
        Assert.Equal(
            "Foe Shield Jin (crit): Barrier 22",
            Line(new BattleEvent.BarrierRaised(enemy, TestBattles.CondenseBarrier, jin, Critical: true, Barrier: 22)));
    }

    /// <summary>
    /// 没有回合数、挂在别人身上的（指挥给的「受到指挥」）：先写谁对谁用了什么，再写那个人获得了什么，不写几层几回合
    /// （工作区根 desc/文本展示规则.md 的「战斗日志」）。
    /// </summary>
    [Fact]
    public void 没有回合数又挂在别人身上的状态_写谁对谁用了什么与那个人获得了什么()
    {
        var battle = Start();
        var (jin, student) = (Get(battle, "jin"), Get(battle, "xuesheng"));

        Assert.Equal(
            "Jin Command Stu. Stu gains Led",
            Line(new BattleEvent.StatusApplied(jin, TestBattles.Command, student, CombatStatusIds.Commanded, Layers: 1, Turns: null)));
        Assert.Equal("Stu loses Led", Line(new BattleEvent.StatusRemoved(student, CombatStatusIds.Commanded)));
    }

    [Fact]
    public void 状态解除_有人倒下_每一轮开头各一句()
    {
        var (jin, enemy) = People();

        Assert.Equal("Foe loses Marked", Line(new BattleEvent.StatusRemoved(enemy, CombatStatusIds.Marked)));
        Assert.Equal("Jin loses Block", Line(new BattleEvent.StatusRemoved(jin, CombatStatusIds.Block)));
        Assert.Equal("Foe down", Line(new BattleEvent.Downed(enemy)));
        Assert.Equal("round 2", Line(new BattleEvent.RoundStarted(2)));
    }

    /// <summary>回满了一点没回的那一项记的是 0，写的时候不写它。</summary>
    [Fact]
    public void 自然恢复只写回了的那一项()
    {
        var (jin, _) = People();

        Assert.Equal("Jin +4hp +2mp", Line(new BattleEvent.Regenerated(jin, Hp: 4, Mp: 2)));
        Assert.Equal("Jin +4hp", Line(new BattleEvent.Regenerated(jin, Hp: 4, Mp: 0)));
        Assert.Equal("Jin +2mp", Line(new BattleEvent.Regenerated(jin, Hp: 0, Mp: 2)));
    }

    /// <summary>两项都没回的不记（<see cref="BattleEvent.Regenerated"/>），记了就是规则层哪里漏了。</summary>
    [Fact]
    public void 两项都没回的自然恢复写的时候当场报错()
    {
        var (jin, _) = People();

        Assert.Throws<InvalidOperationException>(() => Line(new BattleEvent.Regenerated(jin, Hp: 0, Mp: 0)));
    }

    [Fact]
    public void 一场的日志照先后一条一行()
    {
        var (jin, enemy) = People();

        Assert.Equal(
            ["round 1", "Jin Guard: gains Block", "Foe down"],
            BattleLogText.Lines(
                [
                    new BattleEvent.RoundStarted(1),
                    new BattleEvent.StatusApplied(jin, TestBattles.Defend, jin, CombatStatusIds.Block, Layers: 1, Turns: null),
                    new BattleEvent.Downed(enemy),
                ],
                Fake));
    }

    [Fact]
    public void 文本表里那一句的占位写错了_报出是哪一条()
    {
        var broken = new TextCatalog(new Dictionary<string, string> { [BattleLogText.RoundKey] = "round {1}" });

        var error = Assert.Throws<InvalidDataException>(() => BattleLogText.LineOf(new BattleEvent.RoundStarted(1), broken));
        Assert.Contains(BattleLogText.RoundKey, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 工程里的文本表与技能：这一页要的每一句都在；拿工程里的剑攻击、标记目标与防御写每一种事，没有缺文本的占位、没填的花括号，
    /// 也没有像素字体里没有的那个负号（U+2212）。
    /// </summary>
    [Fact]
    public void 工程里的文本表有这一页的每一句_照工程数据写出来读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        Assert.Empty(text.MissingKeys(BattleLogText.TextKeys));
        var content = ShippedCombat.Content();
        var (sword, mark, defend) = (content.Skills["sword_attack"], content.MarkTarget, content.Skills["defend"]);
        var (heal, barrier) = (content.Skills["emergency_treatment"], content.Skills["condense_barrier"]);
        var battle = Start();
        var (jin, student, enemy) = (Get(battle, "jin"), Get(battle, "xuesheng"), Get(battle, "diren1"));

        var lines = BattleLogText.Lines(
            [
                new BattleEvent.RoundStarted(2),
                new BattleEvent.Struck(jin, sword, enemy, 80, 35, new Strike(Hit: true, Critical: false, Damage: 30)),
                new BattleEvent.Struck(jin, sword, enemy, 80, 3, new Strike(Hit: true, Critical: true, Damage: 45)),
                new BattleEvent.Struck(enemy, sword, student, 75, 92, new Strike(Hit: false, Critical: false, Damage: 0)),
                new BattleEvent.StatusApplied(jin, mark, enemy, CombatStatusIds.Marked, Layers: 1, Turns: 3),
                new BattleEvent.StatusApplied(student, defend, student, CombatStatusIds.Block, Layers: 1, Turns: null),
                new BattleEvent.StatusApplied(jin, content.Command, student, CombatStatusIds.Commanded, Layers: 1, Turns: null),
                new BattleEvent.StatusRemoved(student, CombatStatusIds.Commanded),
                new BattleEvent.StatusRemoved(enemy, CombatStatusIds.Marked),
                new BattleEvent.Regenerated(jin, Hp: 4, Mp: 2),
                new BattleEvent.Regenerated(jin, Hp: 4, Mp: 0),
                new BattleEvent.Regenerated(student, Hp: 0, Mp: 2),
                new BattleEvent.Healed(jin, heal, student, Critical: false, Hp: 45, Mp: 4),
                new BattleEvent.Healed(student, heal, student, Critical: true, Hp: 30, Mp: 6),
                new BattleEvent.BarrierRaised(jin, barrier, jin, Critical: false, Barrier: 45),
                new BattleEvent.BarrierRaised(jin, barrier, student, Critical: true, Barrier: 90),
                new BattleEvent.Struck(enemy, sword, jin, 75, 20, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 30)),
                new BattleEvent.Struck(enemy, sword, student, 75, 20, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 20)),
                new BattleEvent.StatusRemoved(jin, CombatStatusIds.Barrier),
                new BattleEvent.StatusDrained(enemy, CombatStatusIds.Burn, Layers: 3, Hp: 10, Mp: 0, HpAfter: 90, MpAfter: 20),
                new BattleEvent.StatusDrained(enemy, CombatStatusIds.Poison, Layers: 2, Hp: 5, Mp: 5, HpAfter: 85, MpAfter: 15),
                new BattleEvent.Downed(enemy),
            ],
            text);

        Assert.All(
            lines,
            line => Assert.True(
                !line.Contains('{', StringComparison.Ordinal) && !line.Contains('◆', StringComparison.Ordinal) && !line.Contains('\u2212')
                    && !line.Contains('「', StringComparison.Ordinal) && TextMarkup.ProblemOf(line) is null,
                $"写出来的这一行不对：{line}"));
        Assert.Equal(
            [
                "第 2 轮",
                "烬对敌人甲使用[skill]剑攻击[/skill]，命中（命中几率 80%，掷出 35）。敌人甲受到 30 点伤害。",
                "烬对敌人甲使用[skill]剑攻击[/skill]，命中并暴击（命中几率 80%，掷出 3）。敌人甲受到 45 点伤害。",
                "敌人甲对学生使用[skill]剑攻击[/skill]，未命中（命中几率 75%，掷出 92）。",
                "烬对敌人甲使用[skill]标记目标[/skill]。敌人甲获得 1 层持续 3 回合的[status]标记[/status]。",
                "学生使用[skill]防御[/skill]，获得[status]格挡[/status]。",
                "烬对学生使用[skill]指挥[/skill]。学生获得[status]受到指挥[/status]。",
                "学生的[status]受到指挥[/status]解除了。",
                "敌人甲的[status]标记[/status]解除了。",
                "烬恢复 4 点 HP、2 点 MP（自然恢复）。",
                "烬恢复 4 点 HP（自然恢复）。",
                "学生恢复 2 点 MP（自然恢复）。",
                "烬对学生使用[skill]紧急治疗[/skill]。学生恢复 45 点 HP、4 点 MP。",
                "学生使用[skill]紧急治疗[/skill]，暴击，恢复 30 点 HP、6 点 MP。",
                "烬使用[skill]凝聚屏障[/skill]，获得能够抵挡 45 点伤害的[status]屏障[/status]。",
                "烬对学生使用[skill]凝聚屏障[/skill]，暴击。学生获得能够抵挡 90 点伤害的[status]屏障[/status]。",
                "敌人甲对烬使用[skill]剑攻击[/skill]，命中（命中几率 75%，掷出 20）。[status]屏障[/status]挡下 30 点，烬没有受到伤害。",
                "敌人甲对学生使用[skill]剑攻击[/skill]，命中（命中几率 75%，掷出 20）。[status]屏障[/status]挡下 20 点，学生受到 10 点伤害。",
                "烬的[status]屏障[/status]解除了。",
                "敌人甲的[status]灼烧[/status]发作，损失 10 点 HP。",
                "敌人甲的[status]中毒[/status]发作，损失 5 点 HP、5 点 MP。",
                "敌人甲倒下了。",
            ],
            lines);
    }

    private static string Line(BattleEvent entry) => BattleLogText.LineOf(entry, Fake);

    /// <summary>一间 3 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人 (2,2)。只用来拿到这三个人，不打。</summary>
    private static Battle Start() => TestBattles.Start(
        3,
        3,
        [
            (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(2, 2)),
        ]);

    private static (Combatant Jin, Combatant Enemy) People()
    {
        var battle = Start();
        return (Get(battle, "jin"), Get(battle, "diren1"));
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
