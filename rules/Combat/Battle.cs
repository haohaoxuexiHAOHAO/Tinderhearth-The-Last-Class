using System.Diagnostics.CodeAnalysis;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一轮里的两个阶段：先我方，后敌方。</summary>
public enum BattlePhase
{
    /// <summary>我方阶段：烬第一个动，学生按敏捷从高到低。</summary>
    Ally,

    /// <summary>敌方阶段：敌人按敏捷从高到低。</summary>
    Enemy,
}

/// <summary>一场讨伐怎么收场。</summary>
public enum BattleOutcome
{
    /// <summary>敌人全部死亡。只在没有要清的目标的那种讨伐里判（讨伐那一间屋）；战斗区域里清完了也不结束。</summary>
    Victory,

    /// <summary>烬倒下，或者学生全部倒下。战斗区域里就是委托失败。</summary>
    Defeat,

    /// <summary>要清的目标都清掉之后，主角在入口撤离：委托完成。</summary>
    Completed,

    /// <summary>要清的目标没清完，主角就在入口撤离：撤出关卡，算委托失败，只是不黑屏。</summary>
    Retreated,
}

/// <summary>撤不了离的原因。被拒的那一下什么都不改。</summary>
public enum WithdrawRefusal
{
    /// <summary>这一场已经分出胜负。</summary>
    BattleOver,

    /// <summary>这一场没有入口：讨伐那一间屋。</summary>
    NoEntrance,

    /// <summary>轮到的不是主角：只有主角撤得了离，全队跟着他一起出去。</summary>
    NotProtagonist,

    /// <summary>主角不在入口那一格上。</summary>
    NotOnEntrance,

    /// <summary>撤离是这一回合那一件占回合的事，那一件已经用掉了：做过了，或者换成了再走满一次。</summary>
    TurnActionUsed,
}

/// <summary>一场讨伐打到哪了：谁站在哪一格，这一轮谁先谁后，轮到谁，他这一回合还剩多少行动力，分出胜负没有。</summary>
/// <remarks>
/// 规矩在工作区根 desc/战斗规则.md 的「轮与回合」：一轮先我方阶段、后敌方阶段，每人轮流过一个自己的回合。出手顺序在每轮开始
/// 按当时的敏捷排一次，这一轮里不再动；敏捷一样时按站位在场景里的先后，不掷骰。倒下、死了的不排进去，这一轮里才倒下的轮到他时跳过。
///
/// 引擎层只把点击翻成这里的命令、把结果画出来。走不通、放不出来的命令什么都不改，不抛，理由同 <see cref="Plot"/>：
/// 点了一格走不到、点了一个够不着的人，是玩家碰得到的正常结果。胜负一出，不再有人行动，命令一律不动。命中与暴击从开打时给的
/// 随机源掷，同一局面、同一串随机数，打出来的每一步都一样。这一场发生的每一件事照先后记在 <see cref="Log"/> 里。
///
/// 谁由玩家操作不在这里定：这里只记这一轮接管了哪个学生，谁归玩家、谁归 AI 由引擎层的控制器登记表答。
///
/// 我方的人打死敌人时照敌人的掉落掷一次，拿到的直接进打死他的那个人的背包（<see cref="BattleLoot"/>），放不下的装进包裹留在原地，
/// 挨着点开拿，拿一次用掉那一件占回合的事（<see cref="TakeFromParcel"/>）；讨伐那一间屋不掉东西。
///
/// 出征进的战斗区域有入口与要清的目标（<see cref="BattleRoom.HasObjective"/>），收场照工作区根 desc/战斗规则.md 的「完成标准」
/// 「撤离与退出」与「委托失败」：清完目标不结束这一关，敌人全死了也照旧一轮一轮走；主角走到入口那一格，用掉这一回合那一件
/// 占回合的事撤离，全队一起出去，清完了是委托完成，没清完是撤出关卡。目标还剩几个现数，不另存。
/// 没清完时撤离前那一道确认归引擎层：确认之前什么都不改，取消了就什么都没发生过。
/// </remarks>
public sealed class Battle
{
    private readonly CombatContent _content;
    private readonly Func<double> _roll;
    private readonly BattleLoot? _loot;
    private readonly List<BattleEvent> _log = [];
    private readonly List<Kill> _kills = [];
    private readonly List<Parcel> _parcels = [];
    private IReadOnlyList<Combatant> _order;
    private int _turnIndex;
    private Turn _turn;

    // 重置退回去的那一处：这一回合开始时他站在哪、账是多少。用过技能、从包裹里拿过东西、开过宝箱之后就退不回去了。
    private GridCell _turnStartCell;
    private TurnState _turnStartState;
    private bool _actedThisTurn;

    private Battle(BattleRoom room, CombatContent content, Func<double> roll, IReadOnlyList<Combatant> combatants, BattleLoot? loot)
    {
        Room = room;
        _content = content;
        _roll = roll;
        _loot = loot;
        Combatants = combatants;
        StartRound();
    }

    /// <summary>打的那一间屋。</summary>
    public BattleRoom Room { get; }

    /// <summary>这一场照的战斗配置：AI 看的那几条线也在里面（<see cref="CombatConfig.Ai"/>）。</summary>
    public CombatConfig Config => _content.Config;

    /// <summary>上场的每一个人，照站位在场景里的先后。倒下、死了的也还在这里。</summary>
    public IReadOnlyList<Combatant> Combatants { get; }

    /// <summary>第几轮，从 1 起。</summary>
    public int Round { get; private set; }

    /// <summary>这一轮的出手顺序：我方阶段的在前，敌方阶段的在后。这一轮开始时排的，这一轮里才倒下、死了的还在里面。</summary>
    public IReadOnlyList<Combatant> Order => _order;

    /// <summary>轮到谁。分出胜负之后停在最后行动的那个人。</summary>
    public Combatant Current => _order[_turnIndex];

    /// <summary>
    /// 这一轮从轮到的这个人起还没动的人，照这一轮的顺序，最多 <paramref name="count"/> 个；倒下、死了的不在里面。
    /// 动完的人出去，这一轮后面的人进来；下一轮的人不提前排进来，这一轮都动完了，下一轮开始时才照那时的敏捷排出来
    /// （工作区根 desc/战斗规则.md 的「轮与回合」）。讨伐那一屏上面那一队照它画。
    /// </summary>
    public IReadOnlyList<Combatant> ToActThisRound(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return [.. _order.Skip(_turnIndex).Where(c => !c.IsDown).Take(count)];
    }

    /// <summary>现在是哪一个阶段。</summary>
    public BattlePhase Phase => Current.Side == CombatSide.Ally ? BattlePhase.Ally : BattlePhase.Enemy;

    /// <summary>轮到的那个人还剩多少行动力。</summary>
    public int ActionPoints => _turn.ActionPoints;

    /// <summary>轮到的那个人这一回合那一件占回合的事用掉了没有：做了，或者换成了再走满一次。</summary>
    public bool TurnActionUsed => _turn.TurnActionUsed;

