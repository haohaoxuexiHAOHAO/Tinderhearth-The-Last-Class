using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 一天的预算走一整天：6:30 起走表，亲自干活扣精力，22:00 与 25:00 各报一次，25:30 强制结束算熬夜，第二天上限低一截、
/// 写档读回来照样低；第二天 22:00 之前睡，第三天回满。失败那几条：精力用光后干不了、开着界面时钟不走、22:00 之前睡不算熬夜。
/// </summary>
/// <remarks>
/// 走的是基地那一套（<see cref="BaseSetup"/>）：工程里的作物与物品，测试用的精力配置，写档写进内存，每一条自己开新档。
/// 时钟一帧交四分之一秒，二进制里写得准。场景里那片地从未清理起步，干活照基地里那一下的次序：先问做不做得了，做成了再扣。
/// </remarks>
public class DayBudgetE2ETests
{
    private const double Frame = 0.25;

    private static readonly EnergyConfig Energy = TestEnergy.Config;
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);

    private static int Full => Energy.CapOf(Jin.Attributes, upLateLastNight: false);

    /// <summary>时钟一帧一帧走到这一刻，返回路上报了什么。</summary>
    private static List<DayMoment> RunUntil(DayClock clock, WorldState world, ClockTime until)
    {
        List<DayMoment> reported = [];
        while (world.Time.Minutes < until.Minutes)
        {
            reported.AddRange(clock.Advance(world, Frame));
        }

        return reported;
    }

    /// <summary>对一格开荒或锄地：精力用光了做不了；做成了照表扣。返回做成了没有。</summary>
    private static bool Work(WorldState world, GridCell cell, PlotWork work)
    {
        if (!HandWork.HasEnergyFor(work, world, Jin, Energy))
        {
            return false;
        }

        var plot = BaseSetup.PlotAt(world, cell);
        var acted = work switch
        {
            PlotWork.Clear => plot.Clear(),
            PlotWork.Till => plot.Till(),
            _ => throw new ArgumentOutOfRangeException(nameof(work), work, "这几条只开荒与锄地"),
        };
        if (acted)
        {
            HandWork.Pay(work, world, Jin, Energy);
        }

        return acted;
    }

    /// <summary>开新档，把场景里那片地每一格都开荒、锄好，再走到 25:30 强制结束，返回结算的结果、那一天报过什么与写下的存档。</summary>
    private static (SettlementOutcome Outcome, List<DayMoment> Reported, string Saved) ForcedEndDay()
    {
        var setup = new BaseSetup([], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        foreach (var (cell, _) in world.State.Plots.Cells)
        {
            Assert.True(Work(world.State, cell, PlotWork.Clear));
            Assert.True(Work(world.State, cell, PlotWork.Till));
        }

        var reported = RunUntil(new DayClock(), world.State, DayClock.At(DayMoment.ForcedEnd));
        var outcome = setup.Settlement.EndDay(world, DayEndSource.ForcedEnd);
        return (outcome, reported, setup.Write(world.State));
    }

    [Fact]
    public void 走完一整天_到点强制结束算熬夜_第二天低一截_写档读回来照样低_第三天回满()
    {
        var setup = new BaseSetup([], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        var cells = world.State.Plots.Cells.Select(c => c.Cell).ToList();
        var perCell = Energy.WorkCostOf(PlotWork.Clear, Jin.Attributes) + Energy.WorkCostOf(PlotWork.Till, Jin.Attributes);

        foreach (var cell in cells)
        {
            Assert.True(Work(world.State, cell, PlotWork.Clear));
            Assert.True(Work(world.State, cell, PlotWork.Till));
        }

        var leftAfterWork = world.State.EnergyLeftOf(Jin, Energy);
        var reported = RunUntil(new DayClock(), world.State, DayClock.At(DayMoment.ForcedEnd));
        var outcome = setup.Settlement.EndDay(world, DayEndSource.ForcedEnd);
        var nextMorning = (world.State.Time, world.State.EnergyLeftOf(Jin, Energy));
        var back = setup.Load(setup.Write(world.State));
        var day2 = new CurrentWorld(back);
        RunUntil(new DayClock(), day2.State, ClockTime.At(21, 50));
        var second = setup.Sleep(day2);

        Assert.Equal(Full - (cells.Count * perCell), leftAfterWork);
        Assert.Equal(DayClock.Moments, reported);
        Assert.True(outcome.Advanced, outcome.Reason);
        Assert.Equal(Energy.LateNightCapCut, outcome.Summary!.LateNightCapCut);
        Assert.Equal((ClockTime.Wake, Full - Energy.LateNightCapCut), nextMorning);
        Assert.True(back.UpLateLastNight);
        Assert.Equal(Full - Energy.LateNightCapCut, back.EnergyCapOf(Jin, Energy));
        Assert.True(second.Advanced, second.Reason);
        Assert.Equal(0, second.Summary!.LateNightCapCut);
        Assert.Equal(Full, day2.State.EnergyCapOf(Jin, Energy));
        Assert.Equal(Full, day2.State.EnergyLeftOf(Jin, Energy));
    }

    /// <summary>精力用光了：开荒、锄地都做不了，那一格不动，精力也不再少；睡一觉回满又做得了。</summary>
    [Fact]
    public void 精力用光后干不了_睡一觉回满又做得了()
    {
        var setup = new BaseSetup([], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        var cell = world.State.Plots.Cells.First().Cell;
        world.State.SpendEnergy(Jin, Full, Energy);

        var refused = Work(world.State, cell, PlotWork.Clear);
        var stateAfterRefusal = BaseSetup.PlotAt(world.State, cell).State;
        setup.Sleep(world);
        var cleared = Work(world.State, cell, PlotWork.Clear);

        Assert.False(refused);
        Assert.Equal(PlotState.Uncleared, stateAfterRefusal);
        Assert.True(cleared);
        Assert.Equal(PlotState.Cleared, BaseSetup.PlotAt(world.State, cell).State);
    }

    /// <summary>开着界面时世界停着，那几帧不交秒数，时刻不动；关上之后从停下那一刻接着走。</summary>
    [Fact]
    public void 开着界面时钟不走_关上之后接着走()
    {
        var setup = new BaseSetup([], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        var clock = new DayClock();
        RunUntil(clock, world.State, ClockTime.At(10, 0));

        for (var i = 0; i < 240; i++)
        {
            clock.Advance(world.State, 0);
        }

        var whileOpen = world.State.Time;
        clock.Advance(world.State, 60);

        Assert.Equal(ClockTime.At(10, 0), whileOpen);
        Assert.Equal(ClockTime.At(11, 0), world.State.Time);
    }

    /// <summary>21:59 睡下不算熬夜：醒来摘要里没有熬夜那一项，上限是满的，存档里记的也是没熬夜。</summary>
    [Fact]
    public void 二十二点之前睡不算熬夜()
    {
        var setup = new BaseSetup([], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        RunUntil(new DayClock(), world.State, ClockTime.At(21, 59));

        var outcome = setup.Sleep(world);
        var back = setup.Load(setup.Write(world.State));

        Assert.Equal(0, outcome.Summary!.LateNightCapCut);
        Assert.False(world.State.UpLateLastNight);
        Assert.False(back.UpLateLastNight);
        Assert.Equal(Full, back.EnergyCapOf(Jin, Energy));
    }

    /// <summary>同一份开局走同一天：每一遍报的、结算出来的与写下的存档都一模一样。</summary>
    [Fact]
    public void 同一天走两遍结果一样()
    {
        var first = ForcedEndDay();
        var second = ForcedEndDay();

        Assert.Equal(first.Reported, second.Reported);
        Assert.Equal(first.Outcome.Summary!.LateNightCapCut, second.Outcome.Summary!.LateNightCapCut);
        Assert.Equal(first.Saved, second.Saved);
    }
}
