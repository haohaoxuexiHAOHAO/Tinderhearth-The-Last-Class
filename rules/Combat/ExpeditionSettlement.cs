using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一趟结算时扣了一个人几点精力。</summary>
/// <param name="CharacterId">扣的是谁。</param>
/// <param name="Points">扣了几点。</param>
public sealed record SpentEnergy(string CharacterId, int Points);

/// <summary>一趟出征的账：这一趟成了哪一种、付了什么、冒险评级怎么变。只给结算那一屏读。</summary>
/// <remarks>
/// 记的是这一趟变了多少，不是那几样东西的第二个家：时刻、精力与冒险评级结算时已经改在世界里（设计仓 design/任务系统.md 的
/// 「一趟出征的账：这一趟变了什么，只活到那一屏关掉」一节）。报酬与经验还没有：报酬归设计仓台账 GP-178，经验归设计仓台账 GP-30。
/// </remarks>
/// <param name="Commission">这一趟去的那一条。</param>
/// <param name="Outcome">成了哪一种：委托完成、撤出关卡或失败。</param>
/// <param name="Hours">用掉了几小时。</param>
/// <param name="BackAt">几点回来：结算时时刻已经往后推到这里。</param>
/// <param name="Energy">去了的每个人各扣了几点精力，照准备页上的先后，主角在第一个。</param>
/// <param name="RatingBefore">结算之前的冒险评级。</param>
/// <param name="RatingAfter">结算之后的冒险评级。</param>
/// <param name="DepositCopper">出发时付的押金，以铜币计；无门槛那一条是 0。只记在账上，真扣、真退归设计仓台账 GP-178。</param>
public sealed record ExpeditionLedger(
    PostedCommission Commission,
    BattleOutcome Outcome,
    int Hours,
    ClockTime BackAt,
    IReadOnlyList<SpentEnergy> Energy,
    AdventureRating RatingBefore,
    AdventureRating RatingAfter,
    int DepositCopper)
{
    /// <summary>那一条完成了没有：委托完成是完成，撤出关卡与失败都作废。</summary>
    public bool CommissionCompleted => Outcome == BattleOutcome.Completed;

    /// <summary>押金退没退：完成了与报酬一起退回，撤出关卡与失败不退。没付过押金的没有要退的。</summary>
    public bool DepositRefunded => CommissionCompleted && DepositCopper > 0;

    /// <summary>冒险评级涨了几点，掉了是负数。在最低那一档失败扣不下去，是 0。</summary>
    public int RatingChange => RatingAfter.Points - RatingBefore.Points;
}

/// <summary>一趟出征的结算：一次扣掉时间与去了的人的精力，冒险评级照难度涨或掉，手上那一趟拿掉，交回这一趟的账。</summary>
/// <remarks>
/// 三种收场都照「类型 × 难度」那张表扣时间与精力：这一趟的时间已经花出去了。委托、冒险评级与押金那三样照收场分，那张表在
/// 设计仓 design/任务系统.md 的「达成、撤离与失败是三件事」一节。那一条出发时已经离开委托板，完成与作废都不回到板上。
/// 先核再改：哪一样对不上就抛，世界一点不动。
/// </remarks>
public static class ExpeditionSettlement
{
    /// <summary>结算手上那一趟。</summary>
    /// <param name="world">现在的世界，手上有出发了的那一趟。</param>
    /// <param name="outcome">那一场怎么收场：委托完成、撤出关卡或失败。</param>
    /// <param name="content">委托模板与配置：时间、精力与冒险评级涨掉几点照它查。</param>
    /// <param name="characters">角色定义：每个人的精力上限从他的体质算。</param>
    /// <param name="energy">精力那一份配置。</param>
    public static ExpeditionLedger Settle(
        WorldState world,
        BattleOutcome outcome,
        CommissionContent content,
        IReadOnlyDictionary<string, CharacterDefinition> characters,
        EnergyConfig energy)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(energy);

        var trip = world.Expedition ?? throw new InvalidOperationException("手上没有出发了的那一趟，结算不了");
        if (outcome is not (BattleOutcome.Completed or BattleOutcome.Retreated or BattleOutcome.Defeat))
        {
            throw new ArgumentOutOfRangeException(
                nameof(outcome), outcome, "一趟出征只收成委托完成、撤出关卡或失败；胜利是打一场仗那一间屋的收场");
        }

        var template = CommissionBoard.TemplateOf(trip.Commission, content);
        var cost = content.CostOf(template);
        var difficulty = content.DifficultyOf(template);
        List<CharacterDefinition> party =
        [
            .. trip.Party.Select(id => characters.TryGetValue(id, out var character)
                ? character
                : throw new InvalidOperationException($"这一趟带去的「{id}」没有角色定义")),
        ];

        // 出发时核过每个人付得起，这一趟里时钟停着、精力不会变；这里再核一次，免得扣到一半抛出来，世界停在半趟结算的样子。
        var lacking = party.Where(c => world.EnergyLeftOf(c, energy) < cost.Energy).Select(c => c.Id).ToList();
        if (lacking.Count > 0)
        {
            throw new InvalidOperationException(
                $"这一趟每人要扣 {cost.Energy} 点精力，{string.Join("、", lacking)} 剩下的不够 —— 出发时核过，这一趟里不该变");
        }

        var before = world.Rating;
        var after = outcome == BattleOutcome.Completed ? before.Plus(difficulty.RatingGain) : before.Minus(difficulty.RatingLoss);

        world.AdvanceHours(cost.Hours);
        foreach (var member in party)
        {
            world.SpendEnergy(member, cost.Energy, energy);
        }

        world.SetRating(after);
        world.FinishExpedition();
        return new ExpeditionLedger(
            trip.Commission,
            outcome,
            cost.Hours,
            world.Time,
            [.. party.Select(c => new SpentEnergy(c.Id, cost.Energy))],
            before,
            after,
            content.DepositOf(template));
    }
}
