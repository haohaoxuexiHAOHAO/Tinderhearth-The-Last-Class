using System.Reflection;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>世界状态整份复制：改副本不碰原件，复制出来的每一格与原件逐项相同。</summary>
/// <remarks>
/// 每日结算在副本上跑、写档成功才换上去，所以副本与原件共用了任何会变的东西，写档失败时原件就已经被改了，
/// 而那不报错。逐项比读的是地块全部公开属性（<see cref="PlotSnapshot"/>），加一个属性不用改这里。
/// </remarks>
public class WorldStateTests
{
    private const int FallowDays = 7;

    private static readonly HarvestYieldRule Yield = new(BaseCount: 10, MinWaterFactor: 0.5, MaxWaterFactor: 1.0);

    private static CropDefinition Turnip() => new()
    {
        Id = "turnip",
        StageDays = [1, 1],
        RegrowFromStage = null,
        Seasons = [Season.Spring],
        SeedItemId = "item_turnip_seed",
        YieldItemId = "item_turnip",
    };

    /// <summary>一片 3×2 的地，几格各在不同的状态、计数都不是零：在长且浇过、待收且变异、枯死、荒置了一天。</summary>
    private static WorldState BusyWorld()
    {
        var grid = PlotGrid.Rectangle(new GridCell(-1, 2), width: 3, height: 2, PlotState.Tilled);
        var plots = grid.Cells.Select(c => c.Plot).ToList();

        plots[0].Plant(Turnip());
        plots[0].Water();

        plots[1].Plant(Turnip());
        plots[1].Water();
        plots[1].AdvanceDay(Turnip(), FallowDays, () => true);
        plots[1].AdvanceDay(Turnip(), FallowDays, () => true);

        plots[2].Plant(Turnip());
        plots[2].ApplySeasonChange(Turnip(), Season.Summer);

        plots[3].AdvanceDay(null, FallowDays, () => false);

        var bag = TestBags.Empty();
        Assert.True(bag.TryAdd(TestBags.Turnip, TestBags.ThreeStars, 3));
        var world = TestWorlds.On(new GameDate(2, Season.Autumn, 17), grid, bag);
        world.Commissions.Refill(TestCommissions.Content, world.Seed, world.Date, world.Growth.AverageLevelOf(TestCommissions.Students));
        return world;
    }

    /// <summary>对每一格做一件这一格做得了的事，好让每一格都真的变了。</summary>
    private static void TouchEveryPlot(WorldState world)
    {
        world.AdvanceDate();
        foreach (var (_, plot) in world.Plots.Cells)
        {
            switch (plot.State)
            {
                case PlotState.Uncleared:
                    plot.Clear();
                    break;
                case PlotState.Cleared:
                    plot.Till();
                    break;
                case PlotState.Tilled:
                    plot.Plant(Turnip());
                    break;
                case PlotState.Planted:
                    plot.ApplySeasonChange(Turnip(), Season.Winter);
                    break;
                case PlotState.Harvestable:
                    plot.TryHarvest(Turnip(), Yield, out _);
                    break;
                case PlotState.Withered:
                    plot.ClearWithered();
                    break;
            }
        }
    }

    [Fact]
    public void 复制出来的每一格与原件逐项相同()
    {
        var world = BusyWorld();

        var copy = world.Clone();

        Assert.Equal(world.Date, copy.Date);
        Assert.Equal(PlotSnapshot.Of(world), PlotSnapshot.Of(copy));
        Assert.Equal(world.Bag.Slots, copy.Bag.Slots);
        Assert.NotEmpty(world.Commissions.Posted);
        Assert.Equal(world.Commissions.Posted, copy.Commissions.Posted);
        Assert.Equal(world.Rating, copy.Rating);
        Assert.Equal(world.Seed, copy.Seed);
    }

    /// <summary>时刻与用掉的精力也整份复制：副本往后推、扣了精力、又回满，原件照旧。</summary>
    [Fact]
    public void 改副本的时刻与精力不碰原件()
    {
        var config = TestEnergy.Config;
        var jin = TestCharacters.Definition("jin", constitution: 5);
        var world = BusyWorld();
        world.SpendEnergy(jin, 10, config);

        var copy = world.Clone();
        copy.AdvanceHours(3);
        copy.SpendEnergy(jin, 20, config);
        var copyLeft = copy.EnergyLeftOf(jin, config);
        copy.Energy.RestoreAll();

        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal(60, world.EnergyLeftOf(jin, config));
        Assert.Equal(40, copyLeft);
        Assert.NotSame(world.Energy, copy.Energy);
    }

