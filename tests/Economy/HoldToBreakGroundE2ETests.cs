using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 开荒与锄地按住才做那份需求的端到端：开新档那片地，点一下空地不动、按住到满开荒、再按住到满锄地，点一下播、浇，睡到熟，点一下收；
/// 再走几条失败的路：满之前松手、中途换格、开荒完接着按着、从播种那一格按着挪到空地、手上不是种子。
/// </summary>
/// <remarks>
/// 作物、物品、配置与文本表读的都是工程里那一份（只读不写），按住多久也读工程里那一份，所以这里不写死几秒：按满就是按那么久，
/// 差一帧就是少按一帧。基地那一套搭在 <see cref="BaseSetup"/>，那片地照游戏里一样从未清理起步。
/// 对一格地做事那一下照基地那一片地的做法接（代码仓 src/World/Base/BaseField.cs）：当前操作格要做的那一样照它的状态推，
/// 规则层交回什么就做什么。这里只用规则层、不起引擎；指针在哪一格由用例直接给，读条那一圈与即时提示画出来的样子由作者实机看。
/// </remarks>
public class HoldToBreakGroundE2ETests
{
    private const double Frame = 0.125;

    private static readonly HarvestYieldRule Yield = new(BaseCount: 4, MinWaterFactor: 0.5, MaxWaterFactor: 1.0);
    private static readonly GridCell First = new(4, 2);
    private static readonly GridCell Second = new(5, 2);

    [Fact]
    public void 主路径_点一下空地不动_按住到满开荒_再按住到满锄地_点一下播浇_睡到熟_点一下收()
    {
        var setup = new BaseSetup(rolls: [false], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        var ground = new Ground(setup, world);
        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);

        // 点一下没开荒的那一格：不动它，提示要按住，写的是键鼠上那一句、带着键名。
        ground.Click(First);
        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);
        Assert.Equal([ground.HoldLine(PlotWork.Clear)], ground.Notices);
        Assert.Contains(InputHints.LabelOf(BaseNotices.HoldKey), ground.Notices[0], StringComparison.Ordinal);

        // 按住到满开荒，松手不再提示；再按住到满锄地。
        ground.PressAndHold(First, ground.FramesFor(PlotWork.Clear));
        Assert.Equal(PlotState.Cleared, Plot(world, First).State);
        ground.Release();
        ground.PressAndHold(First, ground.FramesFor(PlotWork.Till));
        Assert.Equal(PlotState.Tilled, Plot(world, First).State);
        ground.Release();
        Assert.Single(ground.Notices);

        // 放一批种子，随身栏第一格是第一样种子：点一下播，再点一下浇。
        Assert.True(world.State.Bag.TryAddAll(TestSeeds.FirstKinds(setup.Crops.Values, CarrySlotBar.SlotCount, setup.Items)));
        var seed = world.State.Bag.Carry[0]!.Value;
        var crop = CropDefinition.BySeed(setup.Crops)[seed.ItemId];
        ground.Click(First);
        Assert.Equal(PlotState.Planted, Plot(world, First).State);
        Assert.Equal(seed.Count - 1, world.State.Bag.Carry[0]?.Count);
        ground.Click(First);
        Assert.True(Plot(world, First).WateredToday);

        // 睡到熟，点一下收：收成进背包，地退回已锄。
        for (var night = 0; night < crop.DaysToFirstRipe; night++)
        {
            Assert.True(setup.Sleep(world).Advanced);
        }

