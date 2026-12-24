using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 每日结算：一个入口按步名把 desc 那串步序（工作区根 desc/经营规则.md 的「结算顺序」）逐步调到；
/// 日期、换季与作物那三步各做对了自己那一件。
/// </summary>
/// <remarks>
/// 驱动那几条用每一步只记下自己名字的假步，比的是名字、不是序号。作物的阶段天数与荒置天数都是测试用值，
/// 改它们不该让任何一条失败。整串是一次事务那几条在 <see cref="SettlementTransactionTests"/>。
/// </remarks>
public class DailySettlementTests
{
    private const int FallowDays = 7;

    private static readonly SettlementStep Nothing = _ => { };

    private static readonly CropDefinition SpringOnly = Crop("spring_only", [Season.Spring]);
    private static readonly CropDefinition SpringAndSummer = Crop("spring_summer", [Season.Spring, Season.Summer]);

    /// <summary>产出的东西写了不会变异的一种：它变异出来的那一种（变异芜菁）不会再变。</summary>
    private static readonly CropDefinition NeverMutates = Crop("never_mutates", [Season.Spring]) with
    {
        YieldItemId = TestBags.MutatedTurnip,
    };

    private static IReadOnlyDictionary<string, CropDefinition> Crops => new Dictionary<string, CropDefinition>
    {
        [SpringOnly.Id] = SpringOnly,
        [SpringAndSummer.Id] = SpringAndSummer,
    };

    /// <summary>一个计时阶段、一天：播下去第二天早上就长成。产出的是芜菁，会变异（<see cref="TestBags"/>）。</summary>
    private static CropDefinition Crop(string id, IReadOnlyList<Season> seasons) => new()
    {
        Id = id,
        StageDays = [1],
        RegrowFromStage = null,
        Seasons = seasons,
        SeedItemId = "item_" + id + "_seed",
        YieldItemId = TestBags.Turnip,
    };

    /// <summary>一片 2×1 的地，左边种只在春季的，右边种春夏都行的，日期是给定那一天。</summary>
    internal static WorldState FieldOn(GameDate date)
    {
        var grid = PlotGrid.Rectangle(new GridCell(0, 0), width: 2, height: 1, PlotState.Tilled);
        var plots = grid.Cells.Select(c => c.Plot).ToList();
        plots[0].Plant(SpringOnly);
        plots[1].Plant(SpringAndSummer);
        return TestWorlds.On(date, grid, TestBags.Empty());
    }

    internal static IReadOnlyDictionary<string, CropDefinition> FieldCrops => Crops;

    private static Plot PlotAt(WorldState world, int x) =>
        world.Plots.TryGet(new GridCell(x, 0), out var plot) ? plot : throw new InvalidOperationException($"没有第 {x} 格");

    private static DailySettlement Standard(Func<bool> rollMutation, Action<SettlementSummary>? onWake = null) =>
        StandardSettlement.Create(
            Crops, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, TestEnergy.Config, FallowDays, rollMutation,
            writeSave: _ => { }, onWake: onWake ?? (_ => { }));

    /// <summary>一份每一步都只记下自己名字的驱动；事件那一处记「事件」。</summary>
    /// <remarks>步是倒着交进去的：驱动要按步名表的顺序调，不按交进来的先后。</remarks>
    private static (DailySettlement Settlement, List<string> Calls) Recording()
    {
        var calls = new List<string>();
        var steps = SettlementSteps.Order.Reverse().Select(name => (name, (SettlementStep)(_ => calls.Add(name))));
        return (new DailySettlement(steps, _ => calls.Add("事件")), calls);
    }

    private static IEnumerable<(string Name, SettlementStep Run)> AllNothing() =>
        SettlementSteps.Order.Select(name => (name, Nothing));

    [Fact]
    public void 每一步恰好被调到一次顺序与步名表一致()
    {
        var (settlement, calls) = Recording();

        settlement.EndDay(new CurrentWorld(FieldOn(Calendar.StartDate)), DayEndSource.Sleep);

        Assert.Equal(SettlementSteps.Order, calls.Take(SettlementSteps.Order.Count));
    }