    /// <summary>今天报过的作息时刻也整份复制：副本照样记着，再记一个、又醒来清空，原件照旧。</summary>
    [Fact]
    public void 今天报过的作息时刻跟着复制_改副本不碰原件()
    {
        var world = BusyWorld();
        world.MarkReported(DayMoment.LateNight);

        var copy = world.Clone();
        var copied = copy.ReportedMoments.ToList();
        copy.MarkReported(DayMoment.HalfHourLeft);
        copy.WakeUp();

        Assert.Equal([DayMoment.LateNight], copied);
        Assert.Equal([DayMoment.LateNight], world.ReportedMoments);
        Assert.Empty(copy.ReportedMoments);
    }

    /// <summary>主角昨晚熬没熬夜也跟着复制：副本改了，原件照旧。</summary>
    [Fact]
    public void 昨晚熬没熬夜跟着复制_改副本不碰原件()
    {
        var world = BusyWorld();
        world.SetUpLateLastNight(true);

        var copy = world.Clone();
        var copied = copy.UpLateLastNight;
        copy.SetUpLateLastNight(false);

        Assert.True(copied);
        Assert.True(world.UpLateLastNight);
        Assert.False(copy.UpLateLastNight);
    }

    /// <summary>同一个作息时刻一天只报一次：已经记过还要记是哪里漏了一道，当场抛。</summary>
    [Fact]
    public void 同一个作息时刻一天记两次就抛()
    {
        var world = BusyWorld();
        world.MarkReported(DayMoment.ForcedEnd);

        Assert.Throws<InvalidOperationException>(() => world.MarkReported(DayMoment.ForcedEnd));
        Assert.Equal([DayMoment.ForcedEnd], world.ReportedMoments);
    }

    /// <summary>今天出过征那一位与手上那一趟也整份复制；日期推到第二天，就不算今天出过了。</summary>
    [Fact]
    public void 出过征那一天与手上那一趟跟着复制_第二天就不算今天出过()
    {
        var world = BusyWorld();
        Assert.False(world.DepartedToday);
        Assert.Null(world.LastDepartureDay);
        Assert.Null(world.Expedition);

        var trip = TestCommissions.Trip();
        world.RecordDeparture(trip);
        var copy = world.Clone();
        copy.AdvanceDate();

        Assert.True(world.DepartedToday);
        Assert.Equal(world.Date, world.LastDepartureDay);
        Assert.Equal(world.LastDepartureDay, copy.LastDepartureDay);
        Assert.False(copy.DepartedToday);
        Assert.Same(trip, copy.Expedition);
    }

    /// <summary>
    /// 出发时记下带去的每个人这一趟带的兵器攻击，没带去的人上一趟带的照旧。这一份也整份复制：副本再出发一趟、主角换了带的，原件照旧。
    /// </summary>
    [Fact]
    public void 出发时记下带去的人带的兵器攻击_改副本不碰原件()
    {
        var world = BusyWorld();
        world.RecordDeparture(TestCommissions.Trip());
        world.FinishExpedition();

        var copy = world.Clone();
        copy.RecordDeparture(TestCommissions.Trip() with
        {
            Party = [CharacterDefinition.ProtagonistId],
            BasicAttacks = new Dictionary<string, string> { [CharacterDefinition.ProtagonistId] = TestCommissions.Bow.Id },
        });

        Assert.Equal(TestBattles.BasicAttack.Id, world.LastBasicAttacks[CharacterDefinition.ProtagonistId]);
        Assert.Equal(TestBattles.BasicAttack.Id, world.LastBasicAttacks["a"]);
        Assert.Equal(TestCommissions.Bow.Id, copy.LastBasicAttacks[CharacterDefinition.ProtagonistId]);
        Assert.Equal(TestBattles.BasicAttack.Id, copy.LastBasicAttacks["a"]);
    }

