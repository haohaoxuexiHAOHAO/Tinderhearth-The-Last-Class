using System.Globalization;
using System.Text.RegularExpressions;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 讨伐时看得清发生了什么的端到端：读工程里的角色、技能、配置与文本表打一场，日志里记下的与真发生的对得上，
/// 写出来的每一句填的就是那几个数；没中的那一下掷出的数比几率大，回满了的那一项不记也不冒数字。
/// </summary>
/// <remarks>
/// 角色、技能、配置与文本表读的都是工程里那一份（<see cref="ShippedCombat"/>，只读不写）。那里的数是占位、会改，
/// 所以这里不写死 HP、伤害与回几点：拿每个人此刻的 HP、MP 对日志里记的那几条加加减减。随机源由用例给。
/// 日志那一页、治疗的数与粒子什么时候出来在引擎层，由作者照设计仓 reference/godot/出一趟征.md 的「跑一遍验收」实机看。
/// </remarks>
public class BattleLogE2ETests
{
    /// <summary>打了这么多轮还没人倒下，就是哪里卡住了。工程里那一份占位数几轮就有人倒下。</summary>
    private const int RoundCap = 30;

    /// <summary>
    /// 第一轮烬打挨着他的敌人甲一下；第二轮烬标记一个够得着的敌人、花 MP；别的回合谁都交给 AI，每一下都命中、不暴击，打到有人倒下。
    /// 学生 HP 过低时 AI 会先给自己放紧急治疗。
    /// 日志依次记着：第一轮开头、烬打的那一下、……、烬的标记、……、下一轮开头、有人回了 HP、烬回了 MP、……、打倒他的那一下、他倒下。
    /// 每个人此刻的 HP 与 MP 正好是满的减去日志里记的打掉的、花掉的，加上记的回了的；写出来的每一句填的就是记下的那几个数。
    /// </summary>
    [Fact]
    public void 主路径_烬打一下_标记一个敌人_下一轮开头有人回了HP与MP_打到有人倒下_日志与真发生的对得上()
    {
        var content = ShippedCombat.Content();
        var battle = Start(content, EveryoneHitsNoCritical());
        var (jin, near) = (Get(battle, "jin"), Get(battle, "diren1"));
        var mark = content.MarkTarget;
        Assert.True(mark.MpCost > 0, "标记目标要花 MP，下一轮开头才有回 MP 那一条");
        var spent = battle.Combatants.ToDictionary(c => c, _ => 0);

        // 第一轮：烬打挨着他的敌人甲一下，几率就是瞄准时写的那个，结束回合。
        var odds = battle.Preview(jin.BasicAttack, near)!;
        Assert.True(battle.UseSkill(jin.BasicAttack, near).Used);
        var hit = battle.Log.OfType<BattleEvent.Struck>().Single(s => s.Actor == jin && s.Target == near);
        Assert.Equal((odds.HitPercent, true, odds.Damage), (hit.HitPercent, hit.Strike.Hit, hit.Strike.Damage));
        battle.EndTurn();

        // 轮到烬之前都交给 AI；第二轮烬标记一个够得着的敌人，结束回合。
        PlayUntil(battle, spent, () => battle.Current == jin);
        Assert.Equal(2, battle.Round);
        var marked = battle.Combatants.First(c => c.Side == CombatSide.Enemy && battle.RefusalFor(mark, c) is null);
        Assert.True(battle.UseSkill(mark, marked).Used);
        spent[jin] += mark.MpCost;
        var applied = mark.TargetStatus!;
        var marking = new BattleEvent.StatusApplied(jin, mark, marked, applied.StatusId, applied.Layers, applied.Turns);
        Assert.Equal(marking, battle.Log[^1]);
        battle.EndTurn();

        // 之后谁都交给 AI，打到有人倒下。
        PlayUntil(battle, spent, () => battle.Log.OfType<BattleEvent.Downed>().Any());

        var log = battle.Log.ToList();
        Assert.Equal(new BattleEvent.RoundStarted(1), log[0]);

        // 标记之后的下一轮开头到再下一轮开头之间：有人回了 HP（挨过打的），烬回了 MP（标记花掉的那几点）。
        var next = log.IndexOf(new BattleEvent.RoundStarted(3));
        Assert.True(next > log.IndexOf(marking), "打到有人倒下之前没进标记之后的下一轮");
        var after = log.IndexOf(new BattleEvent.RoundStarted(4));
        var regens = log[next..(after < 0 ? log.Count : after)].OfType<BattleEvent.Regenerated>().ToList();
        Assert.Contains(regens, r => r.Hp > 0);
        var jinRegen = regens.Single(r => r.Who == jin);
        Assert.True(jinRegen.Mp > 0);

        // 倒下的那一条紧跟在打倒他的那一下后面；这几条照先后排：烬打的那一下、标记、回 MP、倒下。
        var downed = log.OfType<BattleEvent.Downed>().First();
        var killing = Assert.IsType<BattleEvent.Struck>(log[log.IndexOf(downed) - 1]);
        Assert.Equal((downed.Who, true), (killing.Target, killing.Strike.Hit));
        Assert.Equal(0, downed.Who.Hp);
        int[] order = [log.IndexOf(hit), log.IndexOf(marking), log.IndexOf(jinRegen), log.IndexOf(downed)];
        Assert.Equal(order.Order(), order);

        // 每一下中没中只看掷出的数与几率：不大于就中。
        Assert.All(log.OfType<BattleEvent.Struck>(), s => Assert.Equal(s.Roll <= s.HitPercent, s.Strike.Hit));

        // 每个人此刻的 HP 与 MP 都由日志里记的那几条算得出来：打掉的减去屏障挡下的，加上自然恢复与治疗回的；
        // 倒下的那一个，打掉的不少于他剩下的。
        foreach (var who in battle.Combatants)
        {
            var healed = log.OfType<BattleEvent.Healed>().Where(h => h.Target == who).ToList();
            var hp = who.Panel.HpMax
                - log.OfType<BattleEvent.Struck>().Where(s => s.Target == who).Sum(s => s.Strike.Damage - s.Strike.Absorbed)
                + log.OfType<BattleEvent.Regenerated>().Where(r => r.Who == who).Sum(r => r.Hp)
                + healed.Sum(h => h.Hp);
            var mp = who.Panel.MpMax - spent[who]
                + log.OfType<BattleEvent.Regenerated>().Where(r => r.Who == who).Sum(r => r.Mp)
                + healed.Sum(h => h.Mp);
            if (who.IsDown)
            {
                Assert.True(hp <= 0, $"{who} 倒下了，日志里打掉的却比他的 HP 少 {hp}");
            }
            else
            {
                Assert.Equal(who.Hp, hp);
            }

            Assert.Equal(who.Mp, mp);
        }

        // 写出来的每一句：没有缺文本的占位与没填的花括号，填的数就是记下的那几个，照先后。
        var lines = BattleLogText.Lines(log, ProjectText());
        Assert.Equal(log.Count, lines.Count);
        for (var i = 0; i < log.Count; i++)
        {
            Assert.DoesNotContain('{', lines[i]);
            Assert.DoesNotContain('◆', lines[i]);
            Assert.Equal(NumbersIn(log[i]), NumbersIn(lines[i]));
        }
    }