    [Fact]
    public void 事件的询问排在最后一步之后()
    {
        var (settlement, calls) = Recording();
        string[] expected = [.. SettlementSteps.Order, "事件"];

        settlement.EndDay(new CurrentWorld(FieldOn(Calendar.StartDate)), DayEndSource.Sleep);

        Assert.Equal(expected, calls);
    }

    [Fact]
    public void 步数常量等于步名表的项数且步名不重复()
    {
        Assert.Equal(SettlementSteps.Count, SettlementSteps.Order.Count);
        Assert.Equal(SettlementSteps.Order.Count, SettlementSteps.Order.Distinct().Count());
    }

    [Fact]
    public void 少一步构造被拒并说清缺哪一步()
    {
        var steps = AllNothing().Where(s => s.Name != SettlementSteps.DebtInterest);

        var e = Assert.Throws<ArgumentException>(() => new DailySettlement(steps, Nothing));

        Assert.Contains(SettlementSteps.DebtInterest, e.Message);
    }

    [Fact]
    public void 多一个表里没有的名字构造被拒()
    {
        var steps = AllNothing().Append(("顺手加的一步", Nothing));

        var e = Assert.Throws<ArgumentException>(() => new DailySettlement(steps, Nothing));

        Assert.Contains("顺手加的一步", e.Message);
    }

    [Fact]
    public void 同一步给两次构造被拒()
    {
        var steps = AllNothing().Append((SettlementSteps.CropGrowth, Nothing));

        var e = Assert.Throws<ArgumentException>(() => new DailySettlement(steps, Nothing));

        Assert.Contains(SettlementSteps.CropGrowth, e.Message);
    }

    [Fact]
    public void 日期推进把日期推进一天()
    {
        var world = new CurrentWorld(FieldOn(new GameDate(1, Season.Spring, 3)));

        Standard(() => false).EndDay(world, DayEndSource.Sleep);

        Assert.Equal(new GameDate(1, Season.Spring, 4), world.State.Date);
    }

    [Fact]
    public void 换季那天不当季的作物枯死()
    {
        var world = new CurrentWorld(FieldOn(new GameDate(1, Season.Spring, Calendar.DaysPerSeason)));

        Standard(() => false).EndDay(world, DayEndSource.Sleep);

        Assert.Equal(PlotState.Withered, PlotAt(world.State, 0).State);
        Assert.Equal(PlotState.Harvestable, PlotAt(world.State, 1).State);
    }

    /// <summary>只留日期推进、季节与摘要三步，其余换成空步，前后逐格比：不换季的那天季节那一步一格都不动。</summary>
    [Fact]
    public void 不换季的那天季节那一步一格都不动()
    {
        var world = new CurrentWorld(FieldOn(new GameDate(1, Season.Spring, 3)));
        var before = PlotSnapshot.Of(world.State);
        bool? seasonChanged = null;
        string[] kept = [SettlementSteps.DateAdvance, SettlementSteps.SeasonChange, SettlementSteps.Summary];
        var steps = StandardSettlement.Steps(
                Crops, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, TestEnergy.Config, FallowDays, () => false,
                _ => { }, _ => { })
            .Select(s => s.Name == SettlementSteps.ExamSettlement
                ? (s.Name, (SettlementStep)(day => seasonChanged = day.SeasonChanged))
                : kept.Contains(s.Name) ? s : (s.Name, Nothing));

        var outcome = new DailySettlement(steps, Nothing).EndDay(world, DayEndSource.Sleep);

        Assert.False(seasonChanged);
        Assert.Equal(before, PlotSnapshot.Of(world.State));
        Assert.Empty(outcome.Summary!.CropChanges);
    }