        Assert.Equal(PlotState.Harvestable, Plot(world, First).State);
        ground.Click(First);
        Assert.Equal(PlotState.Tilled, Plot(world, First).State);
        Assert.Contains(
            world.State.Bag.Carry.Concat(world.State.Bag.Slots).OfType<ItemStack>(), s => s.ItemId == crop.YieldItemId);
        Assert.Single(ground.Notices);
    }

    [Fact]
    public void 失败路径_满之前松手那一格不变_提示要按住()
    {
        var (world, ground) = NewGround();

        ground.PressAndHold(First, ground.FramesFor(PlotWork.Clear) - 1);
        ground.Release();

        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);
        Assert.Equal([ground.HoldLine(PlotWork.Clear)], ground.Notices);
    }

    /// <summary>在一格上按到只差一帧，指针挪到旁边那一格没开荒的：那一格从头读，差一帧时两格都没开，再按一帧才开它。</summary>
    [Fact]
    public void 失败路径_中途换格从头算()
    {
        var (world, ground) = NewGround();
        var frames = ground.FramesFor(PlotWork.Clear);

        ground.PressAndHold(First, frames - 1);
        ground.HoldOn(Second, frames - 1);
        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);
        Assert.Equal(PlotState.Uncleared, Plot(world, Second).State);

        ground.HoldOn(Second, 1);
        Assert.Equal(PlotState.Cleared, Plot(world, Second).State);
        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);
    }

    [Fact]
    public void 失败路径_开荒完接着按着不锄()
    {
        var (world, ground) = NewGround();

        ground.PressAndHold(First, ground.FramesFor(PlotWork.Clear));
        ground.HoldOn(First, ground.FramesFor(PlotWork.Till) * 2);

        Assert.Equal(PlotState.Cleared, Plot(world, First).State);
    }

    /// <summary>边走边按着：人一直在动，读条一直从头算，一格都开不了。</summary>
    [Fact]
    public void 失败路径_边走边按着一格都开不了()
    {
        var (world, ground) = NewGround();

        ground.Press(First);
        ground.HoldOn(First, ground.FramesFor(PlotWork.Clear) * 3, moving: true);

        Assert.Equal(PlotState.Uncleared, Plot(world, First).State);
    }

    /// <summary>那一格锄过、手上是种子：按下就播；按着挪到没开荒的格上，不开它。</summary>
    [Fact]
    public void 失败路径_从播种那一格按着挪到空地上不开荒()
    {
        var setup = new BaseSetup(rolls: [], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        var ground = new Ground(setup, world);
        Assert.True(Plot(world, First).Clear() && Plot(world, First).Till());
        Assert.True(world.State.Bag.TryAddAll(TestSeeds.FirstKinds(setup.Crops.Values, CarrySlotBar.SlotCount, setup.Items)));

        ground.Press(First);
        Assert.Equal(PlotState.Planted, Plot(world, First).State);
        ground.HoldOn(Second, ground.FramesFor(PlotWork.Clear) * 2);
        ground.Release();

        Assert.Equal(PlotState.Uncleared, Plot(world, Second).State);
        Assert.Empty(ground.Notices);
    }

    [Fact]
    public void 失败路径_手上不是种子点锄过的地被拒()
    {
        var setup = new BaseSetup(rolls: []);
        var world = setup.NewGame();
        var ground = new Ground(setup, world);
        var crop = setup.Crops.Values.OrderBy(c => c.Id, StringComparer.Ordinal).First();
        Assert.True(world.State.Bag.TryAdd(crop.YieldItemId, Harvesting.StarsOf(world.State.Bag.Items), 1));

        ground.Click(First);

        Assert.Equal(PlotState.Tilled, Plot(world, First).State);
        Assert.Equal([ground.Text[BaseNotices.SowNotASeedKey]], ground.Notices);
    }

    private static (CurrentWorld World, Ground Ground) NewGround()
    {
        var setup = new BaseSetup(rolls: [], initial: PlotState.Uncleared);
        var world = setup.NewGame();
        return (world, new Ground(setup, world));
    }

    private static Plot Plot(CurrentWorld world, GridCell cell) => BaseSetup.PlotAt(world.State, cell);

    /// <summary>
    /// 对一格地做事那个键，照基地那一片地的做法接：交给规则层的按住那一台，交回点一下或读满了就在那一格上做，
    /// 交回要提示就记下那一句。手上是随身栏第一格，用的是键鼠。
    /// </summary>
    private sealed class Ground
    {
        private readonly BaseSetup _setup;
        private readonly CurrentWorld _world;
        private readonly FieldWorkConfig _config;
        private readonly FieldWorkHold _hold;

        public Ground(BaseSetup setup, CurrentWorld world)
        {
            _setup = setup;
            _world = world;
            _config = FieldWorkConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "fieldwork.json")));
            _hold = new FieldWorkHold(_config);
            var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
            Text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        }

        /// <summary>工程里那一份文本表。</summary>
        public TextCatalog Text { get; }

        /// <summary>即时提示那一行写过的每一句，照先后。</summary>
        public List<string> Notices { get; } = [];

        /// <summary>按住这一样要多少帧才满：照工程里那一份配置，一帧 <see cref="Frame"/> 秒。</summary>
        public int FramesFor(PlotWork work) => (int)Math.Ceiling(_config.HoldSecondsOf(work) / Frame);

        /// <summary>这一样没按住时那一句。</summary>
        public string HoldLine(PlotWork work) => BaseNotices.ForHold(work, InputDeviceKind.KeyboardMouse, Text);

        public void Press(GridCell cell) => Apply(_hold.Press(Target(cell)));

        /// <summary>按着，指针在这一格，过这么多帧。</summary>
        public void HoldOn(GridCell cell, int frames, bool moving = false)
        {
            for (var i = 0; i < frames; i++)
            {
                Apply(_hold.Hold(Target(cell), moving, Frame));
            }
        }

        public void PressAndHold(GridCell cell, int frames)
        {
            Press(cell);
            HoldOn(cell, frames);
        }

        public void Release() => Apply(_hold.Release());

        /// <summary>点一下：按下就松开，中间一帧都没按着。</summary>
        public void Click(GridCell cell)
        {
            Press(cell);
            Release();
        }

        private FieldWorkTarget Target(GridCell cell) =>
            _world.State.Plots.TryGet(cell, out var plot) ? new(cell, PlotWorks.Of(plot.State)) : new(cell, null);

        private void Apply(FieldWorkStep step)
        {
            switch (step.Outcome)
            {
                case FieldWorkOutcome.Tap or FieldWorkOutcome.Done:
                    Do(BaseSetup.PlotAt(_world.State, step.Cell), step.Work);
                    break;
                case FieldWorkOutcome.Hint:
                    Notices.Add(HoldLine(step.Work));
                    break;
            }
        }

        private void Do(Plot plot, PlotWork work)
        {
            switch (work)
            {
                case PlotWork.Clear:
                    Assert.True(plot.Clear());
                    break;
                case PlotWork.Till:
                    Assert.True(plot.Till());
                    break;
                case PlotWork.Plant:
                    var planted = Planting.TryPlantFromBag(plot, _world.State.Bag, 0, CropDefinition.BySeed(_setup.Crops).GetValueOrDefault);
                    if (BaseNotices.ForSowing(planted, Text) is { } line)
                    {
                        Notices.Add(line);
                    }

                    break;
                case PlotWork.Water:
                    Assert.True(plot.Water());
                    break;
                case PlotWork.Harvest:
                    var crop = _setup.Crops[plot.CropId!];
                    Assert.Equal(HarvestStatus.Stored, Harvesting.ByProtagonist(plot, crop, Yield, _world.State.Bag).Status);
                    break;
                case PlotWork.ClearWithered:
                    Assert.True(plot.ClearWithered());
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(work), work, "对一格地多了一样要做的事");
            }
        }
    }
}