    /// <summary>
    /// 第一轮烬标记敌人甲、谁都不打，结束回合打到第二轮：只有烬少了 MP，他那一条只回了 MP、HP 记 0，不冒治疗的数；
    /// 别人都满着，不记。第二轮烬打敌人甲，掷出 100，比命中几率大，没中，敌人甲一点没少，那一句写的是未命中。
    /// </summary>
    [Fact]
    public void 失败路径_没中的那一下掷出的数比几率大_回满了的那一项不记也不冒数字()
    {
        var content = ShippedCombat.Content();
        var battle = Start(content, () => 0.995);
        var (jin, near) = (Get(battle, "jin"), Get(battle, "diren1"));

        Assert.True(battle.UseSkill(content.MarkTarget, near).Used);
        while (battle.Round == 1)
        {
            battle.EndTurn();
        }

        var regen = Assert.Single(battle.Log.OfType<BattleEvent.Regenerated>());
        Assert.Equal((jin, 0), (regen.Who, regen.Hp));
        Assert.True(regen.Mp > 0);
        Assert.Null(DamagePopup.ForRegen(regen));
        Assert.Same(jin, battle.Current);

        var odds = battle.Preview(jin.BasicAttack, near)!;
        Assert.True(odds.HitPercent < 100, "命中几率有上限、到不了 100，掷出 100 才一定不中");
        Assert.True(battle.UseSkill(jin.BasicAttack, near).Used);

        var miss = Assert.IsType<BattleEvent.Struck>(battle.Log[^1]);
        Assert.Equal((odds.HitPercent, 100, false), (miss.HitPercent, miss.Roll, miss.Strike.Hit));
        Assert.True(miss.Roll > miss.HitPercent);
        Assert.Equal(near.Panel.HpMax, near.Hp);
        var line = BattleLogText.LineOf(miss, ProjectText());
        Assert.Contains("未命中", line, StringComparison.Ordinal);
        Assert.Equal(NumbersIn(miss), NumbersIn(line));
    }

