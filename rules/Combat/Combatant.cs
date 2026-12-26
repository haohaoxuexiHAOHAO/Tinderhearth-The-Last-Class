using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一场讨伐里上场的一个人：照哪一份角色定义、站在哪一边、站在哪一格，还剩多少 HP 与 MP、挂着什么、哪几个技能在冷却。</summary>
/// <remarks>
/// 同一份角色定义可以上场好几个（两个一样的敌人），分得开他们的是 <see cref="Index"/>，不是角色标识。
/// 只有 <see cref="Battle"/> 改得动他。
///
/// 冷却按他自己的回合数算（工作区根 desc/战斗规则.md 的「冷却与额外回合」）：一个技能在他第 T 个回合用过、冷却 N，
/// 到他第 T + N 个回合才能再用，别人的回合不算。
///
/// HP 与 MP 开打时都是满的，在他自己的回合开始时照面板各回一次（<see cref="Regenerate"/>）。
/// </remarks>
public sealed class Combatant
{
    private readonly HashSet<string> _statuses = new(StringComparer.Ordinal);
    private readonly List<string> _applied = [];
    private readonly Dictionary<string, StatusStack> _stacks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _usedOnOwnTurn = new(StringComparer.Ordinal);

    internal Combatant(
        int index,
        CharacterDefinition character,
        int level,
        CharacterAttributes attributes,
        CombatSide side,
        GridCell cell,
        CombatPanel panel,
        SkillDefinition basicAttack,
        IReadOnlyList<SkillDefinition> others,
        SkillDefinition? defend,
        bool isTarget)
    {
        if (defend is not null && !others.Contains(defend))
        {
            throw new ArgumentException($"{character.Id} 的防御「{defend.Id}」不在他会的那几个技能里", nameof(defend));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        Index = index;
        Character = character;
        Level = level;
        Attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        Side = side;
        Cell = cell;
        IsTarget = isTarget;
        Panel = panel;
        Hp = panel.HpMax;
        Mp = panel.MpMax;
        BasicAttack = basicAttack;
        Defend = defend;
        Skills = [basicAttack, .. others];
    }

    /// <summary>他的站位在场景里排第几，从 0 起。敏捷一样时按它排先后。</summary>
    public int Index { get; }

    /// <summary>他照的那一份角色定义。</summary>
    public CharacterDefinition Character { get; }

    /// <summary>他几级：上场那一刻照他练到的那一级定，这一场里不变，经验回去结算时才给。打死敌人拿多少击杀经验照它与敌人的等级差算。</summary>
    public int Level { get; }

    /// <summary>他站在哪一边：我方或敌方。</summary>
    public CombatSide Side { get; }

    /// <summary>他是不是这条委托要清的目标：战斗区域里作者标的那几个敌人。打倒了就算清掉一个。</summary>
    public bool IsTarget { get; }

    /// <summary>他此刻站在哪一格。</summary>
    public GridCell Cell { get; internal set; }

    /// <summary>他的面板，开打时照他的属性算一次。</summary>
    public CombatPanel Panel { get; }

    /// <summary>还剩多少 HP，最少 0。</summary>
    public int Hp { get; private set; }

    /// <summary>还剩多少 MP，最少 0。开打时是 MP 上限，放技能时扣它写的消耗。</summary>
    public int Mp { get; private set; }

    /// <summary>HP 到 0 了：我方的是倒下，敌方的是死亡。倒下、死了的不再行动，也选不中。</summary>
    /// <remarks>选不中是照「神秘庇佑」那一条（工作区根 desc/状态.md）；那个状态本身这一场还没有，扶起也还没有。</remarks>
    public bool IsDown => Hp == 0;

    /// <summary>还占着那一格：站着的人与倒下的我方；死了的敌人从格子上拿掉，那一格谁都走得进去。</summary>
    public bool OccupiesCell => !IsDown || Side == CombatSide.Ally;

    /// <summary>他挂着的状态，按标识记；认得哪几个在 <see cref="CombatStatusIds"/>。按层数算的那几个几层、剩几回合看 <see cref="StackOf"/>。</summary>
    public IReadOnlySet<string> Statuses => _statuses;

    /// <summary>
    /// 他身上挂着的照挂上的先后：<see cref="Statuses"/> 里的每一个，挂着「屏障」时加上它（<see cref="CombatStatusIds.Barrier"/>）。
    /// 已经挂着的再挂一次不挪位置；解除了再挂上排到最后。技能栏上方那一行与角色信息面板照它排同一类里的先后。
    /// </summary>
    public IReadOnlyList<string> AppliedInOrder => _applied;

    /// <summary>他的普通攻击：他带的那一个兵器攻击。</summary>
    public SkillDefinition BasicAttack { get; }

    /// <summary>他的防御：我方必备的那一个，敌人要角色定义上写了才有；不会防御是 <c>null</c>。AI 打不着人时放它。</summary>
    public SkillDefinition? Defend { get; }

    /// <summary>
    /// 他会的技能，照这个先后摆：普通攻击，再是我方必备的那几个（防御、标记目标、凝聚屏障、紧急治疗）、主角必备的指挥（只有烬）与角色定义上他另外会的；
    /// 敌人是普通攻击加角色定义上写的（<see cref="CombatContent.OtherSkillsOf"/>）。
    /// </summary>
    public IReadOnlyList<SkillDefinition> Skills { get; }

    /// <summary>
    /// 身上的「屏障」还能挡几点伤害；没挂是 0。受到伤害时先由它挡，挡完就没了；再挂一次，取剩下的与这一次给的里大的那个
    /// （工作区根 desc/状态.md）。它不按层数算，所以不在 <see cref="Statuses"/> 里；只记这一场，离开战斗区域就没了。
    /// </summary>
    public int Barrier { get; private set; }

    /// <summary>他过到第几个自己的回合了，从 1 起；还没轮到过他是 0。</summary>
    public int OwnTurns { get; private set; }

    /// <summary>他是不是主角烬：我方阶段永远是烬第一个动。</summary>
    public bool IsProtagonist => Character.Id == CharacterDefinition.ProtagonistId;

    /// <summary>
    /// 此刻的四项属性，技能的式子代它：角色定义上开局写的加上他分进去的那几点，上场那一刻定，这一场里不变。
    /// 宝物、天赋与状态给的等它们落地时加在这里。
    /// </summary>
    public CharacterAttributes Attributes { get; }

    /// <summary>此刻的敏捷，出手顺序按它排。</summary>
    public int Agility => Attributes.Agility;

    /// <summary>每回合回满到多少行动力：角色定义上的起步值，状态、地形与天赋改它的那一份等它们落地时加在这里。</summary>
    public int FullActionPoints => Character.ActionPoints;

    /// <summary>这个技能还要再过几个他自己的回合才能用；0 就是现在能用。</summary>
    public int CooldownLeft(SkillDefinition skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return _usedOnOwnTurn.TryGetValue(skill.Id, out var usedOn) ? Math.Max(0, usedOn + skill.Cooldown - OwnTurns) : 0;
    }

    /// <summary>他身上那一个按层数与回合数算的状态：几层、剩几回合；没挂着是 <c>null</c>。</summary>
    public StatusStack? StackOf(string statusId)
    {
        ArgumentNullException.ThrowIfNull(statusId);
        return _stacks.GetValueOrDefault(statusId);
    }

    /// <summary>
    /// 此刻的面板：开打时算的那一份，加上身上的状态给的（工作区根 desc/各类公式计算.md 的「属性换算成面板」：状态给的加在算出来的数上）。
    /// 现在只有「标记」改它：闪避率减去几层叠起来的那么多。减到 0 以下照减，只在算出命中几率之后才限制（同一份的「命中」）。
    /// </summary>
    /// <param name="stackRatio">叠加的折算比例，战斗配置里那一格（<see cref="StatusConfig.StackRatio"/>）。</param>
    public CombatPanel PanelNow(double stackRatio) => StackOf(CombatStatusIds.Marked) is { } marked
        ? Panel with { DodgeRate = Panel.DodgeRate - marked.Effect(stackRatio) }
        : Panel;

    public override string ToString() => $"{Character.Id}（站位第 {Index + 1} 个，在 {Cell}）";

    /// <summary>
    /// 他自己的回合开始，与行动力回满同一刻：回合数加一，「格挡」解除 —— 它到自己下一回合为止（工作区根 desc/状态.md 的「持续多久」）。
    /// 掉血与自然恢复接着由 <see cref="Battle"/> 照先后一样一样算。
    /// </summary>
    /// <returns>「格挡」这一下解除了没有。记进这一场的日志用。</returns>
    internal bool BeginOwnTurn()
    {
        OwnTurns++;
        return Drop(CombatStatusIds.Block);
    }

    /// <summary>自然恢复：HP 与 MP 照面板各回一次，都不超过上限。在他自己的回合开始时、掉血那几种扣完之后（<see cref="Battle"/>）。</summary>
    /// <remarks>
    /// 工作区根 desc/状态.md 里「营养不良」「瘟疫」都写成「自己的回合开始时」改它，那两个状态等状态落地（设计仓台账 GP-18）时在这里判。
    /// 倒下的人轮不到自己的回合，所以不回，也就不会自己站起来。
    /// </remarks>
    /// <returns>HP 与 MP 各回了几点：回满了的那一项是 0。</returns>
    internal (int HpGained, int MpGained) Regenerate()
    {
        var (hpBefore, mpBefore) = (Hp, Mp);
        Hp = Math.Min(Panel.HpMax, Hp + Panel.HpRegen);
        Mp = Math.Min(Panel.MpMax, Mp + Panel.MpRegen);
        return (Hp - hpBefore, Mp - mpBefore);
    }

    /// <summary>
    /// 掉血的那一种生效一下：扣几层叠起来的那么多（<see cref="CombatStatusIds.DrainOf"/>），只扣 HP、不经屏障；中毒的 MP 也扣一样多。
    /// 各扣到 0 为止。没挂着这一种什么都不扣。
    /// </summary>
    /// <param name="statusId">掉血那四种里的一种。</param>
    /// <param name="ratio">叠加的折算比例，战斗配置里那一格。</param>
    /// <returns>HP 与 MP 各扣了几点。</returns>
    internal (int HpLost, int MpLost) Drain(string statusId, double ratio)
    {
        if (!CombatStatusIds.Draining.Contains(statusId))
        {
            throw new ArgumentOutOfRangeException(nameof(statusId), statusId, "不是掉血的那几种");
        }

        if (StackOf(statusId) is not { } stack)
        {
            return (0, 0);
        }

        var amount = CombatStatusIds.DrainOf(stack, ratio);
        var (hpBefore, mpBefore) = (Hp, Mp);
        Hp = Math.Max(0, Hp - amount);
        if (CombatStatusIds.DrainsMp.Contains(statusId))
        {
            Mp = Math.Max(0, Mp - amount);
        }

        return (hpBefore - Hp, mpBefore - Mp);
    }

    /// <summary>付这么多 MP。比剩下的多是调用方没先判付不付得起，当场抛，一点都不扣。</summary>
    internal void SpendMp(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        if (points > Mp)
        {
            throw new InvalidOperationException($"{this} 只剩 {Mp} 点 MP，付不起 {points} 点");
        }

        Mp -= points;
    }

    /// <summary>
    /// 他自己的回合结束：按回合数算的状态剩几回合各减 1，减到 0 的解除。获得那一回合也算，所以自己回合里挂上的，
    /// 这一回合结束时就减 1（工作区根 desc/状态.md 的「持续多久」）。
    /// </summary>
    /// <returns>这一下解除了的那几个状态，照标识排，同一个局面每次是同一个先后。记进这一场的日志用。</returns>
    internal IReadOnlyList<string> EndOwnTurn()
    {
        var expired = new List<string>();
        foreach (var stack in _stacks.Values.OrderBy(s => s.StatusId, StringComparer.Ordinal).ToList())
        {
            if (stack.EndOfHoldersTurn())
            {
                _stacks.Remove(stack.StatusId);
                Drop(stack.StatusId);
                expired.Add(stack.StatusId);
            }
        }

        return expired;
    }

    /// <summary>这个技能在他这一回合用过了，冷却从这一回合算起。</summary>
    internal void MarkUsed(SkillDefinition skill) => _usedOnOwnTurn[skill.Id] = OwnTurns;

    /// <summary>挂上一个状态；已经挂着就照旧，只有一层。</summary>
    internal void AddStatus(string statusId) => Hold(statusId);

    /// <summary>解除一个不按层数记的状态，比如「受到指挥」到了他这一回合结束。</summary>
    /// <returns>这一下解除了没有：本来就没挂是 <c>false</c>。</returns>
    internal bool RemoveStatus(string statusId) => Drop(statusId);

    /// <summary>挂上一个按层数与回合数算的状态；已经挂着就叠上去（<see cref="StatusStack"/>）。</summary>
    /// <param name="application">挂哪个、几层、几回合、每层的数。</param>
    /// <param name="maxLayers">这个状态最多叠几层。</param>
    internal void Apply(StatusApplication application, int maxLayers)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (!_stacks.TryGetValue(application.StatusId, out var stack))
        {
            stack = new StatusStack(application.StatusId);
            _stacks[application.StatusId] = stack;
        }

        stack.Add(application, maxLayers);
        Hold(application.StatusId);
    }

