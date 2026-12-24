using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>游戏里用的那一份每日结算：desc 那串步序（工作区根 desc/经营规则.md 的「结算顺序」），每一步接到它的持有者上。</summary>
/// <remarks>
/// 还没有持有者的步是空步，注释写明归哪一条；持有者落地时只填自己那一步，不动驱动本身。
/// 每一步的规则都不在这里，各归各的系统；这里只把它们按名接起来。
/// </remarks>
public static class StandardSettlement
{
    /// <summary>建一份完整的每日结算。</summary>
    /// <param name="crops">按标识找作物定义。地里那种作物找不到时，推进那一格当场报错，这一天不推进。</param>
    /// <param name="commissions">委托模板与配置：委托板补满时从它里面挑。</param>
    /// <param name="students">名册里的学生：委托板补满时出到哪一档难度照他们此刻的平均等级查。</param>
    /// <param name="economy">经济那一份配置：债务计息那一步的季利率与第一季免不免息从这里读。</param>
    /// <param name="energy">精力那一份配置：精力上限计算那一步，熬了夜压低几点从这里读。</param>
    /// <param name="fallowRevertDays">已锄的空格荒置几天退回可耕，至少 1。这个天数还没定、要实机试，本层不带默认值。</param>
    /// <param name="rollMutation">掷一次变异，中了返回真。只在会变异的作物长成的那一下调。</param>
    /// <param name="writeSave">把推进完的那份世界写成正式存档；写不成就抛，抛的那句话就是「这一天没有推进」的原因。</param>
    /// <param name="onWake">醒来那一步把这一天的摘要交出去。写档没成的那一天它一次都不被调。</param>
    public static DailySettlement Create(
        IReadOnlyDictionary<string, CropDefinition> crops,
        CommissionContent commissions,
        IReadOnlyCollection<CharacterDefinition> students,
        EconomyConfig economy,
        EnergyConfig energy,
        int fallowRevertDays,
        Func<bool> rollMutation,
        Action<WorldState> writeSave,
        Action<SettlementSummary> onWake) =>
        new(Steps(crops, commissions, students, economy, energy, fallowRevertDays, rollMutation, writeSave, onWake), AskEvents);

