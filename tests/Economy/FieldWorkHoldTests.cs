using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 对一格地做事那个键：开荒、锄地按住读条，满了才做；播、浇、收、清枯株按下就做。读条要在同一格上走满，换格、人动了从头算，
/// 满了还按着挪到下一格，同一样接着读、不是就不动；一次按住只做一种；一格都没做成就松手，提示要按住。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。开荒按住 0.5 秒、锄地 1 秒，与工程里那一份配置无关，两样不一样长才看得出
/// 各读各的；一帧取 0.125 秒，加几次都是准的，判得出差一帧。工程里那一份配置只核读不读得进来，多长是手感量，作者实机再调。
/// </remarks>
public class FieldWorkHoldTests
{
    private const double Frame = 0.125;

    private static readonly FieldWorkConfig Config = new() { ClearHoldSeconds = 0.5, TillHoldSeconds = 1.0 };

    private static readonly GridCell A = new(2, 3);
    private static readonly GridCell B = new(3, 3);

    // ── 一格要做哪一样 ──────────────────────────────────────────

    [Theory]
    [InlineData(PlotState.Uncleared, PlotWork.Clear, true)]
    [InlineData(PlotState.Cleared, PlotWork.Till, true)]
    [InlineData(PlotState.Tilled, PlotWork.Plant, false)]
    [InlineData(PlotState.Planted, PlotWork.Water, false)]
    [InlineData(PlotState.Harvestable, PlotWork.Harvest, false)]
    [InlineData(PlotState.Withered, PlotWork.ClearWithered, false)]
    public void 每个状态恰好一样要做的事_只有开荒与锄地要按住(PlotState state, PlotWork work, bool held)
    {
        Assert.Equal(work, PlotWorks.Of(state));
        Assert.Equal(held, work.IsHeld());
    }

    [Fact]
    public void 一格地要做的那一样跟着它的状态走()
    {
        var plot = new Plot();
        Assert.Equal(PlotWork.Clear, PlotWorks.Of(plot.State));

        Assert.True(plot.Clear());
        Assert.Equal(PlotWork.Till, PlotWorks.Of(plot.State));

        Assert.True(plot.Till());
        Assert.Equal(PlotWork.Plant, PlotWorks.Of(plot.State));
    }

    // ── 按住读条 ────────────────────────────────────────────────

    /// <summary>开荒 0.5 秒是 4 帧、锄地 1 秒是 8 帧：按下那一下不动它，读满那一帧才做，在按下的那一格上。</summary>
    [Theory]
    [InlineData(PlotWork.Clear, 4)]
    [InlineData(PlotWork.Till, 8)]
    public void 按下不动_按住到读条满才做_各读各的长短(PlotWork work, int frames)
    {
        var hold = new FieldWorkHold(Config);

        Assert.Equal(FieldWorkStep.None, hold.Press(At(A, work)));
        Assert.True(hold.Reading);
        Assert.Equal(0, hold.Progress);

        Assert.Equal(frames, HoldUntilDone(hold, At(A, work), frames: 20));
    }