    /// <summary>左边那株今晚本该长成，可它换季枯死了：一次都不掷；右边那株照常长成、掷一次、中了。</summary>
    [Fact]
    public void 换季枯死的那一格不再长也不掷变异()
    {
        var world = new CurrentWorld(FieldOn(new GameDate(1, Season.Spring, Calendar.DaysPerSeason)));
        var rolls = 0;
        CropChange[] expected =
        [
            new(new GridCell(0, 0), SpringOnly.Id, CropChangeKind.Withered),
            new(new GridCell(1, 0), SpringAndSummer.Id, CropChangeKind.Mutated),
        ];

        var outcome = Standard(() => ++rolls > 0).EndDay(world, DayEndSource.Sleep);

        var withered = PlotAt(world.State, 0);
        Assert.Equal(PlotState.Withered, withered.State);
        Assert.False(withered.Mutated);
        Assert.Equal(PlotState.Harvestable, PlotAt(world.State, 1).State);
        Assert.True(PlotAt(world.State, 1).Mutated);
        Assert.Equal(1, rolls);
        Assert.Equal(expected, outcome.Summary!.CropChanges);
    }

    /// <summary>
    /// 两株今晚都长成：左边那株产出的东西写了不会变异，一次都不掷、也不变；右边那株会变异，照常掷一次、中了。
    /// 掷不掷读的是世界里背包那一份在册物品。
    /// </summary>
    [Fact]
    public void 产出那一样不会变异的作物长成时一次都不掷()
    {
        var grid = PlotGrid.Rectangle(new GridCell(0, 0), width: 2, height: 1, PlotState.Tilled);
        var plots = grid.Cells.Select(c => c.Plot).ToList();
        plots[0].Plant(NeverMutates);
        plots[1].Plant(SpringOnly);
        var world = new CurrentWorld(TestWorlds.On(new GameDate(1, Season.Spring, 3), grid, TestBags.Empty()));
        var crops = new Dictionary<string, CropDefinition> { [NeverMutates.Id] = NeverMutates, [SpringOnly.Id] = SpringOnly };
        var rolls = 0;
        var settlement = StandardSettlement.Create(
            crops, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, TestEnergy.Config, FallowDays,
            () => ++rolls > 0, writeSave: _ => { }, onWake: _ => { });

        var outcome = settlement.EndDay(world, DayEndSource.Sleep);

        Assert.Equal(1, rolls);
        Assert.Equal(PlotState.Harvestable, PlotAt(world.State, 0).State);
        Assert.False(PlotAt(world.State, 0).Mutated);
        Assert.True(PlotAt(world.State, 1).Mutated);
        Assert.Equal([new CropChange(new GridCell(1, 0), SpringOnly.Id, CropChangeKind.Mutated)], outcome.Summary!.CropChanges);
    }

    /// <summary>不换季的那天，作物那一步对每一格做的就是地块那台状态机的按天推进，一格一次。</summary>
    [Fact]
    public void 不换季的那天每一格照地块那台状态机过一夜()
    {
        var start = FieldOn(new GameDate(1, Season.Spring, 3));
        PlotAt(start, 0).Water();
        var expected = start.Clone();
        foreach (var (_, plot) in expected.Plots.Cells)
        {
            plot.AdvanceDay(Crops[plot.CropId!], FallowDays, () => true);
        }

        var world = new CurrentWorld(start);
        Standard(() => true).EndDay(world, DayEndSource.Sleep);

        Assert.Equal(PlotSnapshot.Of(expected), PlotSnapshot.Of(world.State));
    }

    [Fact]
    public void 两个来源推同一份世界结果完全一致()
    {
        var start = FieldOn(new GameDate(1, Season.Spring, Calendar.DaysPerSeason));
        var slept = new CurrentWorld(start.Clone());
        var forced = new CurrentWorld(start.Clone());
        var settlement = Standard(() => true);

        var sleptOutcome = settlement.EndDay(slept, DayEndSource.Sleep);
        var forcedOutcome = settlement.EndDay(forced, DayEndSource.ForcedEnd);

        Assert.Equal(slept.State.Date, forced.State.Date);
        Assert.Equal(PlotSnapshot.Of(slept.State), PlotSnapshot.Of(forced.State));
        Assert.Equal(sleptOutcome.Summary!.CropChanges, forcedOutcome.Summary!.CropChanges);
    }