    /// <summary>
    /// 轮到的那个人这时候能不能重置移动：这一回合走过、还没用过技能、没从包裹里拿过东西、没开过宝箱，也还没分出胜负（工作区根 desc/战斗规则.md 的「占回合的事」）。
    /// </summary>
    public bool CanResetMove =>
        Outcome is null && !_actedThisTurn && (Current.Cell != _turnStartCell || _turn.State != _turnStartState);

    /// <summary>
    /// 这一轮烬对哪个学生用了指挥、接管了他；没接管是 <c>null</c>。轮到他时由玩家操作。他身上的「受到指挥」在他这一回合结束、
    /// 或者没轮到他就倒下时解除，这一格照旧记着，这一轮就指挥不了第二个；每轮开始时清掉，下一轮不指挥就回到 AI。
    /// </summary>
    public Combatant? TakenOver { get; private set; }

    /// <summary>分出胜负没有；还在打是 <c>null</c>。</summary>
    public BattleOutcome? Outcome { get; private set; }

    /// <summary>入口那一格；讨伐那一间屋没有，是 <c>null</c>。</summary>
    public GridCell? Entrance => Room.Entrance;

    /// <summary>这一场有没有要清的目标：有的话清完不结束、走回入口撤离；没有的话敌人全部死亡判胜利。</summary>
    public bool HasObjective => Room.HasObjective;

    /// <summary>要清的目标还剩几个：标成目标、还没被打倒的。每次现数，不另存。</summary>
    public int TargetsLeft => Combatants.Count(c => c.IsTarget && !c.IsDown);

    /// <summary>
    /// 这一场里我方打死的敌人，照打死的先后：谁打死了谁、打死那一刻算出来的击杀经验（工作区根 desc/战斗规则.md 的「经验与关系」：
    /// 击杀时就记下，撤出或失败也留着）。只记这一场，结算一趟出征时读它（<see cref="ExpeditionSettlement"/>）。
    /// </summary>
    public IReadOnlyList<Kill> Kills => _kills;

    /// <summary>这一场到此刻发生的每一件事，照发生的先后（<see cref="BattleEvent"/>）。只往后添，只记这一场，不进存档。</summary>
    /// <remarks>开打那一刻就有第一轮开头那一条。引擎层要接着往下读的，记住读到了第几条。</remarks>
    public IReadOnlyList<BattleEvent> Log => _log;

    /// <summary>
    /// 留在原地的包裹，照留下的先后：打死敌人时背包放不下的装在这里（<see cref="Parcel"/>）。拿空了的不在里面。
    /// 只在这一场里，不进存档：离开战斗区域，留着的就没了（工作区根 desc/战斗规则.md 的「地上不放东西」）。
    /// </summary>
    public IReadOnlyList<Parcel> Parcels => _parcels;

    /// <summary>点这一格时说的是哪一个包裹：轮到的那个人自己的；这一格上没有他的，就是这一格上头一个；这一格没有包裹是 <c>null</c>。</summary>
    /// <remarks>一格上能有好几个：两个人的敌人倒在同一格，各留各的。同一个人的倒在同一格，合进他那一个。</remarks>
    public Parcel? ParcelAt(GridCell cell) =>
        _parcels.FirstOrDefault(p => p.Cell == cell && p.Owner == Current) ?? _parcels.FirstOrDefault(p => p.Cell == cell);

    /// <summary>轮到的那个人这时候拿不拿得了这个包裹里的东西：拿得了是 <c>null</c>，拿不了是为什么。只问，不改。</summary>
    /// <remarks>
    /// 先后照表：分出胜负了、不是他的、离得远（站在那一格上或挨着它才够得着，照走路的数法）、那一件占回合的事用掉了。
    /// 交来的包裹不在这一场里（拿空了的也算）是调用方的错，当场抛。
    /// </remarks>
    public ParcelTakeResult? RefusalToTake(Parcel parcel)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        if (!_parcels.Contains(parcel))
        {
            throw new ArgumentException($"{parcel.Cell} 那个包裹不在这一场里，或者已经拿空了", nameof(parcel));
        }

        if (Outcome is not null)
        {
            return ParcelTakeResult.BattleOver;
        }

        if (parcel.Owner != Current)
        {
            return ParcelTakeResult.NotYours;
        }

        if (GridDistance.Between(Current.Cell, parcel.Cell) > 1)
        {
            return ParcelTakeResult.NotBeside;
        }

