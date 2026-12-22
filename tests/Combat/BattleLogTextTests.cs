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
        ["status.block.name"] = "Block",
        ["status.marked.name"] = "Marked",
        ["status.barrier.name"] = "Barrier",
        [BattleLogText.AbsorbedKey] = ", {0} took {1}",
        [BattleLogText.HealKey] = "{0} {1} {2}{3}: {4} +{5}hp +{6}mp",
        [BattleLogText.BarrierKey] = "{0} {1} {2}{3}: {4} {5} {6}",
        [BattleLogText.OneselfKey] = "self",
        [BattleLogText.CriticalTagKey] = " (crit)",
        [BattleLogText.TitleKey] = "Log",
        [BattleLogText.RoundKey] = "round {0}",
        [BattleLogText.HitKey] = "{0} {1} {2}: {3}% rolled {4}, hit {5}{6}",
        [BattleLogText.CriticalKey] = "{0} {1} {2}: {3}% rolled {4}, crit {5}{6}",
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
            "Jin Hit Foe: 80% rolled 35, hit 30",
            Line(new BattleEvent.Struck(jin, TestBattles.BasicAttack, enemy, 80, 35, new Strike(Hit: true, Critical: false, Damage: 30))));
        Assert.Equal(
            "Jin Hit Foe: 80% rolled 3, crit 45",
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

    /// <summary>屏障挡下了一截的那一下：照旧写打了多少，后面接一句屏障挡下了几点；没挡的不接。</summary>
    [Fact]
    public void 屏障挡下了一截的那一下_后面接屏障挡下几点()
    {
        var (jin, enemy) = People();

        Assert.Equal(
            "Foe Hit Jin: 80% rolled 35, hit 30, Barrier took 15",
            Line(new BattleEvent.Struck(enemy, TestBattles.BasicAttack, jin, 80, 35, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 15))));
        Assert.Equal(
            "Foe Hit Jin: 80% rolled 3, crit 45, Barrier took 45",
            Line(new BattleEvent.Struck(enemy, TestBattles.BasicAttack, jin, 80, 3, new Strike(Hit: true, Critical: true, Damage: 45, Absorbed: 45))));
        Assert.Equal("Jin loses Barrier", Line(new BattleEvent.StatusRemoved(jin, CombatStatusIds.Barrier)));
    }

    /// <summary>
    /// 治疗与挂屏障先写谁对谁用了什么，暴击了接在这一句后面；再写那个人回了几点、能挡几点。给自己的，前一句写「自己」，
    /// 后一句照样写他的名字。
    /// </summary>
    [Fact]
    public void 治疗与挂屏障写对谁用了什么_那个人得了多少_给自己的写自己_暴击了接在前一句()
    {
        var (jin, enemy) = People();
        var student = Get(Start(), "xuesheng");

        Assert.Equal(
            "Jin Mend Stu: Stu +25hp +0mp",
            Line(new BattleEvent.Healed(jin, TestBattles.EmergencyTreatment, student, Critical: false, Hp: 25, Mp: 0)));
        Assert.Equal(
            "Jin Mend self (crit): Jin +30hp +7mp",
            Line(new BattleEvent.Healed(jin, TestBattles.EmergencyTreatment, jin, Critical: true, Hp: 30, Mp: 7)));
        Assert.Equal(
            "Jin Shield self: Jin Barrier 15",
            Line(new BattleEvent.BarrierRaised(jin, TestBattles.CondenseBarrier, jin, Critical: false, Barrier: 15)));
        Assert.Equal(
            "Foe Shield Jin (crit): Jin Barrier 22",
            Line(new BattleEvent.BarrierRaised(enemy, TestBattles.CondenseBarrier, jin, Critical: true, Barrier: 22)));
    }

    [Fact]
    public void 没有回合数又挂在别人身上的状态没有这一句_当场报错()
    {
        var (jin, enemy) = People();

        Assert.Throws<InvalidOperationException>(
            () => Line(new BattleEvent.StatusApplied(jin, TestBattles.Defend, enemy, CombatStatusIds.Block, Layers: 1, Turns: null)));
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
                new BattleEvent.StatusRemoved(enemy, CombatStatusIds.Marked),
                new BattleEvent.Regenerated(jin, Hp: 4, Mp: 2),
                new BattleEvent.Regenerated(jin, Hp: 4, Mp: 0),
                new BattleEvent.Regenerated(student, Hp: 0, Mp: 2),
                new BattleEvent.Healed(jin, heal, student, Critical: false, Hp: 45, Mp: 4),
                new BattleEvent.Healed(student, heal, student, Critical: true, Hp: 30, Mp: 6),
                new BattleEvent.BarrierRaised(jin, barrier, jin, Critical: false, Barrier: 45),
                new BattleEvent.Struck(enemy, sword, jin, 75, 20, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 30)),
                new BattleEvent.StatusRemoved(jin, CombatStatusIds.Barrier),
                new BattleEvent.Downed(enemy),
            ],
            text);

        Assert.All(
            lines,
            line => Assert.True(
                !line.Contains('{', StringComparison.Ordinal) && !line.Contains('◆', StringComparison.Ordinal) && !line.Contains('\u2212'),
                $"写出来的这一行不对：{line}"));
        Assert.Equal(
            [
                "第 2 轮",
                "烬对敌人甲使用「剑攻击」，命中（命中几率 80%，掷出 35）。敌人甲受到 30 点伤害。",
                "烬对敌人甲使用「剑攻击」，命中并暴击（命中几率 80%，掷出 3）。敌人甲受到 45 点伤害。",
                "敌人甲对学生使用「剑攻击」，未命中（命中几率 75%，掷出 92）。",
                "烬对敌人甲使用「标记目标」。敌人甲获得 1 层持续 3 回合的「标记」。",
                "学生使用「防御」，获得「格挡」。",
                "敌人甲的「标记」解除了。",
                "烬恢复 4 点 HP、2 点 MP（自然恢复）。",
                "烬恢复 4 点 HP（自然恢复）。",
                "学生恢复 2 点 MP（自然恢复）。",
                "烬对学生使用「紧急治疗」。学生恢复 45 点 HP、4 点 MP。",
                "学生对自己使用「紧急治疗」，暴击。学生恢复 30 点 HP、6 点 MP。",
                "烬对自己使用「凝聚屏障」。烬获得能够抵挡 45 点伤害的「屏障」。",
                "敌人甲对烬使用「剑攻击」，命中（命中几率 75%，掷出 20）。烬受到 30 点伤害，「屏障」挡下其中 30 点。",
                "烬的「屏障」解除了。",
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