    /// <summary>
    /// 先作废后补满：板上三条都是前天上板的，今晚全部到期作废、腾出格子，补满之后板上照样是满的，全记明天上板，作废的那三条进了摘要。
    /// 先补满后作废的话，补满那一步板上还是满的、一条都补不进去，作废之后板上就空了。
    /// </summary>
    [Fact]
    public void 先作废后补满_今晚到期的那几条腾出格子补满之后板上照样是满的()
    {
        var today = new GameDate(1, Season.Spring, 5);
        var dayBeforeYesterday = new GameDate(1, Season.Spring, 3);
        var start = FieldOn(today);
        var board = CommissionBoard.Restore(
        [
            new PostedCommission(TestCommissions.Free, dayBeforeYesterday, "plain"),
            new PostedCommission(TestCommissions.HardA, dayBeforeYesterday, "plain"),
            new PostedCommission(TestCommissions.HardB, dayBeforeYesterday, "busy"),
        ]);
        var world = new CurrentWorld(new WorldState(
            today, start.Plots, start.Bag, commissions: board, rating: AdventureRating.Start, seed: TestCommissions.Seed,
            wallet: start.Wallet, debt: start.Debt));

        var outcome = Standard(() => false).EndDay(world, DayEndSource.Sleep);

        Assert.Equal(TestCommissions.Config.BoardSize, world.State.Commissions.Posted.Count);
        Assert.All(world.State.Commissions.Posted, p => Assert.Equal(today.Next(), p.PostedOn));
        Assert.Equal(board.Posted, outcome.Summary!.ExpiredCommissions);
    }

    /// <summary>出征回来已经 15:30、主角用掉了精力：睡一觉醒来是 6:30，精力回满到上限。</summary>
    [Fact]
    public void 醒来时时刻是六点半_每个人的精力回满到上限()
    {
        var config = TestEnergy.Config;
        var jin = TestCharacters.Definition("jin", constitution: 5);
        var start = FieldOn(new GameDate(1, Season.Spring, 3));
        start.AdvanceHours(9);
        start.SpendEnergy(jin, 30, config);
        var world = new CurrentWorld(start);

        var outcome = Standard(() => false).EndDay(world, DayEndSource.Sleep);

        Assert.True(outcome.Advanced);
        Assert.Equal(ClockTime.Wake, world.State.Time);
        Assert.Equal(config.CapOf(jin.Attributes, upLateLastNight: false), world.State.EnergyLeftOf(jin, config));
    }

    /// <summary>走到 25:30，三个作息时刻都报过了：不论睡下还是被强制结束，醒来那一步都把它们清掉，第二天到点照样报。</summary>
    [Theory]
    [InlineData(DayEndSource.Sleep)]
    [InlineData(DayEndSource.ForcedEnd)]
    public void 醒来时今天报过的作息时刻清空(DayEndSource source)
    {
        var start = FieldOn(new GameDate(1, Season.Spring, 3));
        start.AdvanceHours(19);
        var reported = new DayClock().Advance(start, 0);
        var world = new CurrentWorld(start);

        var outcome = Standard(() => false).EndDay(world, source);

        Assert.Equal(DayClock.Moments, reported);
        Assert.True(outcome.Advanced);
        Assert.Empty(world.State.ReportedMoments);
        Assert.Equal(ClockTime.Wake, world.State.Time);
    }

    [Fact]
    public void 荒置天数小于一构造被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StandardSettlement.Create(
                Crops, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, TestEnergy.Config, 0, () => false, _ => { },
                _ => { }));
    }

    [Fact]
    public void 地里那种作物找不到定义时这一天没有推进并说清停在哪一步()
    {
        var world = new CurrentWorld(FieldOn(new GameDate(1, Season.Spring, 3)));
        var before = world.State;
        var onlySpring = new Dictionary<string, CropDefinition> { [SpringOnly.Id] = SpringOnly };

        var outcome = StandardSettlement
            .Create(
                onlySpring, TestCommissions.Content, TestCommissions.Students, TestEconomy.Config, TestEnergy.Config, FallowDays, () => false,
                _ => { }, _ => { })
            .EndDay(world, DayEndSource.Sleep);

        Assert.False(outcome.Advanced);
        Assert.Equal(SettlementSteps.CropGrowth, outcome.FailedStep);
        Assert.Same(before, world.State);
    }
}
