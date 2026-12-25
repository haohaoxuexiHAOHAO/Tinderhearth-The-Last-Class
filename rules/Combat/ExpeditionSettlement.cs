using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一趟结算时扣了一个人几点精力。</summary>
/// <param name="CharacterId">扣的是谁。</param>
/// <param name="Points">扣了几点。</param>
public sealed record SpentEnergy(string CharacterId, int Points);

/// <summary>一趟出征的账：这一趟成了哪一种、付了什么、拿到多少报酬与经验、押金退没退、冒险评级怎么变。只给结算那一屏读。</summary>
/// <remarks>
/// 记的是这一趟变了多少，不是那几样东西的第二个家：时刻、精力、冒险评级、钱包与每个人练到了哪结算时已经改在世界里
/// （设计仓 design/任务系统.md 的「一趟的账」一节）。拿到的东西在各人的背包里，这里只记这一趟拿到了什么、学生交了哪一件，
/// 交的那一件结算时已经送进家旁边的货物箱（<see cref="ExpeditionHandover"/>）。
/// </remarks>
/// <param name="Commission">这一趟去的那一条。</param>
/// <param name="Outcome">成了哪一种：委托完成、撤出关卡或失败。</param>
/// <param name="Hours">用掉了几小时。</param>
/// <param name="BackAt">几点回来：结算时时刻已经往后推到这里。</param>
/// <param name="Energy">去了的每个人各扣了几点精力，照准备页上的先后，主角在第一个。</param>
/// <param name="RatingBefore">结算之前的冒险评级。</param>
/// <param name="RatingAfter">结算之后的冒险评级。</param>
/// <param name="DepositCopper">出发那一刻付的押金，以铜计；无门槛那一条是 0。</param>
/// <param name="RewardCopper">结算给主角的报酬，以铜计：委托完成时是那一条模板上写的，撤出关卡与失败是 0。</param>
/// <param name="Experience">去了的每个人拿了多少经验、升到几级，照 <paramref name="Energy"/> 的先后（<see cref="ExpeditionExperience"/>）。</param>
/// <param name="HomeExperience">名册里没出战的学生补了多少、升到几级，照名册的先后。</param>
/// <param name="Loot">去了的每个人这一趟拿到了什么、交到货物箱的是什么，照 <paramref name="Energy"/> 的先后（<see cref="ExpeditionHandover"/>）。</param>
public sealed record ExpeditionLedger(
    PostedCommission Commission,
    BattleOutcome Outcome,
    int Hours,
    ClockTime BackAt,
    IReadOnlyList<SpentEnergy> Energy,
    AdventureRating RatingBefore,
    AdventureRating RatingAfter,
    int DepositCopper,
    int RewardCopper,
    IReadOnlyList<GainedExperience> Experience,
    IReadOnlyList<GainedExperience> HomeExperience,
    IReadOnlyList<TripLoot> Loot)
{
    /// <summary>那一条完成了没有：委托完成是完成，撤出关卡与失败都作废。</summary>
    public bool CommissionCompleted => Outcome == BattleOutcome.Completed;

    /// <summary>押金退没退：完成了与报酬一起退回，撤出关卡与失败不退。没付过押金的没有要退的。</summary>
    public bool DepositRefunded => CommissionCompleted && DepositCopper > 0;

    /// <summary>冒险评级涨了几点，掉了是负数。在最低那一档失败扣不下去，是 0。</summary>
    public int RatingChange => RatingAfter.Points - RatingBefore.Points;
}