        return _turn.TurnActionUsed ? ParcelTakeResult.TurnActionUsed : null;
    }

    /// <summary>
    /// 轮到的那个人从他的包裹里拿第 <paramref name="stack"/> 堆，放到他背包里指着的那一处：拿进去了就用掉这一回合那一件占回合的事，
    /// 剩下的行动力减半，记一条（<see cref="BattleEvent.TookFromParcel"/>）；拿空了包裹就没了。行动力用完了这一回合当场结束。
    /// </summary>
    /// <param name="parcel">哪一个包裹，要在这一场里。</param>
    /// <param name="stack">包裹里第几堆，从 0 数。越界是调用方的错，当场抛。</param>
    /// <param name="pointed">指着他背包里的哪一处，落在哪照背包自己那一套（<see cref="Bag.PutAt"/>）。</param>
    /// <returns>拿了整堆、拿了一部分，或者为什么一件都没拿；一件都没拿时什么都不改。</returns>
    /// <remarks>
    /// 拿不了的那几样先判（<see cref="RefusalToTake"/>），再看背包那一处放不放得下：放不下不算做了那一件，下一下换一处照样拿得了。
    /// 拿过之后重置退不回去，理由同用过技能：退回去就把那一件也还回来了，一回合能拿好几次。
    /// </remarks>
    public ParcelTakeResult TakeFromParcel(Parcel parcel, int stack, BagPlace pointed)
    {
        if (RefusalToTake(parcel) is { } refusal)
        {
            return refusal;
        }

        var who = Current;
        var loot = _loot ?? throw new InvalidOperationException("这一场没给背包，却留下了包裹：包裹只在给了背包的那一场里留下");
        var bag = loot.BagOf(who.Character.Id) ?? throw new InvalidOperationException(
            $"{who} 有包裹却没有背包：开打时核过我方每个人都有一个");
        ArgumentOutOfRangeException.ThrowIfNegative(stack);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(stack, parcel.Stacks.Count);
        var moving = parcel.Stacks[stack];
        var result = CargoTaking.Take(parcel.Contents, bag, stack, pointed);
        if (result is CargoTakeResult.Blocked or CargoTakeResult.TooBigForCarry)
        {
            return result == CargoTakeResult.Blocked ? ParcelTakeResult.Blocked : ParcelTakeResult.TooBigForCarry;
        }

        var left = result == CargoTakeResult.PartlyTaken ? parcel.Stacks[stack].Count : 0;

        // 那一件还没用掉，上面已经判过，所以这一下做得成。
        _ = _turn.TryTakeTurnAction();
        _actedThisTurn = true;
        if (parcel.Stacks.Count == 0)
        {
            _parcels.Remove(parcel);
        }

        var taken = new LootStack(loot.Items.Items[moving.ItemId], moving.Stars, moving.Count - left);
        loot.RecordGain(who.Character.Id, taken);
        _log.Add(new BattleEvent.TookFromParcel(who, parcel.Cell, taken));
        EndTurnIfOver();
        return result == CargoTakeResult.PartlyTaken ? ParcelTakeResult.PartlyTaken : ParcelTakeResult.Taken;
    }

    /// <summary>
    /// 轮到的那个人这时候开不开得了背包里的宝箱：这一场给了世界（出征时）、他有背包、还没分出胜负、这一回合那一件占回合的事还没用掉。
    /// 有没有那一把钥匙、开出来的放不放得下问 <see cref="ChestOpening"/>。
    /// </summary>
    public bool CanOpenChest =>
        Outcome is null && !_turn.TurnActionUsed && _loot?.World is not null && _loot.BagOf(Current.Character.Id) is not null;

    /// <summary>
    /// 轮到的那个人开他背包里这一处的那个宝箱（工作区根 desc/经营规则.md 的「背包与仓库」：在战斗区域里，开一次消耗一回合）：
    /// 开成了用掉这一回合那一件占回合的事，剩下的行动力减半，记一条（<see cref="BattleEvent.OpenedChest"/>），行动力用完了这一回合当场结束；
    /// 没开成（不是宝箱、没钥匙、放不下）什么都不改，那一件也还在。
    /// </summary>
    /// <exception cref="InvalidOperationException">这时候开不了（<see cref="CanOpenChest"/>）：那一项点不到，交来是调用方的错。</exception>
    /// <remarks>拿过之后重置退不回去，理由同 <see cref="TakeFromParcel"/>。</remarks>
    public ChestOpenResult OpenChest(BagPlace place)
    {
        if (!CanOpenChest)
        {
            throw new InvalidOperationException($"{Current} 这时候开不了宝箱：这一场没给世界、他没有背包、分出了胜负，或者那一件已经用掉了");
        }

        var who = Current;
        var loot = _loot!;
        var result = ChestOpening.Open(loot.World!, loot.BagOf(who.Character.Id)!, place, loot.Chests, loot.Config);
        if (!result.Opened)
        {
            return result;
        }

        // 那一件还没用掉，上面已经判过，所以这一下做得成。
        _ = _turn.TryTakeTurnAction();
        _actedThisTurn = true;
        List<LootStack> gained = [.. result.Gained.Select(s => new LootStack(loot.Items.Items[s.ItemId], s.Stars, s.Count))];
        foreach (var stack in gained)
        {
            loot.RecordGain(who.Character.Id, stack);
        }

        _log.Add(new BattleEvent.OpenedChest(who, loot.Items.Items[result.Chest!.Id], gained));
        EndTurnIfOver();
        return result;
    }

    /// <summary>照那一间屋的站位开打：第一轮排好顺序，轮到烬。</summary>
    /// <param name="room">
    /// 那一间屋，要用同一份内容里的角色核过。站位带的兵器攻击要是这一份内容里的普通攻击，而且只有我方带得了，对不上就抛。
    /// </param>
    /// <param name="content">讨伐要读的角色、技能与配置。</param>
    /// <param name="roll">
    /// 掷一次骰：给一个 [0, 1) 里的数。命中与暴击都从这里掷：命中那一掷换成 1 到 100 的整数，不大于整数几率就中；
    /// 暴击那一掷照旧比小数，小于几率就暴击。
    /// </param>
    /// <param name="growth">
    /// 每个人练到了哪：上场的人照它定几级与四项属性（<see cref="Combatant.Level"/>、<see cref="Combatant.Attributes"/>），
    /// 没记过的照角色定义上那一份。出征时是世界状态里那一份，讨伐那一间屋不碰存档，给一份空的。
    /// </param>
    /// <param name="loot">
    /// 打死敌人掉的东西进谁的背包（<see cref="BattleLoot"/>）：出征时是世界状态里那几个背包，我方每个人都要有一个；每个角色写的掉落
    /// 要对得上那一份在册的物品，对不上的一次全报、当场抛。讨伐那一间屋没有世界状态，给 <c>null</c>：打死敌人不掉东西，也不掷。
    /// </param>
    public static Battle Start(BattleRoom room, CombatContent content, Func<double> roll, PartyGrowth growth, BattleLoot? loot)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(roll);
        ArgumentNullException.ThrowIfNull(growth);
        if (loot is not null)
        {
            var bagless = room.Positions
                .Where(p => p.Side == CombatSide.Ally && loot.BagOf(p.CharacterId) is null)
                .Select(p => p.CharacterId)
                .Distinct()
                .ToList();
            if (bagless.Count > 0)
            {
                throw new ArgumentException(
                    $"我方的 {string.Join("、", bagless)} 没有背包：打死敌人掉的东西进打死他的那个人的背包，出征时每个人都要给一个",
                    nameof(loot));
            }

            DropEntry.RequireValid(content.Characters.Values, loot.Items);
        }

        var missing = room.Positions.Select(p => p.CharacterId).Where(id => !content.Characters.ContainsKey(id)).Distinct().ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException(
                $"这一间屋的站位指着 {string.Join("、", missing)}，讨伐那份内容里没有：屋子要用同一份内容里的角色核", nameof(room));
        }

        var wrongAttacks = room.Positions.Select(p => p.BasicAttackId switch
        {
            null => null,
            { } id when p.Side != CombatSide.Ally => $"敌人「{p.CharacterId}」带了「{id}」：敌人用角色定义上写的那一个兵器攻击，换不了",
            { } id when !content.IsBasicAttack(id) => $"「{p.CharacterId}」带的「{id}」不是讨伐那份内容里的普通攻击",
            _ => null,
        }).OfType<string>().ToList();
        if (wrongAttacks.Count > 0)
        {
            throw new ArgumentException($"这一间屋的站位带的兵器攻击不对：{string.Join("；", wrongAttacks)}", nameof(room));
        }

        Combatant[] combatants = [.. room.Positions.Select((p, index) => Enter(index, p, content, growth))];
        var empty = combatants.Where(c => c.IsDown).Select(c => c.Character.Id).Distinct().ToList();
        if (empty.Count > 0)
        {
            throw new InvalidDataException(
                $"{string.Join("、", empty)} 的 HP 上限算出来是 0，一上场就倒下：看 {CombatConfig.ContentPath} 的 Panel.HpMax 与他的体质");
        }

        return new Battle(room, content, roll, combatants, loot);
    }

    /// <summary>轮到的那个人此刻能走到哪。</summary>
    public MoveReach Reach()
    {
        var withRemaining = MapOfCurrent(_turn.ActionPoints);
        MovementMap? ifConverted = _turn.BudgetIfConverted is { } budget ? MapOfCurrent(budget) : null;
        return new MoveReach(withRemaining, ifConverted);
    }

    /// <summary>点一格：走得到就沿那一条路走过去，扣掉花的行动力；要把那一件换成再走满一次才走得到的，换了再走。</summary>
    /// <returns>走过的那一条路，不含起点、含终点；走不到、停不下或者已经分出胜负的是 <c>null</c>，人不动、行动力不扣。</returns>
    /// <remarks>走完行动力用完、那一件也用掉了，这一回合当场结束，轮到下一个。</remarks>
    public IReadOnlyList<GridCell>? MoveTo(GridCell cell)
    {
        if (Outcome is not null)
        {
            return null;
        }

        MoveReach reach = Reach();
        if (reach.PathTo(cell) is not { } path || reach.CostTo(cell) is not { } cost)
        {
            return null;
        }

        if (reach.OnlyByConverting.Contains(cell))
        {
            // 换了才走得到的格子只在那一件还没用时才算得出来，所以这一下换得成。
            _ = _turn.TryConvertToMove();
        }

        _turn.Spend(cost);
        Current.Cell = cell;
        EndTurnIfOver();
        return path;
    }

    /// <summary>
    /// 重置：轮到的那个人退回这一回合开始那一格，走掉的行动力还回来；把那一件换成了再走满一次的，那一件也还回来。
    /// 走错了一步时用，用过技能之后就退不回去。
    /// </summary>
    /// <returns>退回去的那一格；重置不了（<see cref="CanResetMove"/> 是 <c>false</c>）是 <c>null</c>，什么都不改。</returns>
    /// <remarks>
    /// 一回合里只有轮到的人在走，别人都站着，所以他离开的那一格一直空着，退得回去。走这几步什么都不触发（借机攻击、陷阱、
    /// 迷雾都还没有），退回去不用撤销别的；那几样落地时，触发了的那一步之前定下来，从那里起才退得回去。
    /// </remarks>
    public GridCell? ResetMove()
    {
        if (!CanResetMove)
        {
            return null;
        }

        Current.Cell = _turnStartCell;
        _turn.Restore(_turnStartState);
        return _turnStartCell;
    }

    /// <summary>
    /// 轮到的那个人这时候放不放得了这个技能，不看对谁放：技能栏上那一格可不可用、AI 挑不挑它，都照这一道。
    /// </summary>
    /// <param name="skill">施放哪个技能，要是他自己会的。</param>
    /// <returns>
    /// 放得了是 <c>null</c>，放不了是为什么。先后照这几样：分出了胜负、占回合的那一件用掉了、这一轮指挥过了、在冷却、MP 不够、
    /// 场上没有它放得出去的人（只判指挥）。放得了不等于对谁都放得出，打谁还要看 <see cref="RefusalFor(SkillDefinition, Combatant)"/>。
    /// </returns>
    public SkillRefusal? RefusalFor(SkillDefinition skill)
    {
        RequireKnown(skill);
        var user = Current;
        var command = skill == _content.Command;

        // 占回合的那一件用掉了排在冷却前面：它拦的是这一回合所有占回合的技能，比哪个技能在冷却更说得清为什么放不了；
        // 这一轮指挥过了也一样，它拦到下一轮，冷却只拦到他下一回合。
        // 没人能指挥现在碰不到：烬在我方阶段第一个动，学生全倒下就输了；额外回合落地之后才会有。
        return skill switch
        {
            _ when Outcome is not null => SkillRefusal.BattleOver,
            { TakesTurn: true } when _turn.TurnActionUsed => SkillRefusal.TurnActionUsed,
            _ when command && TakenOver is not null => SkillRefusal.CommandUsed,
            _ when user.CooldownLeft(skill) > 0 => SkillRefusal.OnCooldown,
            _ when user.Mp < skill.MpCost => SkillRefusal.NotEnoughMp,
            _ when command && !Combatants.Any(c => TargetRefusal(skill, c) is null) => SkillRefusal.NoTarget,
            _ => null,
        };
    }

    /// <summary>轮到的那个人这时候能不能对这个人施放这个技能。</summary>
    /// <param name="skill">施放哪个技能，要是他自己会的。</param>
    /// <param name="target">
    /// 对谁放：指向对面一个人的技能点那个人，对自己施放的技能点他自己，对自己或友方一人放的技能点他自己或自己这一边的人，
    /// 对友方学生一人放的技能点自己这一边的一名学生（不是主角，也不是放的人自己）。
    /// </param>
    /// <returns>
    /// 放得出来是 <c>null</c>，放不出来是为什么：先看不管对谁放都拦的那几样（<see cref="RefusalFor(SkillDefinition)"/>），
    /// 再看对象与施放距离。施放距离照走路的数法，不管中间隔着墙还是人，不限的多远都够得着，这一份不看视野。
    /// </returns>
    public SkillRefusal? RefusalFor(SkillDefinition skill, Combatant target)
    {
        RequireUsable(skill, target);
        return RefusalFor(skill) ?? TargetRefusal(skill, target);
    }

    /// <summary>
    /// 只看对象与施放距离：对象不对、够不着是为什么，对得上是 <c>null</c>。指挥只给这一轮还没轮到的学生：接管的是他这一轮的回合
    /// （工作区根 desc/战斗规则.md 的「玩家操作谁」），轮过的就没有回合可接了。
    /// </summary>
    private SkillRefusal? TargetRefusal(SkillDefinition skill, Combatant target)
    {
        var user = Current;
        return skill switch
        {
            _ when target.IsDown => SkillRefusal.WrongTarget,
            { Target: SkillTarget.Self } when target != user => SkillRefusal.WrongTarget,
            { Target: SkillTarget.Enemy } when target.Side == user.Side => SkillRefusal.WrongTarget,
            { Target: SkillTarget.Ally } when target.Side != user.Side => SkillRefusal.WrongTarget,
            { Target: SkillTarget.Student } when target.Side != user.Side || target.IsProtagonist || target == user
                => SkillRefusal.WrongTarget,
            _ when skill == _content.Command && !_order.Skip(_turnIndex + 1).Contains(target) => SkillRefusal.WrongTarget,
            { Range: { } range } when GridDistance.Between(user.Cell, target.Cell) > range => SkillRefusal.OutOfRange,
            _ => null,
        };
    }

    /// <summary>瞄准时写的数：轮到的那个人用这个技能打这个人一下，命中的几率与打多少。打几下的，每一下都是这一份。</summary>
    /// <returns>这个技能不造成伤害、点的是自己这一边的人或者倒下、死了的人时是 <c>null</c>。够不够得着不在这里判，看 <see cref="RefusalFor(SkillDefinition, Combatant)"/>。</returns>
    public StrikeOdds? Preview(SkillDefinition skill, Combatant target)
    {
        RequireUsable(skill, target);
        return skill.Damage is null || target.Side == Current.Side || target.IsDown ? null : OddsAgainst(target, skill);
    }

    /// <summary>
    /// 瞄准时算的数：轮到的那个人用这个技能给这个人，不暴击时回几点 HP 与 MP、放完他的屏障能挡几点。与真放时一样回到上限为止，
    /// 给自己放的先付 MP 再回，屏障取剩下的与这一次给的里大的那个（<see cref="UseSkill"/>）。头顶只写治疗那一半（<see cref="UI.AimText"/>）。
    /// </summary>
    /// <returns>
    /// 这个技能不治疗也不挂屏障、点的是对面的人或者倒下的人时是 <c>null</c>。够不够得着不在这里判，看 <see cref="RefusalFor(SkillDefinition, Combatant)"/>。
    /// </returns>
    public AidOn? PreviewAid(SkillDefinition skill, Combatant target)
    {
        RequireUsable(skill, target);
        if ((skill.Heal is null && skill.Barrier is null) || target.Side != Current.Side || target.IsDown)
        {
            return null;
        }

        var amounts = AidOddsFor(target, skill).Normal;
        var mpBefore = target == Current ? Math.Max(0, target.Mp - skill.MpCost) : target.Mp;
        var hp = skill.Heal is null ? 0 : Math.Min(amounts.Hp, target.Panel.HpMax - target.Hp);
        var mp = skill.Heal is null ? 0 : Math.Min(amounts.Mp, target.Panel.MpMax - mpBefore);
        var barrier = skill.Barrier is null ? target.Barrier : Math.Max(target.Barrier, amounts.Barrier);
        return new AidOn(target, Critical: false, hp, mp, target.Hp + hp, mpBefore + mp, barrier);
    }

    /// <summary>
    /// 轮到的那个人点这个人施放这个技能，会打到哪几个人，照打的先后：点的那个人在第一个，范围里别的对方照
    /// <see cref="SkillAreas.CellsOf"/> 的先后跟在后面。自己这一边的人与倒下、死了的人不挨打。
    /// </summary>
    /// <returns>放不出来（<see cref="RefusalFor(SkillDefinition, Combatant)"/> 不是 <c>null</c>）或者这个技能不造成伤害，是空表。</returns>
    public IReadOnlyList<Combatant> StruckBy(SkillDefinition skill, Combatant target)
    {
        if (RefusalFor(skill, target) is not null || skill.Damage is null)
        {
            return [];
        }

        // 范围的第一格就是点的那个人站的那一格，上面判过他是站着的对方。
        var user = Current;
        return
        [
            target,
            .. SkillAreas.CellsOf(skill.Area, user.Cell, target.Cell)
                .Skip(1)
                .Select(cell => Combatants.FirstOrDefault(c => c.Cell == cell && c.Side != user.Side && !c.IsDown))
                .OfType<Combatant>(),
        ];
    }

    /// <summary>轮到的那个人对这个人施放这个技能。</summary>
    /// <remarks>
    /// 出手那一下付它写的 MP，打没打中都不退（工作区根 desc/战斗规则.md 的「消耗、兵器与击退」）。
    /// 占回合的技能用掉这一回合那一件占回合的事，剩下的行动力减半；造成伤害的技能打到范围里的每个对方（<see cref="StruckBy"/>），
    /// 一个人打完再打下一个，每人打它写的那么多下，每下先掷命中、命中了再掷暴击、照施放者到他的距离算；给对方挂的状态必中，
    /// 挂在点的那个人身上；给自己挂的状态挂上；治疗与「屏障」给点的那个人，不掷命中，只掷一次暴击（<see cref="AidOdds"/>）。
    /// 打到 HP 为 0 当场判胜负：这个人剩下的那几下不再打，分出了胜负就谁都不再打。放的人挂着「麻痹」的，放完掷一次，
    /// 中了扣 HP，扣倒了这一回合当场结束。放完行动力用完、那一件也用掉了，这一回合当场结束，轮到下一个。放不出来的什么都不改。
    /// 指挥接管点的那名学生这一轮的回合，他获得「受到指挥」（<see cref="TakenOver"/>）；它不算用过技能，用过之后照旧能重置，
    /// 重置也不撤掉它（工作区根 desc/战斗规则.md 的「占回合的事」）。
    /// </remarks>
    public SkillUse UseSkill(SkillDefinition skill, Combatant target)
    {
        if (RefusalFor(skill, target) is { } refusal)
        {
            return SkillUse.Refused(refusal);
        }

        var user = Current;
        var struck = StruckBy(skill, target);
        var command = skill == _content.Command;
        if (!command)
        {
            _actedThisTurn = true;
        }

        if (skill.TakesTurn)
        {
            // 那一件还没用掉，上面已经判过，所以这一下做得成。
            _ = _turn.TryTakeTurnAction();
        }

        // 付得起上面已经判过，所以这一下扣得成。
        user.SpendMp(skill.MpCost);
        user.MarkUsed(skill);
        var strikes = new List<StrikeOn>();
        foreach (var victim in struck)
        {
            for (var hit = 0; hit < skill.Damage!.Hits && !victim.IsDown && Outcome is null; hit++)
            {
                strikes.Add(Resolve(victim, skill));
            }
        }

        // 给对方挂的状态必中，不掷骰：现在挂得了的只有「标记」，它没有抗性（工作区根 desc/各类公式计算.md 的「施加状态」）。
        if (skill.TargetStatus is { } applied)
        {
            target.Apply(applied, _content.Config.Statuses.MaxLayers[applied.StatusId]);
            _log.Add(new BattleEvent.StatusApplied(user, skill, target, applied.StatusId, applied.Layers, applied.Turns));
        }

        // 给自己挂的只有一层、到自己下一回合为止的那一种（「格挡」），所以没有回合数。
        if (skill.SelfStatusId is { } status)
        {
            user.AddStatus(status);
            _log.Add(new BattleEvent.StatusApplied(user, skill, user, status, Layers: 1, Turns: null));
        }

        // 指挥做的只有接管：内容载入时核过它别的效果一样都没有。「受到指挥」不按回合数算，他这一回合结束时解除（EndTurn）。
        if (command)
        {
            TakenOver = target;
            target.AddStatus(CombatStatusIds.Commanded);
            _log.Add(new BattleEvent.StatusApplied(user, skill, target, CombatStatusIds.Commanded, Layers: 1, Turns: null));
        }

        AidOn? aid = skill.Heal is null && skill.Barrier is null ? null : Aid(target, skill);

        // 挂着「麻痹」的放完一个技能掷一次，中了扣 HP；普通攻击与防御也是技能（工作区根 desc/状态.md）。放出去的那一下照旧算数。
        if (Outcome is null && !user.IsDown && user.StackOf(CombatStatusIds.Paralysis) is not null
            && Roll() < _content.Config.Statuses.ParalysisChance)
        {
            DrainNow(user, CombatStatusIds.Paralysis);
        }

        if (user.IsDown)
        {
            EndTurn();
        }
        else
        {
            EndTurnIfOver();
        }

        return new SkillUse(null, strikes, aid);
    }

    /// <summary>轮到的那个人这时候撤不撤得了离：撤得了是 <c>null</c>，撤不了是为什么。只问，不改。</summary>
    /// <remarks>先后照表：分出胜负了、没有入口、不是主角、不在入口那一格、那一件占回合的事已经用掉了。</remarks>
    public WithdrawRefusal? RefusalToWithdraw()
    {
        if (Outcome is not null)
        {
            return WithdrawRefusal.BattleOver;
        }

        if (Room.Entrance is not { } entrance)
        {
            return WithdrawRefusal.NoEntrance;
        }

        if (!Current.IsProtagonist)
        {
            return WithdrawRefusal.NotProtagonist;
        }

        if (Current.Cell != entrance)
        {
            return WithdrawRefusal.NotOnEntrance;
        }

        return _turn.TurnActionUsed ? WithdrawRefusal.TurnActionUsed : null;
    }

    /// <summary>
    /// 主角在入口那一格撤离：用掉这一回合那一件占回合的事，全队一起出去，这一场就此收场。要清的目标都清掉了是委托完成，
    /// 没清完是撤出关卡。撤离打不断，敌人不追。
    /// </summary>
    /// <returns>撤成了是 <c>null</c>；撤不了是为什么，什么都不改。</returns>
    public WithdrawRefusal? Withdraw()
    {
        if (RefusalToWithdraw() is { } refusal)
        {
            return refusal;
        }

        // 那一件还没用掉，上面已经判过，所以这一下做得成。
        _ = _turn.TryTakeTurnAction();
        Outcome = TargetsLeft == 0 ? BattleOutcome.Completed : BattleOutcome.Retreated;
        return null;
    }

    /// <summary>
    /// 结束这一回合，剩下的行动力作废：他身上的「中毒」先扣一下（<see cref="CombatStatusIds.DrainAtTurnEnd"/>），
    /// 再是按回合数算的状态各减 1（<see cref="Combatant"/>），到期解除的记一条；轮到下一个，这一轮的人都过完了就开始下一轮。
    /// 扣倒了他就不再减，扣倒的是烬或最后一名学生当场分出胜负。分出胜负之后什么都不做。
    /// </summary>
    public void EndTurn()
    {
        if (Outcome is not null)
        {
            return;
        }

        // 他这一回合里已经倒下（放完技能被麻痹电倒），回合结束那几样都不算，直接轮下一个。
        var holder = Current;
        if (!holder.IsDown)
        {
            DrainAll(holder, CombatStatusIds.DrainAtTurnEnd);
        }

        if (Outcome is not null)
        {
            return;
        }

        if (!holder.IsDown)
        {
            foreach (var expired in holder.EndOwnTurn())
            {
                _log.Add(new BattleEvent.StatusRemoved(holder, expired));
            }

            // 受到指挥到他这一回合结束为止（工作区根 desc/状态.md）；他这一回合里倒下的，倒下那一下已经解除了（Downed）。
            if (holder.RemoveStatus(CombatStatusIds.Commanded))
            {
                _log.Add(new BattleEvent.StatusRemoved(holder, CombatStatusIds.Commanded));
            }
        }

        NextTurn();
    }

    /// <summary>轮到的那个人拿着这么多行动力能走到哪：谁挡路照此刻谁站在哪算，死了的敌人不挡。</summary>
    internal MovementMap MapOfCurrent(int budget)
    {
        var standing = Combatants.Where(c => c.OccupiesCell).ToDictionary(c => c.Cell, c => c.Side);
        return MovementMap.Compute(Room, standing, Current.Cell, Current.Side, budget, _content.Config.Movement);
    }

    /// <summary>
    /// 照站位上场：面板照属性算一次，会的技能从内容里取：兵器攻击（站位带了这一趟的那一个就用它，没带就用角色定义上写的），
    /// 再是别的（<see cref="CombatContent.OtherSkillsOf"/>：我方先是必备的那几个，敌人只有角色定义上写的）。
    /// 内容核过这几个都在册，开打时核过带的那一个是普通攻击。几级与四项属性照他练到的那一份（<see cref="PartyGrowth.Of"/>）：
    /// 分进去的点算进属性，面板照它算。
    /// </summary>
    private static Combatant Enter(int index, StartingPosition position, CombatContent content, PartyGrowth growth)
    {
        var character = content.Characters[position.CharacterId];
        var others = content.OtherSkillsOf(character, position.Side);
        var grown = growth.Of(character);
        var attributes = grown.AttributesOn(character);
        var combatant = new Combatant(
            index: index,
            character: character,
            level: grown.Level,
            attributes: attributes,
            side: position.Side,
            cell: position.Cell,
            panel: content.PanelOf(attributes),
            basicAttack: position.BasicAttackId is { } carried ? content.Skills[carried] : content.BasicAttackOf(character),
            others: others,
            defend: others.Contains(content.Defend) ? content.Defend : null,
            isTarget: position.Target);

        // 开打时挂着的：屋子核过只有按层数记的那几个，内容核过它们都写了最多叠几层。
        foreach (var status in position.Statuses ?? [])
        {
            combatant.Apply(status, content.Config.Statuses.MaxLayers[status.StatusId]);
        }

        return combatant;
    }

    /// <summary>放的是轮到的那个人会的技能、对的是这一场里的人；不是就是调用方的错，当场抛。</summary>
    private void RequireUsable(SkillDefinition skill, Combatant target)
    {
        RequireKnown(skill);
        ArgumentNullException.ThrowIfNull(target);
        if (!Combatants.Contains(target))
        {
            throw new ArgumentException($"{target} 不在这一场里", nameof(target));
        }
    }

    /// <summary>放的是轮到的那个人会的技能；不是就是调用方的错，当场抛。</summary>
    private void RequireKnown(SkillDefinition skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (!Current.Skills.Contains(skill))
        {
            throw new ArgumentException($"{Current} 不会「{skill.Id}」：只能施放他自己会的技能", nameof(skill));
        }
    }

    /// <summary>两边都用此刻的面板：身上的状态改过的那几项（「标记」降的闪避率）算进去，瞄准时写的与真打时用的是同一份。</summary>
    private StrikeOdds OddsAgainst(Combatant target, SkillDefinition skill) => StrikeOdds.Compute(
        attacker: Current.PanelNow(_content.Config.Statuses.StackRatio),
        attackerAttributes: Current.Attributes,
        defender: target.PanelNow(_content.Config.Statuses.StackRatio),
        defenderAttributes: target.Attributes,
        defenderBlocking: target.Statuses.Contains(CombatStatusIds.Block),
        skill: skill,
        distance: GridDistance.Between(Current.Cell, target.Cell),
        config: _content.Config);

    /// <summary>
    /// 真打一下：先掷命中，掷出 1 到 100 的整数，不大于瞄准时写的整数几率就中（工作区根 desc/各类公式计算.md 的「命中」）；
    /// 命中了再掷暴击，未命中不掷暴击。打多少取瞄准时那一份算出来的数，他身上的「屏障」先挡，挡不下的才扣 HP；
    /// 这一下记进日志，屏障这一下挡完了记一条解除，打到 HP 为 0 再记一条倒下，当场判胜负。
    /// </summary>
    /// <remarks>
    /// 必定命中的几率是 100，掷出几都中，所以照样掷：掷骰的次数与先后不因为它变。真实伤害屏障不挡：desc/状态.md 写屏障挡的是
    /// 物理与魔法伤害，真实伤害写多少扣多少（desc/各类公式计算.md 的「穿透伤害与真实伤害」）；穿透伤害也是物理、魔法的一种，照挡。
    /// </remarks>
    private StrikeOn Resolve(Combatant target, SkillDefinition skill)
    {
        StrikeOdds odds = OddsAgainst(target, skill);
        var roll = RollPercent();
        if (roll > odds.HitPercent)
        {
            var missed = new Strike(Hit: false, Critical: false, Damage: 0);
            _log.Add(new BattleEvent.Struck(Current, skill, target, odds.HitPercent, roll, missed));
            return new StrikeOn(target, missed, target.Hp, target.Barrier);
        }

        var critical = Roll() < odds.CriticalChance;
        var damage = critical ? odds.CriticalDamage : odds.Damage;
        var absorbed = target.TakeDamage(damage, barrierAbsorbs: skill.Damage!.Kind != DamageKind.True);
        var strike = new Strike(Hit: true, Critical: critical, Damage: damage, Absorbed: absorbed);
        _log.Add(new BattleEvent.Struck(Current, skill, target, odds.HitPercent, roll, strike));
        if (absorbed > 0 && target.Barrier == 0)
        {
            _log.Add(new BattleEvent.StatusRemoved(target, CombatStatusIds.Barrier));
        }

        if (target.IsDown)
        {
            Downed(target);
            RecordKill(target);
            JudgeOutcome();
        }

        return new StrikeOn(target, strike, target.Hp, target.Barrier);
    }

    /// <summary>
    /// 他倒下了：记一条倒下。他这一轮受到指挥的，指挥跟着解除，再记一条：他轮不到这一轮的回合了，那一回合也就没人接管
    /// （工作区根 desc/状态.md 的「受到指挥」）。胜负由调用方接着判。
    /// </summary>
    private void Downed(Combatant who)
    {
        _log.Add(new BattleEvent.Downed(who));
        if (who.RemoveStatus(CombatStatusIds.Commanded))
        {
            _log.Add(new BattleEvent.StatusRemoved(who, CombatStatusIds.Commanded));
        }
    }

    /// <summary>
    /// 打倒了一个人：是我方打死的敌人就记一次击杀，照两边此刻的等级算出击杀经验，再照他的掉落掷（<see cref="DropLoot"/>）。
    /// 打死算谁的照工作区根 desc/战斗规则.md 的「东西归谁」：现在只有直接打死那一种，算放出那一下的人；被敌人打死的什么都不给。
    /// </summary>
    private void RecordKill(Combatant victim)
    {
        if (victim.Side != CombatSide.Enemy || Current.Side != CombatSide.Ally)
        {
            return;
        }

        var experience = ExpeditionExperience.OfKill(Current.Level, victim.Level, victim.Character.BaseExperience, _content.Config.Growth);
        _kills.Add(new Kill(Current.Character.Id, victim.Character.Id, experience));
        DropLoot(victim);
    }

    /// <summary>
    /// 轮到的那个人打死了这个敌人：照敌人角色定义上的掉落一条一条掷，掷出的数小于那一条的几率就掉；掉的是会变异的，再掷一次变不变异
    /// （<see cref="LootConfig.Gained"/>）。掉的进打死他的那个人的背包，放不下的装进包裹，留在敌人倒下那一格（<see cref="Parcel"/>）；
    /// 掉了东西就记一条（<see cref="BattleEvent.Looted"/>）。讨伐那一间屋不掉，也不掷。
    /// </summary>
    /// <remarks>
    /// 星数照那一条写的，不掷。一条要整份放得下才进背包（<see cref="Bag.TryAdd"/>），放不下的那一条整份进包裹，不拆开。
    /// 同一个人的敌人倒在同一格，合进他那一个包裹。怎么搭在设计仓 design/战利品系统.md。
    /// </remarks>
    private void DropLoot(Combatant victim)
    {
        if (_loot is null)
        {
            return;
        }

        var killer = Current;
        var bag = _loot.BagOf(killer.Character.Id) ?? throw new InvalidOperationException(
            $"{killer} 打死了 {victim}，却没有背包：开打时核过我方每个人都有一个");
        var gained = new List<LootStack>();
        var left = new List<LootStack>();
        foreach (var drop in victim.Character.Drops)
        {
            if (Roll() >= drop.Chance)
            {
                continue;
            }

            var itemId = _loot.Config.Gained(drop.ItemId, _loot.Items, Roll);
            var stack = new LootStack(_loot.Items.Items[itemId], drop.Stars, drop.Count);
            if (bag.TryAdd(itemId, drop.Stars, drop.Count))
            {
                gained.Add(stack);
                _loot.RecordGain(killer.Character.Id, stack);
            }
            else
            {
                ParcelFor(victim.Cell, killer).Contents.Deliver(itemId, drop.Stars, drop.Count, _loot.Items);
                left.Add(stack);
            }
        }

        if (gained.Count > 0 || left.Count > 0)
        {
            _log.Add(new BattleEvent.Looted(killer, victim, gained, left));
        }
    }

    /// <summary>这一格上这个人的那个包裹：已经有就是那一个，没有就留一个新的。</summary>
    private Parcel ParcelFor(GridCell cell, Combatant owner)
    {
        if (_parcels.FirstOrDefault(p => p.Cell == cell && p.Owner == owner) is { } parcel)
        {
            return parcel;
        }

        var made = new Parcel(cell, owner);
        _parcels.Add(made);
        return made;
    }

    /// <summary>
    /// 给点的那个人治疗、挂「屏障」：不掷命中，掷一次暴击，两样都有的同一掷。回到上限为止；屏障取剩下的与这一次给的里大的那个。
    /// 治疗与屏障各记一条日志。
    /// </summary>
    private AidOn Aid(Combatant target, SkillDefinition skill)
    {
        var odds = AidOddsFor(target, skill);
        var critical = Roll() < odds.CriticalChance;
        var amounts = critical ? odds.Critical : odds.Normal;
        var (hp, mp) = (0, 0);
        if (skill.Heal is not null)
        {
            (hp, mp) = target.Heal(amounts.Hp, amounts.Mp);
            _log.Add(new BattleEvent.Healed(Current, skill, target, critical, hp, mp));
        }

        if (skill.Barrier is not null)
        {
            target.RaiseBarrier(amounts.Barrier);
            _log.Add(new BattleEvent.BarrierRaised(Current, skill, target, critical, target.Barrier));
        }

        return new AidOn(target, critical, hp, mp, target.Hp, target.Mp, target.Barrier);
    }

    /// <summary>两边都用此刻的面板，理由同 <see cref="OddsAgainst"/>：瞄准时写的与真放时用的是同一份。</summary>
    private AidOdds AidOddsFor(Combatant target, SkillDefinition skill)
    {
        var ratio = _content.Config.Statuses.StackRatio;
        return AidOdds.Compute(Current.PanelNow(ratio), Current.Attributes, target.PanelNow(ratio), skill);
    }

    /// <summary>
    /// 照工作区根 desc/战斗规则.md 的「失败判定」：烬倒下或学生全部倒下是失败。没有要清的目标的那种讨伐，敌人全部死亡是胜利；
    /// 有目标的不在这里收场，清完了也要走回入口撤离（<see cref="Withdraw"/>）。
    /// </summary>
    private void JudgeOutcome()
    {
        var students = Combatants.Where(c => c.Side == CombatSide.Ally && !c.IsProtagonist);
        if (Combatants.Any(c => c.IsProtagonist && c.IsDown) || students.All(c => c.IsDown))
        {
            Outcome = BattleOutcome.Defeat;
        }
        else if (!HasObjective && Combatants.Where(c => c.Side == CombatSide.Enemy).All(c => c.IsDown))
        {
            Outcome = BattleOutcome.Victory;
        }
    }

    /// <summary>掷一次骰。给的数不在 [0, 1) 里就是随机源接错了，那样会悄悄变成总打不中或总打得中，所以当场抛。</summary>
    private double Roll()
    {
        var value = _roll();
        return value is >= 0 and < 1
            ? value
            : throw new InvalidOperationException($"随机源要给 [0, 1) 里的数，给的是 {value}");
    }

    /// <summary>掷一次命中：随机源给的那个数换成 1 到 100 的整数，每一个数一样可能。</summary>
    /// <remarks>
    /// 乘 100 先抹掉浮点的尾巴再取整（<see cref="CombatRounding"/>）：0.29 乘出来是 28.999999999999996，不抹的话掷出的是 29 而不是 30，
    /// 日志里写的数就与随机源给的对不上。抹的时候离 1 只差一丝的那几个数会抹成 100、取整成 101，所以封顶在 100。
    /// </remarks>
    private int RollPercent() =>
        Math.Min(StrikeOdds.PercentScale, CombatRounding.Floor(Roll() * StrikeOdds.PercentScale) + 1);

    private void EndTurnIfOver()
    {
        if (_turn.IsOver)
        {
            EndTurn();
        }
    }

    /// <summary>一轮开始：记一条第几轮，按此刻的敏捷给站着的人排一次出手顺序，轮到第一个；上一轮的接管清掉。</summary>
    [MemberNotNull(nameof(_order), nameof(_turn))]
    private void StartRound()
    {
        Round++;
        _log.Add(new BattleEvent.RoundStarted(Round));
        TakenOver = null;
        _order = OrderOf([.. Combatants.Where(c => !c.IsDown)]);
        if (_order.Count == 0)
        {
            throw new InvalidOperationException("一个站着的人都没有，胜负却没判出来");
        }

        _turnIndex = 0;
        BeginTurn();
        if (Outcome is null && Current.IsDown)
        {
            NextTurn();
        }
    }

    /// <summary>
    /// 轮到这一轮里下一个站着的人；这一轮的人都过完了就开始下一轮。回合开始时让掉血那几种扣倒的，他这一回合跳过，
    /// 接着轮下一个，直到有人站着开始他的回合，或者分出了胜负。
    /// </summary>
    /// <remarks>停得下来：每跳过一个就是又倒下了一个人，倒下的是烬或最后一名学生就分出胜负。</remarks>
    private void NextTurn()
    {
        while (true)
        {
            do
            {
                _turnIndex++;
            }
            while (_turnIndex < _order.Count && _order[_turnIndex].IsDown);

            if (_turnIndex >= _order.Count)
            {
                StartRound();
                return;
            }

            BeginTurn();
            if (Outcome is not null || !Current.IsDown)
            {
                return;
            }
        }
    }

    /// <summary>
    /// 轮到的那个人的回合开始：行动力回满，上一回合没用完的不留；他挂的「格挡」解除；灼烧、流血照挂上的先后各扣一下
    /// （<see cref="CombatStatusIds.DrainAtTurnStart"/>）；还站着就自然恢复。解除了「格挡」记一条，每扣一下记一条，
    /// 回了 HP 或 MP 再记一条，两项都没回不记。扣倒了就不再往下扣、不再回，这一回合由 <see cref="NextTurn"/> 跳过。
    /// </summary>
    [MemberNotNull(nameof(_turn))]
    private void BeginTurn()
    {
        _turn = new Turn(Current.FullActionPoints);
        _turnStartCell = Current.Cell;
        _turnStartState = _turn.State;
        _actedThisTurn = false;
        var current = Current;
        if (current.BeginOwnTurn())
        {
            _log.Add(new BattleEvent.StatusRemoved(current, CombatStatusIds.Block));
        }

        DrainAll(current, CombatStatusIds.DrainAtTurnStart);
        if (current.IsDown)
        {
            return;
        }

        var (hp, mp) = current.Regenerate();
        if (hp > 0 || mp > 0)
        {
            _log.Add(new BattleEvent.Regenerated(current, hp, mp));
        }
    }

    /// <summary>他身上属于这一拨的掉血那几种，照挂上的先后各生效一下（<see cref="DrainNow"/>）；扣倒了后面的不再扣。</summary>
    private void DrainAll(Combatant holder, IReadOnlySet<string> which)
    {
        foreach (var statusId in holder.AppliedInOrder.Where(which.Contains).ToList())
        {
            DrainNow(holder, statusId);
            if (holder.IsDown)
            {
                return;
            }
        }
    }

    /// <summary>
    /// 掉血的那一种在他身上生效一下：扣了几点记一条（<see cref="BattleEvent.StatusDrained"/>）；扣到 0 再记一条倒下，当场判胜负。
    /// 不算谁的击杀，也不掉东西：现在挂上它的只有开打时配的那几条，没有施加的人；desc 写的是算施加的人，跟挂它们的技能一起做（设计仓台账 GP-18）。
    /// </summary>
    private void DrainNow(Combatant holder, string statusId)
    {
        var layers = holder.StackOf(statusId)?.Layers ?? 0;
        var (hp, mp) = holder.Drain(statusId, _content.Config.Statuses.StackRatio);
        if (hp == 0 && mp == 0)
        {
            return;
        }

        _log.Add(new BattleEvent.StatusDrained(holder, statusId, layers, hp, mp, holder.Hp, holder.Mp));
        if (holder.IsDown)
        {
            Downed(holder);
            JudgeOutcome();
        }
    }

    /// <summary>我方烬第一个、学生按敏捷从高到低，敌方按敏捷从高到低；敏捷一样时按站位在场景里的先后。</summary>
    private static IReadOnlyList<Combatant> OrderOf(IReadOnlyList<Combatant> combatants) =>
    [
        .. combatants
            .Where(c => c.Side == CombatSide.Ally)
            .OrderByDescending(c => c.IsProtagonist)
            .ThenByDescending(c => c.Agility)
            .ThenBy(c => c.Index),
        .. combatants
            .Where(c => c.Side == CombatSide.Enemy)
            .OrderByDescending(c => c.Agility)
            .ThenBy(c => c.Index),
    ];
}