    /// <summary>一个回合一个回合交给 AI，直到 <paramref name="done"/>；花掉的 MP 照每一下放的技能记。打满 <see cref="RoundCap"/> 轮还没到就让用例失败。</summary>
    private static void PlayUntil(Battle battle, Dictionary<Combatant, int> spent, Func<bool> done)
    {
        while (!done())
        {
            Assert.True(battle.Round <= RoundCap && battle.Outcome is null, $"打了 {battle.Round} 轮（{battle.Outcome}）还没到");
            foreach (var cast in BattleAi.PlayTurn(battle).OfType<AiCast>().Where(c => c.Use.Used))
            {
                spent[cast.Actor] += cast.Skill.MpCost;
            }
        }
    }

    /// <summary>一条记下的事写成一句时该填的那几个数，照写的先后。</summary>
    private static int[] NumbersIn(BattleEvent entry) => entry switch
    {
        BattleEvent.RoundStarted r => [r.Round],
        BattleEvent.Struck { Strike.Hit: false } s => [s.HitPercent, s.Roll],
        // 屏障挡了的那一下先写挡下几点，再写打到身上几点；全挡住的不写后一个数。
        BattleEvent.Struck { Strike.Absorbed: > 0 } s when s.Strike.Absorbed >= s.Strike.Damage => [s.HitPercent, s.Roll, s.Strike.Absorbed],
        BattleEvent.Struck { Strike.Absorbed: > 0 } s => [s.HitPercent, s.Roll, s.Strike.Absorbed, s.Strike.Damage - s.Strike.Absorbed],
        BattleEvent.Struck s => [s.HitPercent, s.Roll, s.Strike.Damage],
        BattleEvent.Healed h => [h.Hp, h.Mp],
        BattleEvent.BarrierRaised b => [b.Barrier],
        BattleEvent.StatusApplied { Turns: { } turns } a => [a.Layers, turns],
        BattleEvent.StatusApplied => [],
        BattleEvent.StatusRemoved => [],
        BattleEvent.Regenerated { Hp: > 0, Mp: > 0 } g => [g.Hp, g.Mp],
        BattleEvent.Regenerated { Hp: > 0 } g => [g.Hp],
        BattleEvent.Regenerated g => [g.Mp],
        BattleEvent.Downed => [],
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "没见过的一种事"),
    };

    /// <summary>一句里写着的那几个整数，照先后。人、技能与状态的名字里没有数字。</summary>
    private static int[] NumbersIn(string line) =>
        [.. Regex.Matches(line, "[0-9]+").Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))];

    /// <summary>8 × 5 的一间空屋：烬 (2,1)、学生 (2,3) 在左边，敌人甲 (3,1) 挨着烬，敌人乙 (6,3) 在右边。</summary>
    private static Battle Start(CombatContent content, Func<double> roll)
    {
        StartingPosition[] positions =
        [
            new(new GridCell(2, 1), "jin", CombatSide.Ally),
            new(new GridCell(2, 3), "xuesheng", CombatSide.Ally),
            new(new GridCell(3, 1), "diren1", CombatSide.Enemy),
            new(new GridCell(6, 3), "diren2", CombatSide.Enemy),
        ];
        var room = BattleRoom.Create(TestBattles.Floor(8, 5), [], positions, content.Characters);
        return Battle.Start(room, content, roll, new PartyGrowth(), loot: null);
    }

    /// <summary>
    /// 每一下都命中、不暴击，治疗也不暴击：随机源总给 0.3。命中那一掷掷出 31，比工程里那一份的命中几率都小；暴击那一掷比 0.3，
    /// 比那一份的暴击几率都大。不照一掷命中、一掷暴击轮着给：治疗只掷一次暴击，轮着给的话后面的命中与暴击就错开了。
    /// </summary>
    private static Func<double> EveryoneHitsNoCritical() => () => 0.3;

    private static TextCatalog ProjectText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
