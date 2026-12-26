using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 我方必备的两个辅助技能：紧急治疗回 HP 与 MP，凝聚屏障挂「屏障」、挨打时先扣它；两个都对自己或 3 格以内站着的自己人放，
/// 不掷命中，只掷一次暴击。规则在工作区根 desc/技能.md 的「基础技能」与 desc/状态.md。
/// </summary>
/// <remarks>
/// 每个人的面板都一样：HP 100、MP 50、防御 0、命中率 1、闪避率 0、暴击几率 0.25、暴击倍率 1.5；魔法攻击照规则从 100% 起。
/// 普通攻击的伤害式子是 30，防御是 0，所以命中就打 30 点。体质都是 5：凝聚屏障挡「10 + 体质 × 100%」= 15 点。
/// 紧急治疗回 HP 上限的 25%（25 点）与 MP 上限的 10%（5 点），暴击时乘 1.5、向下取整（37 点与 7 点）。
/// 站位：烬 (0,0)、学生 (1,0)、学生乙 (5,0) 隔 5 格、敌人 (1,1) 挨着烬与学生；出手顺序烬、学生、学生乙、敌人。
/// </remarks>
public class BattleAidTests
{
    private const double NoCritical = 0.99;

    private const double Critical = 0.0;

    private static readonly CombatConfig SamePanels = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, mp: 50, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0.25, critMultiplier: 1.5));

    [Fact]
    public void 我方技能栏是兵器攻击加必备的四个_主角最后多一格指挥_敌人只会自己角色定义上写的()
    {
        var bare = TestBattles.Character("diren2") with { SkillIds = [TestBattles.BasicAttack.Id] };
        var battle = Start(extraFoe: (bare, new GridCell(7, 2)));
        var (jin, student, foe, plain) = (battle.Current, Get(battle, "xuesheng"), Get(battle, "diren1"), Get(battle, "diren2"));

        Assert.Equal(
            ["basic_attack", "defend", "mark_target", "condense_barrier", "emergency_treatment", "command"], jin.Skills.Select(s => s.Id));
        Assert.Equal(
            ["basic_attack", "defend", "mark_target", "condense_barrier", "emergency_treatment"], student.Skills.Select(s => s.Id));
        Assert.Equal(["basic_attack", "defend", "mark_target"], foe.Skills.Select(s => s.Id));
        Assert.Same(foe.Skills[1], foe.Defend);
        Assert.Equal(["basic_attack"], plain.Skills.Select(s => s.Id));
        Assert.Null(plain.Defend);
    }

    [Fact]
    public void 对自己与三格以内站着的自己人放得出_对面的人与够不着的人被拒_什么都不改也不掷骰()
    {
        var battle = Start(roll: TestBattles.NoRolls);
        var (jin, near, far, foe) = (battle.Current, Get(battle, "xuesheng"), Get(battle, "xuesheng2"), Get(battle, "diren1"));

        foreach (var skill in (SkillDefinition[])[Heal(jin), Barrier(jin)])
        {
            Assert.Null(battle.RefusalFor(skill, jin));
            Assert.Null(battle.RefusalFor(skill, near));
            Assert.Equal(SkillRefusal.OutOfRange, battle.RefusalFor(skill, far));
            Assert.Equal(SkillRefusal.WrongTarget, battle.UseSkill(skill, foe).Refusal);
        }

        Assert.Equal(50, jin.Mp);
        Assert.False(battle.TurnActionUsed);
        Assert.Equal(0, foe.Barrier);
    }

    [Fact]
    public void 倒下的自己人被拒()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical), attack: TestBattles.BasicAttackDealing(1000));
        var (jin, near) = (battle.Current, Get(battle, "xuesheng"));
        EndTurns(battle, 3);
        Assert.True(battle.UseSkill(battle.Current.BasicAttack, near).Used);
        Assert.True(near.IsDown);
        battle.EndTurn();
        Assert.Same(jin, battle.Current);

        Assert.Equal(SkillRefusal.WrongTarget, battle.RefusalFor(Heal(jin), near));
        Assert.Equal(SkillRefusal.WrongTarget, battle.RefusalFor(Barrier(jin), near));
    }

    [Fact]
    public void MP不够放不出来()
    {
        var battle = Start(roll: TestBattles.NoRolls, config: TestBattles.Config(panel: TestBattles.FlatPanel(hp: 100, mp: 19)));
        var jin = battle.Current;

        Assert.Equal(SkillRefusal.NotEnoughMp, battle.UseSkill(Heal(jin), jin).Refusal);
        Assert.Equal(SkillRefusal.NotEnoughMp, battle.UseSkill(Barrier(jin), jin).Refusal);
        Assert.Equal(19, jin.Mp);
    }

    /// <summary>敌人先打学生一下（30 点），第二轮烬给他治疗：不掷命中，只掷一次暴击；回 25 点 HP，MP 满着回 0。</summary>
    [Fact]
    public void 紧急治疗回目标HP上限与MP上限的几成_回到上限为止_只掷一次暴击()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical, NoCritical));
        var (jin, near) = (battle.Current, Get(battle, "xuesheng"));
        HitOnce(battle, near);
        Assert.Equal(70, near.Hp);

        var use = battle.UseSkill(Heal(jin), near);

        Assert.True(use.Used);
        Assert.Empty(use.Strikes);
        Assert.Equal(new AidOn(near, Critical: false, Hp: 25, Mp: 0, HpAfter: 95, MpAfter: 50, Barrier: 0), use.Aid);
        Assert.Equal((95, 50), (near.Hp, near.Mp));
        Assert.Equal(30, jin.Mp);
        Assert.True(battle.TurnActionUsed);
        Assert.Equal(new BattleEvent.Healed(jin, Heal(jin), near, Critical: false, Hp: 25, Mp: 0), battle.Log[^1]);
    }

    /// <summary>暴击时回的乘魔法暴击倍率：37 点 HP 只回到上限 100，记的是回了 30；烬给自己治疗，付了 20 MP 之后再回 7 点。</summary>
    [Fact]
    public void 紧急治疗暴击乘魔法暴击倍率_给自己放的先付MP再回()
    {
        var battle = Start(TestBattles.Rolls(0.0, NoCritical, Critical));
        var jin = battle.Current;
        HitOnce(battle, jin);
        Assert.Equal(70, jin.Hp);

        var use = battle.UseSkill(Heal(jin), jin);

        Assert.Equal(new AidOn(jin, Critical: true, Hp: 30, Mp: 7, HpAfter: 100, MpAfter: 37, Barrier: 0), use.Aid);
        Assert.Equal((100, 37), (jin.Hp, jin.Mp));
    }

    /// <summary>
    /// 烬给自己挂屏障，挡 15 点，不在身上的状态里；挂着过了自己的回合也还在。敌人打他 30 点：先由屏障挡下 15，扣 15 点 HP，
    /// 屏障挡完了，记一条解除。
    /// </summary>
    [Fact]
    public void 凝聚屏障挂上屏障_挨打时先扣屏障再扣HP_挡完就没了()
    {
        var battle = Start(TestBattles.Rolls(NoCritical, 0.0, NoCritical));
        var jin = battle.Current;

        var use = battle.UseSkill(Barrier(jin), jin);

        Assert.Equal(new AidOn(jin, Critical: false, Hp: 0, Mp: 0, HpAfter: 100, MpAfter: 30, Barrier: 15), use.Aid);
        Assert.Equal(15, jin.Barrier);
        Assert.Empty(jin.Statuses);
        Assert.Equal(new BattleEvent.BarrierRaised(jin, Barrier(jin), jin, Critical: false, Barrier: 15), battle.Log[^1]);

        EndTurns(battle, 3);
        var foe = battle.Current;
        var strike = Assert.Single(battle.UseSkill(foe.BasicAttack, jin).Strikes);

        Assert.Equal(new StrikeOn(jin, new Strike(Hit: true, Critical: false, Damage: 30, Absorbed: 15), HpAfter: 85), strike);
        Assert.Equal((85, 0), (jin.Hp, jin.Barrier));
        Assert.Equal(new BattleEvent.StatusRemoved(jin, CombatStatusIds.Barrier), battle.Log[^1]);
    }

    /// <summary>屏障比这一下厚：整下都挡住，HP 不掉，屏障还剩着，不记解除；到自己的下一回合也不解除。</summary>
    [Fact]
    public void 屏障比这一下厚_整下挡住_剩下的接着挡_到自己的回合也不解除()
    {
        var battle = Start(TestBattles.Rolls(NoCritical, 0.0, NoCritical), attack: TestBattles.BasicAttackDealing(10));
        var jin = battle.Current;
        Assert.True(battle.UseSkill(Barrier(jin), jin).Used);
        EndTurns(battle, 3);

        var strike = Assert.Single(battle.UseSkill(battle.Current.BasicAttack, jin).Strikes);

        Assert.Equal(new Strike(Hit: true, Critical: false, Damage: 10, Absorbed: 10), strike.Strike);
        Assert.Equal((100, 5), (jin.Hp, jin.Barrier));
        Assert.IsType<BattleEvent.Struck>(battle.Log[^1]);
        battle.EndTurn();
        Assert.Same(jin, battle.Current);
        Assert.Equal(5, jin.Barrier);
    }

    /// <summary>
    /// 再挂一次取剩下的与这一次给的里大的那个：烬暴击给学生挂 22 点，学生自己再挂 15 点还是 22；敌人打掉 20 点剩 2，
    /// 第二轮学生自己再挂 15 点（冷却改成 1），就是 15。
    /// </summary>
    [Fact]
    public void 再挂一次取剩下的与这一次给的里大的那个()
    {
        var quick = TestBattles.CondenseBarrier with { Cooldown = 1 };
        var battle = Start(
            TestBattles.Rolls(Critical, NoCritical, 0.0, NoCritical, NoCritical),
            attack: TestBattles.BasicAttackDealing(20),
            skills: [quick]);
        var (jin, near) = (battle.Current, Get(battle, "xuesheng"));

        Assert.Equal(22, battle.UseSkill(Barrier(jin), near).Aid!.Value.Barrier);
        battle.EndTurn();
        Assert.Equal(22, battle.UseSkill(Barrier(near), near).Aid!.Value.Barrier);
        EndTurns(battle, 2);
        battle.UseSkill(battle.Current.BasicAttack, near);
        Assert.Equal((100, 2), (near.Hp, near.Barrier));
        EndTurns(battle, 2);
        Assert.Same(near, battle.Current);

        Assert.Equal(15, battle.UseSkill(Barrier(near), near).Aid!.Value.Barrier);
        Assert.Equal(15, near.Barrier);
    }

    /// <summary>
    /// 物理、魔法伤害都挡，穿透的也是物理、魔法的一种，照挡；真实伤害写多少扣多少，屏障不挡
    /// （desc/状态.md 的「屏障」与 desc/各类公式计算.md 的「穿透伤害与真实伤害」）。
    /// </summary>
    [Theory]
    [InlineData(DamageKind.Physical, 15)]
    [InlineData(DamageKind.Magic, 15)]
    [InlineData(DamageKind.PhysicalPenetrating, 15)]
    [InlineData(DamageKind.MagicPenetrating, 15)]
    [InlineData(DamageKind.True, 0)]
    public void 物理魔法与穿透伤害都挡_真实伤害不挡(DamageKind kind, int absorbed)
    {
        var battle = Start(
            TestBattles.Rolls(NoCritical, 0.0, NoCritical),
            attack: TestBattles.BasicAttack with { Damage = TestBattles.Hits(30, kind) });
        var jin = battle.Current;
        Assert.True(battle.UseSkill(Barrier(jin), jin).Used);
        EndTurns(battle, 3);

        var strike = Assert.Single(battle.UseSkill(battle.Current.BasicAttack, jin).Strikes).Strike;

        Assert.Equal((30, absorbed), (strike.Damage, strike.Absorbed));
        Assert.Equal(100 - 30 + absorbed, jin.Hp);
        Assert.Equal(15 - absorbed, jin.Barrier);
    }

    /// <summary>
    /// 瞄准时算的与真放时一样：不暴击时回到上限为止真回得了的那几点，给自己放的先付 MP 再回；屏障算放完能挡几点，
    /// 已经挂着更厚的算剩下的。对面的人与倒下的人没有这一份，不治疗也不挂屏障的技能也没有。
    /// </summary>
    [Fact]
    public void 瞄准时写的就是真放时给的_屏障已经更厚的写剩下的()
    {
        var battle = Start(TestBattles.Rolls(Critical, 0.0, NoCritical, NoCritical));
        var (jin, near, foe) = (battle.Current, Get(battle, "xuesheng"), Get(battle, "diren1"));
        Assert.Equal(22, battle.UseSkill(Barrier(jin), near).Aid!.Value.Barrier);
        HitOnce(battle, jin);

        // 烬付过 20 点挂屏障，剩 30：再给自己治疗先付 20 剩 10，回 5 到 15；HP 70 回 25 到 95。
        var preview = battle.PreviewAid(Heal(jin), jin);
        Assert.Equal(new AidOn(jin, Critical: false, Hp: 25, Mp: 5, HpAfter: 95, MpAfter: 15, Barrier: 0), preview);
        Assert.Equal(22, battle.PreviewAid(Barrier(jin), near)!.Value.Barrier);
        Assert.Equal(15, battle.PreviewAid(Barrier(jin), jin)!.Value.Barrier);
        Assert.Null(battle.PreviewAid(Heal(jin), foe));
        Assert.Null(battle.PreviewAid(jin.Defend!, jin));

        Assert.Equal(preview, battle.UseSkill(Heal(jin), jin).Aid);
        Assert.Equal((95, 15), (jin.Hp, jin.Mp));
    }

    /// <summary>每一下记着打完他的屏障还剩几点：画面照它在挡完的那一下收护罩。</summary>
    [Fact]
    public void 每一下记着打完还剩几点屏障()
    {
        var battle = Start(TestBattles.Rolls(NoCritical, 0.0, NoCritical, 0.0, NoCritical), attack: TestBattles.BasicAttackDealing(10));
        var jin = battle.Current;
        Assert.True(battle.UseSkill(Barrier(jin), jin).Used);
        EndTurns(battle, 3);
        var foe = battle.Current;

        var first = Assert.Single(battle.UseSkill(foe.BasicAttack, jin).Strikes);
        battle.EndTurn();
        EndTurns(battle, 3);
        var second = Assert.Single(battle.UseSkill(foe.BasicAttack, jin).Strikes);

        Assert.Equal((100, 5), (first.HpAfter, first.BarrierAfter));
        Assert.Equal((95, 0), (second.HpAfter, second.BarrierAfter));
    }

    /// <summary>量乘施放者的魔法攻击、暴击乘他的魔法暴击倍率，算完才向下取整；回多少照目标的 HP 上限与 MP 上限。</summary>
    [Fact]
    public void 治疗与屏障的量乘施放者的魔法攻击_暴击乘魔法暴击倍率_算完才取整()
    {
        var attributes = TestBattles.Character("jin").Attributes;
        var caster = CombatPanel.From(attributes, TestBattles.FlatPanel(critChance: 0.4, critMultiplier: 1.5)) with { MagicAttack = 1.3 };
        var target = CombatPanel.From(attributes, TestBattles.FlatPanel(hp: 100, mp: 50));

        var heal = AidOdds.Compute(caster, attributes, target, TestBattles.EmergencyTreatment);
        var barrier = AidOdds.Compute(caster, attributes, target, TestBattles.CondenseBarrier);

        Assert.Equal(0.4, heal.CriticalChance, precision: 10);
        Assert.Equal(new AidAmounts(Hp: 32, Mp: 6, Barrier: 0), heal.Normal);      // 25 × 1.3 = 32.5，5 × 1.3 = 6.5
        Assert.Equal(new AidAmounts(Hp: 48, Mp: 9, Barrier: 0), heal.Critical);    // 再乘 1.5：48.75，9.75
        Assert.Equal(new AidAmounts(Hp: 0, Mp: 0, Barrier: 19), barrier.Normal);   // 15 × 1.3 = 19.5
        Assert.Equal(new AidAmounts(Hp: 0, Mp: 0, Barrier: 29), barrier.Critical); // 29.25
        Assert.Throws<ArgumentException>(() => AidOdds.Compute(caster, attributes, target, TestBattles.Defend));
    }

    /// <summary>8 × 3 的一间屋，站位照类上写的；另给一个敌人的站在给的那一格。</summary>
    private static Battle Start(
        Func<double>? roll = null,
        SkillDefinition? attack = null,
        IEnumerable<SkillDefinition>? skills = null,
        CombatConfig? config = null,
        (CharacterDefinition Character, GridCell Cell)? extraFoe = null)
    {
        List<(CharacterDefinition, CombatSide, GridCell)> positions =
        [
            (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
            (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(1, 0)),
            (TestBattles.Character("xuesheng2"), CombatSide.Ally, new GridCell(5, 0)),
            (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
        ];
        if (extraFoe is { } foe)
        {
            positions.Add((foe.Character, CombatSide.Enemy, foe.Cell));
        }

        return TestBattles.Start(
            8, 3, [.. positions], roll, config ?? SamePanels, [attack ?? TestBattles.BasicAttackDealing(30), .. skills ?? []]);
    }

    /// <summary>这一轮轮到敌人时让他打这个人一下，打完结束回合到下一轮烬的回合。</summary>
    private static void HitOnce(Battle battle, Combatant target)
    {
        EndTurns(battle, 3);
        Assert.True(battle.UseSkill(battle.Current.BasicAttack, target).Used);
        battle.EndTurn();
    }

    private static SkillDefinition Heal(Combatant who) => who.Skills.Single(s => s.Id == TestBattles.EmergencyTreatment.Id);

    private static SkillDefinition Barrier(Combatant who) => who.Skills.Single(s => s.Id == TestBattles.CondenseBarrier.Id);

    private static void EndTurns(Battle battle, int count)
    {
        for (var i = 0; i < count; i++)
        {
            battle.EndTurn();
        }
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