    /// <summary>那串步序的每一步，名字与做法。测试拿它替换其中几步。</summary>
    public static IReadOnlyList<(string Name, SettlementStep Run)> Steps(
        IReadOnlyDictionary<string, CropDefinition> crops,
        CommissionContent commissions,
        IReadOnlyCollection<CharacterDefinition> students,
        EconomyConfig economy,
        EnergyConfig energy,
        int fallowRevertDays,
        Func<bool> rollMutation,
        Action<WorldState> writeSave,
        Action<SettlementSummary> onWake)
    {
        ArgumentNullException.ThrowIfNull(crops);
        ArgumentNullException.ThrowIfNull(commissions);
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(energy);
        ArgumentNullException.ThrowIfNull(rollMutation);
        ArgumentNullException.ThrowIfNull(writeSave);
        ArgumentNullException.ThrowIfNull(onWake);
        if (fallowRevertDays < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fallowRevertDays), $"荒置退化天数必须至少 1，实际 {fallowRevertDays}（缺配置也会得到 0）");
        }

        return
        [
            (SettlementSteps.DateAdvance, static day => day.World.AdvanceDate()),
            (SettlementSteps.SeasonChange, day => SeasonChange(day, crops)),
            (SettlementSteps.CropGrowth, day => CropGrowth(day, crops, fallowRevertDays, rollMutation)),

            // 派工产出入库与付酬走生产那条管道，加工也是生产的一条渠道，都还没有，归设计仓台账 GP-28。
            (SettlementSteps.AssignmentOutput, Nothing),
            (SettlementSteps.ProcessingProgress, Nothing),

            // 施工还没有，归设计仓台账 GP-44。
            (SettlementSteps.ConstructionProgress, Nothing),

            // 阅读还没有，归设计仓台账 GP-21。
            (SettlementSteps.ReadingProgress, Nothing),

            // 按天状态要状态载体先有按天那一档，归设计仓台账 GP-18；知识吸收效率归设计仓台账 GP-21。
            (SettlementSteps.StudentRecovery, Nothing),

            // 考试还没有，归设计仓台账 GP-21。
            (SettlementSteps.ExamSettlement, Nothing),

            (SettlementSteps.DebtInterest, day => AccrueInterest(day, economy)),

            // 先作废后补满：到期的腾出格子，补满才补得进去。两步都按日期推进之后的那一天算。
            (SettlementSteps.QuestExpiry, static day => day.RecordExpired(day.World.Commissions.Expire(day.World.Date))),
            (SettlementSteps.QuestBoardRefill, day => day.World.Commissions.Refill(
                commissions, day.World.Seed, day.World.Date, day.World.Growth.AverageLevelOf(students))),

            // 上限随用随算（EnergyConfig.CapOf），不另存；这一步只记下各自存的那几项。现在只有熬夜那一项，
            // 吃饭、住宿、健康、营养不良与经营天赋那几项还没有，各归各的，经营天赋那一项归设计仓台账 GP-45。
            (SettlementSteps.EnergyCapRecompute, day => RecomputeEnergyCap(day, energy)),
            (SettlementSteps.EnergyRestore, static day => day.World.Energy.RestoreAll()),

            (SettlementSteps.Summary, static day => day.ProduceSummary()),

            // 写成了才算数：这一步正常走完，驱动就把副本换成当前那一份。
            (SettlementSteps.AutoSave, day => writeSave(day.World)),

            (SettlementSteps.Wake, day => Wake(day, onWake)),
        ];
    }

    /// <summary>还没有持有者的那一步。</summary>
    private static void Nothing(SettlementDay day)
    {
    }

    /// <summary>次日 6:30 醒来：时刻置成 6:30，再把这一天的摘要交出去。</summary>
    private static void Wake(SettlementDay day, Action<SettlementSummary> onWake)
    {
        day.World.WakeUp();
        onWake(day.Summary
            ?? throw new InvalidOperationException($"醒来时还没有摘要：「{SettlementSteps.Summary}」那一步没有产出"));
    }

    /// <summary>精力上限计算：记下主角今晚熬没熬夜，明天他的上限照它压低熬夜那一项；熬了、又真压低了几点，就记进摘要。</summary>
    /// <remarks>几点睡读的是副本上的时刻：结算开始那一刻就是睡下那一刻，前面几步都不推时刻。</remarks>
    private static void RecomputeEnergyCap(SettlementDay day, EnergyConfig energy)
    {
        var upLate = DayClock.CountsAsLateNight(day.Source, day.World.Time);
        day.World.SetUpLateLastNight(upLate);
        if (upLate)
        {
            day.RecordLateNight(energy.LateNightCapCut);
        }
    }

    /// <summary>整串之后那一次事件询问。事件还没有，归设计仓台账 GP-52。</summary>
    private static void AskEvents(SettlementDay day)
    {
    }

    /// <summary>换季那天，新季节不在作物季节列表里的一律枯死；不换季的那天一格都不动。</summary>
    /// <remarks>它排在作物生长之前，否则换季那天的作物会先白长一天再枯死。</remarks>
    private static void SeasonChange(SettlementDay day, IReadOnlyDictionary<string, CropDefinition> crops)
    {
        day.SeasonChanged = day.World.Date.Season != day.SettledDate.Season;
        if (!day.SeasonChanged)
        {
            return;
        }

        foreach (var (cell, plot) in day.World.Plots.Cells)
        {
            var before = plot.State;
            plot.ApplySeasonChange(CropOf(plot, crops), day.World.Date.Season);
            if (plot.State == PlotState.Withered && before != PlotState.Withered)
            {
                day.Record(new CropChange(cell, plot.CropId!, CropChangeKind.Withered));
            }
        }
    }

    /// <summary>换季那一晚记一次利息，按这一刻还欠的本金算刚过去那一季；不换季的那一夜一个铜都不记。</summary>
    /// <remarks>
    /// 这一步排在日期推进之后，走到它时日子已经是新一季的第一天，所以刚过去那一季看的是结算的那一天，换没换季读
    /// 「季节更替判定」那一步记下的（<see cref="SettlementDay.SeasonChanged"/>）。记多少、第一季免息在 <see cref="DebtInterest"/>。
    /// </remarks>
    private static void AccrueInterest(SettlementDay day, EconomyConfig economy)
    {
        if (!day.SeasonChanged)
        {
            return;
        }

        var interest = DebtInterest.AtSeasonEnd(day.World.Debt, day.SettledDate, economy);
        day.World.Debt.AddInterest(interest);
        day.RecordInterest(interest);
    }

    /// <summary>每一格过一夜：生长（长成那一下，会变异的才掷一次变异）、荒置计时、清掉当天的浇水标记。</summary>
    /// <remarks>
    /// 会不会变异读产出那一样（<see cref="CropDefinition.MutatedYieldItemId"/>）：写了不会变异的作物一次都不掷，
    /// 地里就不会长出收不出变异那一种的变异株（设计仓 design/地块系统.md 的「变异」一节）。
    /// </remarks>
    private static void CropGrowth(
        SettlementDay day, IReadOnlyDictionary<string, CropDefinition> crops, int fallowRevertDays, Func<bool> rollMutation)
    {
        foreach (var (cell, plot) in day.World.Plots.Cells)
        {
            var crop = CropOf(plot, crops);
            var mutates = crop?.MutatedYieldItemId(day.World.Bag.Items) is not null;
            var wasMutated = plot.Mutated;
            plot.AdvanceDay(crop, fallowRevertDays, mutates ? rollMutation : NeverMutates);
            if (plot.Mutated && !wasMutated)
            {
                day.Record(new CropChange(cell, plot.CropId!, CropChangeKind.Mutated));
            }
        }
    }

    private static CropDefinition? CropOf(Plot plot, IReadOnlyDictionary<string, CropDefinition> crops) =>
        plot.CropId is string id && crops.TryGetValue(id, out var crop) ? crop : null;

    /// <summary>不会变异的作物长成时交进去的那一掷：一次都不中。</summary>
    private static bool NeverMutates() => false;
}