    /// <summary>带去的人与带的兵器攻击对不上：当场抛，一样都不记，今天也不算出过征。</summary>
    [Fact]
    public void 带去的人与带的兵器攻击对不上就抛_一样都不记()
    {
        var world = BusyWorld();
        var trip = TestCommissions.Trip() with
        {
            BasicAttacks = new Dictionary<string, string>
            {
                [CharacterDefinition.ProtagonistId] = TestBattles.BasicAttack.Id,
                ["z"] = TestBattles.BasicAttack.Id,
            },
        };

        var e = Assert.Throws<ArgumentException>(() => world.RecordDeparture(trip));

        Assert.Contains("「a」没写带哪一个兵器攻击", e.Message, StringComparison.Ordinal);
        Assert.Contains("「z」写了兵器攻击却没带去", e.Message, StringComparison.Ordinal);
        Assert.Null(world.Expedition);
        Assert.False(world.DepartedToday);
        Assert.Empty(world.LastBasicAttacks);
    }

    /// <summary>手上那一趟结算完才拿得掉：还没拿掉就再出发是哪里漏了一道，当场抛；拿掉之后手上是空的，再拿就抛。</summary>
    [Fact]
    public void 手上有一趟出不了第二趟_结算完拿掉()
    {
        var world = BusyWorld();
        world.RecordDeparture(TestCommissions.Trip());

        Assert.Throws<InvalidOperationException>(() => world.RecordDeparture(TestCommissions.Trip()));

        world.FinishExpedition();

        Assert.Null(world.Expedition);
        Assert.True(world.DepartedToday);
        Assert.Throws<InvalidOperationException>(world.FinishExpedition);
    }

    /// <summary>委托板也整份复制：副本那块板上作废几条，原件那块板一条不少。</summary>
    [Fact]
    public void 改副本的委托板不碰原件的委托板()
    {
        var world = BusyWorld();
        var before = world.Commissions.Posted.ToList();

        var copy = world.Clone();
        copy.Commissions.Expire(world.Date.Next().Next().Next());

        Assert.Empty(copy.Commissions.Posted);
        Assert.Equal(before, world.Commissions.Posted);
        Assert.NotSame(world.Commissions, copy.Commissions);
    }

    /// <summary>背包也整份复制：往副本的背包里放东西，原件的背包一格不变。</summary>
    [Fact]
    public void 改副本的背包不碰原件的背包()
    {
        var world = BusyWorld();
        var before = world.Bag.Slots.ToList();

        var copy = world.Clone();
        Assert.True(copy.Bag.TryAdd(TestBags.TurnipSeed, null, 5));
        Assert.True(copy.Bag.TryAdd(TestBags.Turnip, TestBags.ThreeStars, 1));

        Assert.Equal(before, world.Bag.Slots);
        Assert.NotSame(world.Bag, copy.Bag);
        Assert.NotEqual(before, copy.Bag.Slots);
    }