    [Fact]
    public void 读条走到哪看得出()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));

        hold.Hold(At(A, PlotWork.Clear), moved: false, Frame);

        Assert.Equal(0.25, hold.Progress);
    }

    /// <summary>满之前松手：这一格不做，一格都没做成，提示要按住，提示的是按下的那一样。</summary>
    [Theory]
    [InlineData(PlotWork.Clear)]
    [InlineData(PlotWork.Till)]
    public void 满之前松手不做_一格都没做成就提示要按住(PlotWork work)
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, work));
        Assert.Equal(0, HoldUntilDone(hold, At(A, work), frames: 3));

        Assert.Equal(new FieldWorkStep(FieldWorkOutcome.Hint, A, work), hold.Release());
        Assert.False(hold.Holding);
        Assert.False(hold.Reading);
    }

    /// <summary>点一下就松手（按下之后一帧都没按着）也一样：那一格不动，提示要按住。</summary>
    [Fact]
    public void 点一下没开荒的格_提示要按住()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));

        Assert.Equal(new FieldWorkStep(FieldWorkOutcome.Hint, A, PlotWork.Clear), hold.Release());
    }

    [Fact]
    public void 当前操作格换了从头算()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));
        Assert.Equal(0, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 3));

        Assert.Equal(FieldWorkStep.None, hold.Hold(At(B, PlotWork.Clear), moved: false, Frame));
        Assert.Equal(0.25, hold.Progress);

        Assert.Equal(3, HoldUntilDone(hold, At(B, PlotWork.Clear), frames: 20));
    }

    /// <summary>人走了、转了身那一帧从零算，不往上加；站定了接着按，再按满才做。</summary>
    [Fact]
    public void 人动了从头算()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));
        Assert.Equal(0, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 3));

        Assert.Equal(FieldWorkStep.None, hold.Hold(At(A, PlotWork.Clear), moved: true, Frame));
        Assert.Equal(0, hold.HeldSeconds);
        Assert.True(hold.Reading);

        Assert.Equal(4, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 20));
    }

    /// <summary>边走边按着：每一帧都动，一格都开不了。</summary>
    [Fact]
    public void 边走边按着一格都开不了()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(FieldWorkStep.None, hold.Hold(At(i % 2 == 0 ? A : B, PlotWork.Clear), moved: true, Frame));
        }
    }

    /// <summary>够不到的格要做的那一样是空的：不走读条，那一圈不画；挪回够得到的同一样的格，从头读。</summary>
    [Fact]
    public void 够不到的格不走读条()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));
        Assert.Equal(0, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 3));

        Assert.Equal(0, HoldUntilDone(hold, new FieldWorkTarget(B, null) { OutOfReach = true }, frames: 20));
        Assert.False(hold.Reading);
        Assert.Equal(0, hold.Progress);

        Assert.Equal(4, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 20));
    }

    /// <summary>按下那一格不在那一片地里：这一次什么都不做，按着挪进够得到的空地也不开，松手也不提示。</summary>
    [Fact]
    public void 按下时不在那一片地里_这一次什么都不做()
    {
        var hold = new FieldWorkHold(Config);

        Assert.Equal(FieldWorkStep.None, hold.Press(new FieldWorkTarget(A, null)));
        Assert.Equal(0, HoldUntilDone(hold, At(B, PlotWork.Clear), frames: 20));
        Assert.Equal(FieldWorkStep.None, hold.Release());
    }

    /// <summary>
    /// 按下那一格在那一片地里，人却够不到：那一格不动，交回离得太远、写一句；按着挪进够得到的空地也不开，松手不再提示要按住。
    /// </summary>
    [Fact]
    public void 按下那一格在地里却够不到_写离得太远_这一次什么都不做()
    {
        var hold = new FieldWorkHold(Config);

        var step = hold.Press(new FieldWorkTarget(A, null) { OutOfReach = true });

        Assert.Equal((FieldWorkOutcome.TooFar, A), (step.Outcome, step.Cell));
        Assert.False(hold.Reading);
        Assert.Equal(0, HoldUntilDone(hold, At(B, PlotWork.Clear), frames: 20));
        Assert.Equal(FieldWorkStep.None, hold.Release());
    }

    /// <summary>
    /// 满了还按着：做成的那一格要做的变成了锄地，不接着锄；挪到另一格没开荒的，接着读条再开；挪到开过没锄的，不动。
    /// 做成过一格，松手不再提示。
    /// </summary>
    [Fact]
    public void 满了还按着_下一格同一样接着读_开荒完的那一格不接着锄()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));
        Assert.Equal(4, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 4));

        Assert.Equal(0, HoldUntilDone(hold, At(A, PlotWork.Till), frames: 20));
        Assert.False(hold.Reading);

        Assert.Equal(4, HoldUntilDone(hold, At(B, PlotWork.Clear), frames: 20));
        Assert.Equal(0, HoldUntilDone(hold, At(B, PlotWork.Till), frames: 20));

        Assert.Equal(FieldWorkStep.None, hold.Release());
    }

    /// <summary>按下时那一格是播、浇、收或清枯株：按下就做，按着挪到没开荒、没锄的格上，不开不锄，松手也不提示。</summary>
    [Theory]
    [InlineData(PlotWork.Plant)]
    [InlineData(PlotWork.Water)]
    [InlineData(PlotWork.Harvest)]
    [InlineData(PlotWork.ClearWithered)]
    public void 点一下的那几样按下就做_按着挪到空地上不开不锄(PlotWork work)
    {
        var hold = new FieldWorkHold(Config);

        Assert.Equal(new FieldWorkStep(FieldWorkOutcome.Tap, A, work), hold.Press(At(A, work)));
        Assert.False(hold.Reading);

        Assert.Equal(0, HoldUntilDone(hold, At(B, PlotWork.Clear), frames: 20));
        Assert.Equal(0, HoldUntilDone(hold, At(B, PlotWork.Till), frames: 20));
        Assert.Equal(0, HoldUntilDone(hold, At(A, work), frames: 20));
        Assert.Equal(FieldWorkStep.None, hold.Release());
    }

    /// <summary>世界停了、输入关了：不做、不提示，这一次按住作废。</summary>
    [Fact]
    public void 打断了不做也不提示()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));
        Assert.Equal(0, HoldUntilDone(hold, At(A, PlotWork.Clear), frames: 3));

        hold.Cancel();

        Assert.False(hold.Holding);
        Assert.False(hold.Reading);
    }

    [Fact]
    public void 没按下就按着或松开_当场报错()
    {
        var hold = new FieldWorkHold(Config);

        Assert.Throws<InvalidOperationException>(() => hold.Hold(At(A, PlotWork.Clear), moved: false, Frame));
        Assert.Throws<InvalidOperationException>(() => hold.Release());
    }

    [Fact]
    public void 一帧的长度为负被拒()
    {
        var hold = new FieldWorkHold(Config);
        hold.Press(At(A, PlotWork.Clear));

        Assert.Throws<ArgumentOutOfRangeException>(() => hold.Hold(At(A, PlotWork.Clear), moved: false, -Frame));
    }

    // ── 配置 ────────────────────────────────────────────────────

    [Fact]
    public void 工程里那一份配置读得进来()
    {
        var config = FieldWorkConfig.Parse(File.ReadAllText(ShippedPath()));

        Assert.True(config.ClearHoldSeconds > 0);
        Assert.True(config.TillHoldSeconds > 0);
    }

    [Theory]
    [InlineData("clearHoldSeconds")]
    [InlineData("tillHoldSeconds")]
    public void 配置缺一格载入被拒并点名(string key)
    {
        var json = JsonNode.Parse(File.ReadAllText(ShippedPath()))!.AsObject();
        Assert.True(json.Remove(key));

        var e = Assert.Throws<JsonException>(() => FieldWorkConfig.Parse(json.ToJsonString()));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void 按住多久不为正被拒(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FieldWorkConfig { ClearHoldSeconds = seconds, TillHoldSeconds = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FieldWorkConfig { ClearHoldSeconds = 1, TillHoldSeconds = seconds });
    }

    [Fact]
    public void 点一下的那几样没有读条_问它当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Config.HoldSecondsOf(PlotWork.Plant));
    }

    private static FieldWorkTarget At(GridCell cell, PlotWork work) => new(cell, work);

    /// <summary>按着、人不动，过这么多帧，交回读满做成的是第几帧（从 1 数）；一直没做成是 0。</summary>
    private static int HoldUntilDone(FieldWorkHold hold, FieldWorkTarget target, int frames)
    {
        for (var i = 1; i <= frames; i++)
        {
            var step = hold.Hold(target, moved: false, Frame);
            if (step.Outcome == FieldWorkOutcome.Done)
            {
                Assert.Equal((target.Cell, target.Work), (step.Cell, (PlotWork?)step.Work));
                return i;
            }

            Assert.Equal(FieldWorkStep.None, step);
        }

        return 0;
    }

    private static string ShippedPath() => Path.Combine(RepoFiles.Root(), "data", "config", "fieldwork.json");
}