    /// <summary>受到这么多伤害：屏障挡得了的先由它挡，挡不下的扣 HP，扣到 0 为止。</summary>
    /// <param name="damage">这一下打了多少，不为负。</param>
    /// <param name="barrierAbsorbs">这一种伤害屏障挡不挡。</param>
    /// <returns>屏障挡下了几点；没挂屏障或者挡不了的是 0。</returns>
    internal int TakeDamage(int damage, bool barrierAbsorbs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        var absorbed = barrierAbsorbs ? Math.Min(Barrier, damage) : 0;
        Barrier -= absorbed;
        if (Barrier == 0)
        {
            _applied.Remove(CombatStatusIds.Barrier);
        }

        Hp = Math.Max(0, Hp - (damage - absorbed));
        return absorbed;
    }

    /// <summary>回这么多 HP 与 MP，各回到上限为止。</summary>
    /// <returns>各回了几点：满着的那一项是 0。</returns>
    internal (int Hp, int Mp) Heal(int hp, int mp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hp);
        ArgumentOutOfRangeException.ThrowIfNegative(mp);
        var (hpBefore, mpBefore) = (Hp, Mp);
        Hp = Math.Min(Panel.HpMax, Hp + hp);
        Mp = Math.Min(Panel.MpMax, Mp + mp);
        return (Hp - hpBefore, Mp - mpBefore);
    }

    /// <summary>挂上能挡这么多的屏障：已经挂着就取剩下的与这一次给的里大的那个。</summary>
    internal void RaiseBarrier(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (Barrier == 0 && amount > 0)
        {
            _applied.Add(CombatStatusIds.Barrier);
        }

        Barrier = Math.Max(Barrier, amount);
    }

    /// <summary>挂上：没挂着才记进挂上的先后，已经挂着的不挪位置。</summary>
    private void Hold(string statusId)
    {
        if (_statuses.Add(statusId))
        {
            _applied.Add(statusId);
        }
    }

    /// <summary>解除：挂着才解，先后里一起拿掉。</summary>
    /// <returns>这一下解除了没有：本来就没挂是 <c>false</c>。</returns>
    private bool Drop(string statusId)
    {
        if (!_statuses.Remove(statusId))
        {
            return false;
        }

        _applied.Remove(statusId);
        return true;
    }
}