/// <summary>
/// 一趟出征的结算：一次扣掉时间与去了的人的精力，冒险评级照难度涨或掉，委托完成时押金与报酬一起进主角的钱包、
/// 每个学生从这一趟拿到的里交一件到家旁边的货物箱，每个人拿到这一趟的经验、够了就升级，手上那一趟拿掉，交回这一趟的账。
/// </summary>
/// <remarks>
/// 三种收场都照「类型 × 难度」那张表扣时间与精力：这一趟的时间已经花出去了。委托、冒险评级与押金那三样照收场分，那张表在
/// 设计仓 design/任务系统.md 的「三种收场」一节：撤出关卡与失败不退押金、没有报酬。经验怎么分在 <see cref="ExpeditionExperience"/>：
/// 撤出关卡与失败没有委托经验，击杀经验照样给。那一条出发时已经离开委托板，完成与作废都不回到板上。
/// 先核再改：哪一样对不上就抛，世界一点不动。
/// </remarks>
public static class ExpeditionSettlement
{
    /// <summary>结算手上那一趟。</summary>
    /// <param name="world">现在的世界，手上有出发了的那一趟。</param>
    /// <param name="outcome">那一场怎么收场：委托完成、撤出关卡或失败。</param>
    /// <param name="kills">那一场里我方打死的敌人（<see cref="Battle.Kills"/>）：打死的人都要在这一趟里。</param>
    /// <param name="content">委托模板与配置：时间、精力、冒险评级涨掉几点、报酬与委托经验照它查。</param>
    /// <param name="combat">讨伐要读的角色与配置：每个人的精力上限从他的体质算，升级照它的 growth 那一份。</param>
    /// <param name="students">名册里的学生：没出战的照这一趟补经验。</param>
    /// <param name="energy">精力那一份配置。</param>
    /// <param name="gains">
    /// 那一场里每个人拿到了什么（<see cref="BattleLoot.Gains"/>）。委托完成时每个学生从他那一份里交到家旁边的货物箱，
    /// 结算那一屏照它写；拿到东西的人都要在这一趟里。不给是谁都没拿到东西：那一场没给背包。
    /// </param>
    public static ExpeditionLedger Settle(
        WorldState world,
        BattleOutcome outcome,
        IReadOnlyList<Kill> kills,
        CommissionContent content,
        CombatContent combat,
        IReadOnlyList<CharacterDefinition> students,
        EnergyConfig energy,
        IReadOnlyDictionary<string, IReadOnlyList<LootStack>>? gains = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(kills);
        gains ??= new Dictionary<string, IReadOnlyList<LootStack>>();
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(energy);
        var characters = combat.Characters;
        var growth = combat.Config.Growth;

        var trip = world.Expedition ?? throw new InvalidOperationException("手上没有出发了的那一趟，结算不了");
        if (outcome is not (BattleOutcome.Completed or BattleOutcome.Retreated or BattleOutcome.Defeat))
        {
            throw new ArgumentOutOfRangeException(
                nameof(outcome), outcome, "一趟出征只收成委托完成、撤出关卡或失败；胜利是讨伐那一间屋的收场");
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

        var completed = outcome == BattleOutcome.Completed;
        var before = world.Rating;
        var after = completed ? before.Plus(difficulty.RatingGain) : before.Minus(difficulty.RatingLoss);
        var reward = completed ? template.RewardCopper : 0;
        var payout = completed ? checked(trip.DepositCopper + reward) : 0;

        // 进账那一下先算一遍：钱包装不下这么多时在扣时间与精力之前就抛，世界一点不动。
        _ = checked(world.Wallet.Copper + payout);

        // 经验也先算好每个人拿完之后的样子：打死敌人的人不在这一趟里、加出来溢出，都在动世界之前抛。
        var shares = ExpeditionExperience.Split(completed, difficulty.Experience, party, kills, students, growth);
        var studentsById = students.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var partyGains = Preview(shares.Party, id => party.First(c => c.Id == id));
        var homeGains = Preview(shares.Home, id => studentsById[id]);

        // 拿到的东西：拿到东西的人都要在这一趟里。委托完成时每个学生交哪几件也先挑好，挑的时候核过都还在他背包里。
        var strangers = gains.Keys.Where(id => party.All(c => c.Id != id)).Order(StringComparer.Ordinal).ToList();
        if (strangers.Count > 0)
        {
            throw new ArgumentException($"「{string.Join("」「", strangers)}」拿到了东西，却不在这一趟里", nameof(gains));
        }

        List<(TripLoot Loot, Bag? Bag)> loot =
        [
            .. party.Select(member =>
            {
                var gained = gains.GetValueOrDefault(member.Id) ?? [];
                var bag = member.Id == CharacterDefinition.ProtagonistId ? null : world.StudentBags.GetValueOrDefault(member.Id);
                var delivered = completed && bag is not null ? ExpeditionHandover.Pick(gained, bag, world.Bag.Items) : [];
                return (new TripLoot(member.Id, gained, delivered), bag);
            }),
        ];

        world.AdvanceHours(cost.Hours);
        foreach (var member in party)
        {
            world.SpendEnergy(member, cost.Energy, energy);
        }

        world.SetRating(after);
        world.Wallet.Add(payout);
        foreach (var (definition, points, _) in partyGains.Concat(homeGains).Where(g => g.Points > 0))
        {
            world.Growth.Gain(definition, points, growth);
        }

        foreach (var (entry, bag) in loot.Where(l => l.Loot.Delivered.Count > 0))
        {
            ExpeditionHandover.Deliver(entry.Delivered, bag!, world.Cargo);
        }

        world.FinishExpedition();
        return new ExpeditionLedger(
            trip.Commission,
            outcome,
            cost.Hours,
            world.Time,
            [.. party.Select(c => new SpentEnergy(c.Id, cost.Energy))],
            before,
            after,
            trip.DepositCopper,
            reward,
            [.. partyGains.Select(g => g.Gained)],
            [.. homeGains.Select(g => g.Gained)],
            [.. loot.Select(l => l.Loot)]);

        List<(CharacterDefinition Definition, int Points, GainedExperience Gained)> Preview(
            IReadOnlyList<(string CharacterId, int Points)> shareList, Func<string, CharacterDefinition> definitionOf) =>
        [
            .. shareList.Select(share =>
            {
                var definition = definitionOf(share.CharacterId);
                var now = world.Growth.Of(definition);
                var gained = now.Gain(share.Points, growth).After;
                return (definition, share.Points, new GainedExperience(share.CharacterId, share.Points, now.Level, gained.Level));
            }),
        ];
    }
}
