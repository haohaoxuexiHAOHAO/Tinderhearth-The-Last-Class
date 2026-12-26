namespace Tinderhearth.Rules.Combat;

/// <summary>一个技能放不出来的原因。被拒的那一下什么都不改：行动力、那一件占回合的事、冷却、MP 与谁的 HP 都不动，也不掷骰。</summary>
public enum SkillRefusal
{
    /// <summary>这一场已经分出胜负，不再有人行动。</summary>
    BattleOver,

    /// <summary>还在冷却。</summary>
    OnCooldown,

    /// <summary>剩下的 MP 不够付这个技能的消耗：付不起就放不出来（工作区根 desc/战斗规则.md 的「消耗、兵器与击退」）。</summary>
    NotEnoughMp,

    /// <summary>这个技能占回合，这一回合那一件占回合的事已经用掉了：做过了，或者换成了再走满一次。</summary>
    TurnActionUsed,

    /// <summary>这是指挥，这一轮已经指挥过一名学生：每轮只能指挥一人（工作区根 desc/战斗规则.md 的「玩家操作谁」）。</summary>
    CommandUsed,

    /// <summary>场上没有它放得出去的人：指挥要一名站着、这一轮还没轮到的学生。</summary>
    NoTarget,

    /// <summary>
    /// 对象不对：指向对面一个人的技能点了自己这一边的人，对自己施放的技能点了别人，对自己或友方一人放的技能点了对面的人，
    /// 指挥点了主角、对面的人或这一轮已经轮过的学生，或者点了倒下、死了的人。
    /// </summary>
    WrongTarget,

    /// <summary>目标不在施放距离以内。</summary>
    OutOfRange,
}

/// <summary>一个技能打一个人的一下打成了什么样。</summary>
/// <param name="Hit">命中没有。</param>
/// <param name="Critical">暴击没有。未命中不掷暴击，所以未命中时总是 <c>false</c>。</param>
/// <param name="Damage">打了多少，未命中是 0。「屏障」挡下的那一截也算在里面，扣掉的 HP 是它减 <paramref name="Absorbed"/>。</param>
/// <param name="Absorbed">其中「屏障」挡下了几点；没挂屏障、未命中或者挡不了的是 0。</param>
public readonly record struct Strike(bool Hit, bool Critical, int Damage, int Absorbed = 0);

/// <summary>打到谁的那一下：打的是谁、打成了什么样、打完他还剩多少 HP 与屏障。</summary>
/// <param name="Target">打的是谁。</param>
/// <param name="Strike">这一下打成了什么样。</param>
/// <param name="HpAfter">打完这一下他还剩多少 HP：画面上几下依次冒数时，血条照它一下一下掉。</param>
/// <param name="BarrierAfter">打完这一下他的「屏障」还能挡几点：挡完的那一下屏障的特效当场收。没挂屏障的是 0。</param>
public readonly record struct StrikeOn(Combatant Target, Strike Strike, int HpAfter, int BarrierAfter = 0);

/// <summary>治疗与挂「屏障」的那一下：给的是谁、暴击没有、回了几点、回完是多少、屏障挂到了多少。</summary>
/// <param name="Target">给的是谁。</param>
/// <param name="Critical">暴击没有。治疗与屏障不掷命中，只掷暴击。</param>
/// <param name="Hp">回了几点 HP：回到上限为止，满着的是 0；这个技能不治疗的是 0。</param>
/// <param name="Mp">回了几点 MP，同上。给自己放的，是付完 MP 之后再回的那几点。</param>
/// <param name="HpAfter">回完他有多少 HP：画面上血条照它换，不照播到那一刻的局面。</param>
/// <param name="MpAfter">回完他有多少 MP，同上。</param>
/// <param name="Barrier">放完之后他身上的「屏障」还能挡几点：画面照它播不播屏障的特效。这个技能不挂屏障的照写他身上原有的。</param>
public readonly record struct AidOn(Combatant Target, bool Critical, int Hp, int Mp, int HpAfter, int MpAfter, int Barrier);

/// <summary>施放一个技能的结果。</summary>
/// <param name="Refusal">放不出来的原因；放出去了是 <c>null</c>。</param>
/// <param name="Strikes">
/// 造成伤害的技能打的每一下，照打的先后：打到几个人的一个人打完再打下一个，打几下的一下一下排（<see cref="Battle.UseSkill"/>）。
/// 被拒了或者这个技能不造成伤害，是空表。
/// </param>
/// <param name="Aid">治疗与挂「屏障」的那一下；被拒了或者这个技能两样都没有，是 <c>null</c>。</param>
public sealed record SkillUse(SkillRefusal? Refusal, IReadOnlyList<StrikeOn> Strikes, AidOn? Aid)
{
    /// <summary>放出去了没有。</summary>
    public bool Used => Refusal is null;

    /// <summary>被拒了：什么都没打，也什么都没给。</summary>
    public static SkillUse Refused(SkillRefusal refusal) => new(refusal, [], null);
}
