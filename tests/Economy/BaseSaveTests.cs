using System.Text;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>基地那一份正式存档：没有就开新档，有就读回，与场景里那片地对不上、读不出来都当场被拒。</summary>
public class BaseSaveTests
{
    private static readonly CropDefinition Turnip = new()
    {
        Id = "turnip",
        StageDays = [1, 1],
        RegrowFromStage = null,
        Seasons = [Season.Spring],
        SeedItemId = "item_turnip_seed",
        YieldItemId = "item_turnip",
    };

    private static readonly IReadOnlyDictionary<string, CropDefinition> Crops =
        new Dictionary<string, CropDefinition> { [Turnip.Id] = Turnip };

    private static PlotGrid Scene(int x = 2, int y = 3, int width = 3, int height = 2) =>
        PlotGrid.Rectangle(new GridCell(x, y), width, height, PlotState.Tilled);

    /// <summary>开新档时那一份世界：场景里那片地、空背包，委托照测试用的那一份。</summary>
    private static WorldState NewGameOn(PlotGrid scene) => TestWorlds.NewGame(scene.Clone(), TestBags.Empty());

    private static SaveShardRegistry RegistryFor(WorldState newGame)
    {
        var registry = new SaveShardRegistry();
        WorldShards.Register(registry, newGame);
        return registry;
    }

    /// <summary>进那片地是给定那一片的基地：注册与读档交的是同一份开新档的世界，与游戏里一样。</summary>
    private static WorldState Load(string? text, PlotGrid scene)
    {
        var newGame = NewGameOn(scene);
        return BaseSave.LoadOrNew(text, RegistryFor(newGame), Crops, TestCommissions.Content, TestCommissions.Combat, newGame);
    }

    /// <summary>场景里那片地种了一格、日期推到夏季、背包里收了一堆，写成一份存档的文本。</summary>
    private static string SavedOn(PlotGrid scene)
    {
        var world = TestWorlds.On(new GameDate(1, Season.Summer, 4), scene.Clone(), TestBags.Empty());
        world.Plots.Cells.First().Plot.Plant(Turnip);
        Assert.True(world.Bag.TryAdd(TestBags.Turnip, TestBags.ThreeStars, 7));
        return BaseSave.Write(RegistryFor(NewGameOn(scene)), world);
    }

    [Fact]
    public void 没有存档时按开局那一天场景里那片地与空背包开新档()
    {
        var scene = Scene();

        var world = Load(null, scene);

        Assert.Equal(Calendar.StartDate, world.Date);
        Assert.Equal(PlotSnapshot.Of(NewGameOn(scene)), PlotSnapshot.Of(world));
        Assert.NotSame(scene, world.Plots);
        Assert.Equal(world.Bag.SlotCount, world.Bag.EmptySlotCount);
        Assert.Equal(TestCommissions.Config.BoardSize, world.Commissions.Posted.Count);
    }

    /// <summary>开新档交回的是开新档那一份的副本：往新档的背包里放东西、从板上拿走一条，那一份照旧。</summary>
    [Fact]
    public void 开新档的世界与开新档那一份不共用()
    {
        var newGame = NewGameOn(Scene());
        var posted = newGame.Commissions.Posted.Count;

        var world = BaseSave.LoadOrNew(null, RegistryFor(newGame), Crops, TestCommissions.Content, TestCommissions.Combat, newGame);
        Assert.True(world.Bag.TryAdd(TestBags.TurnipSeed, null, 3));
        world.Commissions.Expire(world.Date.Next().Next().Next());

        Assert.Equal(newGame.Bag.SlotCount, newGame.Bag.EmptySlotCount);
        Assert.Empty(world.Commissions.Posted);
        Assert.Equal(posted, newGame.Commissions.Posted.Count);
    }

    [Fact]
    public void 有存档就读回存档里那一天那片地与背包()
    {
        var scene = Scene();

        var world = Load(SavedOn(scene), scene);

        Assert.Equal(new GameDate(1, Season.Summer, 4), world.Date);
        Assert.Equal(PlotState.Planted, world.Plots.Cells.First().Plot.State);
        Assert.Equal(new ItemStack(TestBags.Turnip, TestBags.ThreeStars, 7, 1), world.Bag.Slots[0]);
    }

    [Fact]
    public void 场景里那片地挪过位置时被拒并说清两边各多了哪几格()
    {
        var text = SavedOn(Scene(x: 2));

        var e = Assert.Throws<InvalidDataException>(() => Load(text, Scene(x: 3)));

        Assert.Contains("(5, 3)", e.Message);
        Assert.Contains("(2, 3)", e.Message);
    }

    [Fact]
    public void 场景里那片地改过大小时被拒()
    {
        var text = SavedOn(Scene(width: 3));

        var e = Assert.Throws<InvalidDataException>(() => Load(text, Scene(width: 4)));

        Assert.Contains("(5, 3)", e.Message);
        Assert.Contains("(5, 4)", e.Message);
    }

    [Fact]
    public void 读不出来的存档整份被拒_不开新档()
    {
        var e = Assert.Throws<SaveRejectedException>(() => Load("{ 写坏了", Scene()));

        Assert.Equal(SaveRejection.Unreadable, e.Reason);
    }

    [Fact]
    public void 报得出每个分片各占多少字节()
    {
        var text = SavedOn(Scene());
        string[] ids =
        [
            WorldShards.CalendarId, WorldShards.PlotsId, WorldShards.BagId, WorldShards.StudentBagsId, WorldShards.SeedId, CommissionShard.Id,
            LoadoutShard.Id, WorldShards.WalletId, WorldShards.DebtId, WorldShards.CargoId, WorldShards.EnergyId, SightingShard.Id,
            GrowthShard.Id, WorldShards.ChestsId,
        ];

        var sizes = SaveFile.ShardBytes(text);

        Assert.Equal(ids, sizes.Select(s => s.Id));
        Assert.All(sizes, s => Assert.True(s.Bytes > 0));
        Assert.True(sizes.Sum(s => s.Bytes) < Encoding.UTF8.GetByteCount(text));
    }
}
