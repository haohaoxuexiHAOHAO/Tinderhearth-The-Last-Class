using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一场讨伐里发生的一件事。几种是一个封口的家族：别处加不进新的一种，看到哪一种就写哪一句。</summary>
/// <remarks>
/// 记哪几样照工作区根 desc/战斗规则.md 的「画面上一直显示的」那一条战斗日志：每一下打成了什么样，状态挂上与解除，自然恢复，谁倒下；
/// 治疗与「屏障」跟着记，它们也是一个技能做成的一件事；打死敌人拿到了什么、从留在原地的包裹里拿了什么、开宝箱开出了什么也记，
/// 屏上那一行即时提示照它写（desc 的「地上不放东西」）。
/// 走路与撤离不记，那一条没写它们；指挥接管学生记成他获得「受到指挥」那一条。每一轮开头另记一条，好分段。
///
/// 战斗日志、治疗的数字与回复的粒子都读这一份，引擎层不自己比前后的血量去猜：两边各算一遍，迟早一边写回了 4 点、一边冒的是 5。
/// 一场一份，照发生的先后记在 <see cref="Battle.Log"/> 里；它不进存档，这一场打完就没了。
/// </remarks>
public abstract record BattleEvent
{
    private BattleEvent()
    {
    }

    /// <summary>新的一轮开始了。</summary>
    /// <param name="Round">第几轮，从 1 起。</param>
    public sealed record RoundStarted(int Round) : BattleEvent;

    /// <summary>一个技能打一个人的一下。打几下的每下一条，打到几个人的每人每下一条，照打的先后。</summary>
    /// <param name="Actor">谁打的。</param>
    /// <param name="Skill">用的哪个技能。</param>
    /// <param name="Target">打的是谁。</param>
    /// <param name="HitPercent">命中几率，整数百分比：瞄准时头顶写的就是这个数（<see cref="StrikeOdds.HitPercent"/>）。</param>
    /// <param name="Roll">掷出的数，1 到 100：不大于 <paramref name="HitPercent"/> 就命中。</param>
    /// <param name="Strike">这一下打成了什么样：命中没有、暴击没有、打了多少。</param>
    public sealed record Struck(
        Combatant Actor, SkillDefinition Skill, Combatant Target, int HitPercent, int Roll, Strike Strike) : BattleEvent;

    /// <summary>一个技能给一个人挂上了一个状态：给对方挂的「标记」、给自己挂的「格挡」、指挥给学生的「受到指挥」都记。</summary>
    /// <param name="Actor">谁放的技能。</param>
    /// <param name="Skill">放的哪个技能。</param>
    /// <param name="Holder">挂在谁身上：给自己挂的就是放技能的那个人。</param>
    /// <param name="StatusId">挂的哪个状态（<see cref="CombatStatusIds"/>）。</param>
    /// <param name="Layers">这一下挂了几层。已经挂着的叠上去之后一共几层看那个人身上的（<see cref="Combatant.StackOf"/>）。</param>
    /// <param name="Turns">这一下给了几回合；到自己下一回合为止的「格挡」、到他这一回合结束为止的「受到指挥」是 <c>null</c>。</param>
    public sealed record StatusApplied(
        Combatant Actor, SkillDefinition Skill, Combatant Holder, string StatusId, int Layers, int? Turns) : BattleEvent;

    /// <summary>
    /// 一个人身上掉血的那一种状态生效了一下（<see cref="CombatStatusIds.Draining"/>）：灼烧、流血在他回合开始时，中毒在他回合结束时，
    /// 麻痹在他放完技能被电到时。扣到 0 的那一项照扣到的记；一点都没扣的不记这一条。
    /// </summary>
    /// <param name="Holder">谁身上的。</param>
    /// <param name="StatusId">哪一种。</param>
    /// <param name="Layers">那一刻身上几层：生效那一下按它分档。</param>
    /// <param name="Hp">扣了几点 HP。</param>
    /// <param name="Mp">扣了几点 MP：只有中毒扣，别的是 0。</param>
    /// <param name="HpAfter">扣完还剩几点 HP：屏上的血条播到这一下时落到它。同一刻扣好几下时，他此刻的 HP 已经是最后那个数了。</param>
    /// <param name="MpAfter">扣完还剩几点 MP。</param>
    public sealed record StatusDrained(
        Combatant Holder, string StatusId, int Layers, int Hp, int Mp, int HpAfter, int MpAfter) : BattleEvent;