    /// <summary>开新档时名册里每个学生各一个空背包：网格与主角的一样大，没有随身栏那一排，谁也不与别人共用一个。</summary>
    [Fact]
    public void 开新档时名册里每个学生一个空背包_网格与主角的一样大()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), new Bag(5, 3, 2, TestBags.Items));

        Assert.Equal(TestCommissions.Students.Select(s => s.Id).Order(StringComparer.Ordinal), world.StudentBags.Keys.Order(StringComparer.Ordinal));
        Assert.All(world.StudentBags.Values, bag =>
        {
            Assert.True(bag.IsEmpty);
            Assert.Equal((5, 3, 0), (bag.GridWidth, bag.GridHeight, bag.CarryCount));
            Assert.NotSame(world.Bag, bag);
        });
        Assert.Equal(world.StudentBags.Count, world.StudentBags.Values.Distinct().Count());
    }

    /// <summary>学生的背包也整份复制：往副本里一个学生的背包放东西，原件里他的背包一格不变。</summary>
    [Fact]
    public void 改副本里学生的背包不碰原件()
    {
        var world = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());

        var copy = world.Clone();
        Assert.True(copy.StudentBags["a"].TryAdd(TestBags.TurnipSeed, null, 3));

        Assert.True(world.StudentBags["a"].IsEmpty);
        Assert.NotSame(world.StudentBags["a"], copy.StudentBags["a"]);
    }

    /// <summary>主角的背包只有一个，不在学生那几个里：交进来的学生背包里有主角就抛。</summary>
    [Fact]
    public void 学生的背包里有主角就抛()
    {
        Assert.Throws<ArgumentException>(() => new WorldState(
            Calendar.StartDate, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty(),
            commissions: new CommissionBoard(), rating: AdventureRating.Start, seed: TestCommissions.Seed,
            wallet: TestEconomy.NewWallet(), debt: TestEconomy.NewDebt(),
            studentBags: new Dictionary<string, Bag> { [CharacterDefinition.ProtagonistId] = TestBags.Empty() }));
    }

    /// <summary>开局名册里同一个人写了两遍：就抛，不然两个人会争同一个背包。</summary>
    [Fact]
    public void 开局名册里同一个人写了两遍就抛()
    {
        var a = TestCommissions.Students[0];

        var e = Assert.Throws<ArgumentException>(() => WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty(), TestCommissions.Content, TestEconomy.Config,
            TestCommissions.Seed, [a, a]));

        Assert.Contains(a.Id, e.Message);
    }

    /// <summary>开新档时背包是空的：交一个装着东西的进来就抛。</summary>
    [Fact]
    public void 开新档时背包是空的()
    {
        var full = TestBags.Empty();
        Assert.True(full.TryAdd(TestBags.TurnipSeed, null, 1));

        Assert.Throws<ArgumentException>(
            () => TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), full));
        Assert.Equal(4, TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty()).Bag.EmptySlotCount);
    }

    [Fact]
    public void 改副本不碰原件()
    {
        var world = BusyWorld();
        var before = PlotSnapshot.Of(world);
        var dateBefore = world.Date;

        var copy = world.Clone();
        TouchEveryPlot(copy);

        Assert.Equal(dateBefore, world.Date);
        Assert.Equal(before, PlotSnapshot.Of(world));

        // 副本真的变了，否则上面两条是空过的。
        Assert.NotEqual(world.Date, copy.Date);
        Assert.All(PlotSnapshot.Of(copy).Zip(before), pair => Assert.NotEqual(pair.Second, pair.First));
    }

    [Fact]
    public void 改原件也不碰副本()
    {
        var world = BusyWorld();
        var copy = world.Clone();
        var copyBefore = PlotSnapshot.Of(copy);
        var copyDate = copy.Date;

        TouchEveryPlot(world);

        Assert.Equal(copyDate, copy.Date);
        Assert.Equal(copyBefore, PlotSnapshot.Of(copy));
    }

    [Fact]
    public void 副本与原件不共用任何一块地()
    {
        var world = BusyWorld();
        var copy = world.Clone();

        Assert.NotSame(world.Plots, copy.Plots);
        Assert.All(
            world.Plots.Cells.Zip(copy.Plots.Cells),
            pair => Assert.NotSame(pair.First.Plot, pair.Second.Plot));
    }

    /// <summary>地块用浅拷贝复制，它成立的前提是字段全是值类型与字符串。加一个会变的引用类型字段，这一条失败。</summary>
    [Fact]
    public void 地块的字段全是值类型与字符串()
    {
        var fields = typeof(Plot).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Assert.NotEmpty(fields);
        Assert.All(fields, f => Assert.True(
            f.FieldType.IsValueType || f.FieldType == typeof(string),
            $"地块的字段 {f.Name} 是 {f.FieldType.Name}，浅拷贝会让副本与原件共用它"));
    }

    [Fact]
    public void 按左上角与宽高铺一片地()
    {
        var grid = PlotGrid.Rectangle(new GridCell(-1, 2), width: 3, height: 2, PlotState.Uncleared);
        GridCell[] rowByRow = [new(-1, 2), new(0, 2), new(1, 2), new(-1, 3), new(0, 3), new(1, 3)];

        Assert.Equal(6, grid.Count);
        Assert.Equal(rowByRow, grid.Cells.Select(c => c.Cell));
        Assert.All(grid.Cells, c => Assert.Equal(PlotState.Uncleared, c.Plot.State));
        Assert.False(grid.TryGet(new GridCell(2, 2), out _));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void 一格都没有的地被拒(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlotGrid.Rectangle(new GridCell(0, 0), width, height, PlotState.Tilled));
    }
}