    /// <summary>一个人身上的一个状态解除了：「标记」到期，「格挡」到了自己的下一回合，「屏障」挡完了，「受到指挥」在他这一回合结束或倒下时。</summary>
    /// <param name="Holder">谁身上的。</param>
    /// <param name="StatusId">解除的哪个状态（<see cref="CombatStatusIds"/>）。</param>
    public sealed record StatusRemoved(Combatant Holder, string StatusId) : BattleEvent;

    /// <summary>一个技能给一个人治疗了一下。回到上限为止，满着的那一项是 0；两项都是 0 也记，技能是放出去了的。</summary>
    /// <param name="Actor">谁放的技能。</param>
    /// <param name="Skill">放的哪个技能。</param>
    /// <param name="Target">给谁治疗：给自己的就是放技能的那个人。</param>
    /// <param name="Critical">暴击没有。</param>
    /// <param name="Hp">回了几点 HP。</param>
    /// <param name="Mp">回了几点 MP。</param>
    public sealed record Healed(Combatant Actor, SkillDefinition Skill, Combatant Target, bool Critical, int Hp, int Mp) : BattleEvent;

    /// <summary>一个技能给一个人挂上了「屏障」。</summary>
    /// <param name="Actor">谁放的技能。</param>
    /// <param name="Skill">放的哪个技能。</param>
    /// <param name="Target">挂在谁身上：给自己的就是放技能的那个人。</param>
    /// <param name="Critical">暴击没有。</param>
    /// <param name="Barrier">挂完之后他的屏障能挡几点：原来挂着的，取剩下的与这一次给的里大的那个（<see cref="Combatant.Barrier"/>）。</param>
    public sealed record BarrierRaised(Combatant Actor, SkillDefinition Skill, Combatant Target, bool Critical, int Barrier) : BattleEvent;

    /// <summary>轮到一个人、他自然恢复的那一刻。回满了一点没回的那一项是 0；两项都没回不记这一条。</summary>
    /// <param name="Who">谁回的。</param>
    /// <param name="Hp">回了几点 HP。</param>
    /// <param name="Mp">回了几点 MP。</param>
    public sealed record Regenerated(Combatant Who, int Hp, int Mp) : BattleEvent;

    /// <summary>一个人的 HP 打到了 0：我方的是倒下，敌方的是死亡。记在打倒他的那一下后面。</summary>
    /// <param name="Who">谁。</param>
    public sealed record Downed(Combatant Who) : BattleEvent;

    /// <summary>
    /// 我方的人打死一个敌人，照敌人的掉落掷出来的东西：进了打死他的那个人的背包的，与背包放不下、装进包裹留在他倒下那一格的
    /// （<see cref="Parcel"/>）。记在他倒下那一条后面；一样都没掉的不记这一条。即时提示那一行也读它。
    /// </summary>
    /// <param name="Killer">打死他的那个人：拿到的进他的背包，留在原地的只有他拿得了。</param>
    /// <param name="Victim">打死的是谁：掉的是他角色定义上写的，留在原地的在他倒下那一格。</param>
    /// <param name="Gained">进了背包的那几样，照掷的先后。</param>
    /// <param name="Left">背包放不下、留在原地的那几样，照掷的先后。</param>
    public sealed record Looted(
        Combatant Killer, Combatant Victim, IReadOnlyList<LootStack> Gained, IReadOnlyList<LootStack> Left) : BattleEvent;

    /// <summary>有人从留在原地的包裹里拿了一堆进背包：用掉了这一回合那一件占回合的事。即时提示那一行也读它。</summary>
    /// <param name="Who">谁拿的：那个包裹是他的。</param>
    /// <param name="Cell">包裹在哪一格。</param>
    /// <param name="Taken">拿进背包的是什么、几件：合进同一样那一堆只合进去一部分的，是合进去的那几件。</param>
    public sealed record TookFromParcel(Combatant Who, GridCell Cell, LootStack Taken) : BattleEvent;

    /// <summary>有人在讨伐里开了一个宝箱：宝箱与钥匙各少一件，开出来的进他的背包，用掉了这一回合那一件占回合的事。</summary>
    /// <param name="Who">谁开的：开的是他自己背包里的，开出来的也进他的背包。</param>
    /// <param name="Chest">开的是哪一种宝箱。</param>
    /// <param name="Gained">开出来的那几堆，同一种、同样几颗星的合成一堆，照头一回开出来的先后。</param>
    public sealed record OpenedChest(Combatant Who, ItemDefinition Chest, IReadOnlyList<LootStack> Gained) : BattleEvent;
}
