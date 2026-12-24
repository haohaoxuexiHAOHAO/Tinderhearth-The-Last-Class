using System.Reflection;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>日历、那片地与主角背包那几个分片：存进去读出来一样、读的先后不影响结果、记得矛盾时点名哪一格。</summary>
/// <remarks>作物的阶段天数与荒置天数、背包网格多大、随身栏几格都是测试用值，改它们不该让任何一条失败。</remarks>
public class WorldShardsTests
{
    private const int FallowDays = 7;

    /// <summary>现在配置的网格几格宽、几格高，随身栏几格。</summary>
    private const int GridWidth = 4;
    private const int GridHeight = 3;
    private const int CarryCells = 3;

    /// <summary>改成网格之前那一版的存档版本号：背包那一片一格一项，随身栏是开头那几格。</summary>
    private const int FlatBagVersion = 2;

    /// <summary>还没有背包那一片的那一版存档。</summary>
    private const int BeforeBagShard = 1;

    /// <summary>还没有世界种子与委托那两片的那一版存档。</summary>
    private const int BeforeCommissionShards = 3;

    /// <summary>还没有每个人上一趟带的技能那一片的那一版存档。</summary>
    private const int BeforeLoadoutShard = 4;

    /// <summary>还没有钱包与债那两片的那一版存档。</summary>
    private const int BeforeMoneyShards = 5;

    /// <summary>还没有货物箱那一片的那一版存档。</summary>
    private const int BeforeCargoShard = 6;

    /// <summary>还没有精力那一片的那一版存档。</summary>
    private const int BeforeEnergyShard = 7;

    /// <summary>还没有图鉴那一片（见过哪一种敌人放过哪个技能）的那一版存档。</summary>
    private const int BeforeSightingShard = 8;

    /// <summary>还没有成长那一片（每个人练到了哪）的那一版存档。</summary>
    private const int BeforeGrowthShard = 9;

    /// <summary>变异还是品质的一个值的那一版存档：变异出来的那一种还记成原来那一种、变异品质。</summary>
    private const int BeforeMutatedItems = 10;

    /// <summary>品质还是档位标识的那一版存档：每一堆记的是品质那一档的标识，不是几颗星。</summary>
    private const int BeforeStars = 11;

    /// <summary>那几版存档里变异品质记成的值。这是旧存档里写着的字，不随现在的品质改。</summary>
    private const string OldMutatedQuality = "mutated";

    /// <summary>那几版存档里日常那一档记成的值，读进来是 1 星。</summary>
    private const string OldCommonQuality = "common";

    /// <summary>占 2×2、一堆只放 1 件、无品质的一样东西：网格里的一堆不只占一格时，位置读写才真的被核到。</summary>
    private const string Crate = "item_crate";

    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [
            .. TestBags.Items.Items.Values,
            TestBags.Items.Items[TestBags.TurnipSeed] with { Id = Crate, Footprint = new() { Width = 2, Height = 2 }, StackLimit = 1 },
        ],
        TestBags.Items.Categories.Values,
        TestBags.Items.Rarities,
        TestBags.Items.Stars,
        name => name.Split(' ')[0]);

    private static readonly CropDefinition Turnip = new()
    {
        Id = "turnip",
        StageDays = [1, 1],
        RegrowFromStage = null,
        Seasons = [Season.Spring],
        SeedItemId = "item_turnip_seed",
        YieldItemId = "item_turnip",
    };

    /// <summary>能反复收的：收完退回第 1 阶段再长。</summary>
    private static readonly CropDefinition Berry = new()
    {
        Id = "berry",
        StageDays = [1, 2, 1],
        RegrowFromStage = 1,
        Seasons = [Season.Spring, Season.Summer],
        SeedItemId = "item_berry_seed",
        YieldItemId = "item_berry",
    };

    private static readonly IReadOnlyDictionary<string, CropDefinition> Crops =
        new Dictionary<string, CropDefinition> { [Turnip.Id] = Turnip, [Berry.Id] = Berry };

    private static readonly HarvestYieldRule Yield = new(BaseCount: 10, MinWaterFactor: 0.5, MaxWaterFactor: 1.0);

    /// <summary>开新档时的背包：空的，现在配置的网格与随身栏那么大。</summary>
    private static Bag NewGameBag() => NewGameBag(GridWidth, GridHeight, CarryCells);

    private static Bag NewGameBag(int width, int height, int carryCells) => new(width, height, carryCells, Items);

    /// <summary>
    /// 一片 3×3 的地，左上角在 (-1, 2)。按行：在长且浇过、待收且变异、收过一茬又在长且浇过；
    /// 枯死、荒置了一天、未清理；可耕、空着的已锄、待收没变异。
    /// 背包：随身栏是一堆 1 星变异芜菁、一个空格、一堆种子；4×3 的网格里 (0, 0) 一堆 3 星芜菁，(1, 0) 一个箱子盖住往右下的 2×2，
    /// (3, 1) 一堆种子，(2, 2) 又一堆 1 星变异芜菁。货物箱：一堆种子、一堆 1 星变异芜菁、又一堆种子。
    /// 变异出来的那几堆都是 1 星：变异还是品质的一个值的那几版存档里，它们读进来就是 1 星，读回来才比得了。
    /// 成长：学生 b 练到 3 级、这一级攒了 40 点经验，四项里分过两项、还剩 1 点属性点与 1 点战斗天赋点；学生 a 升过一级、点还没分。
    /// </summary>
    private static WorldState BusyWorld()
    {
        var p = new List<Plot>
        {
            new(PlotState.Tilled), new(PlotState.Tilled), new(PlotState.Tilled),
            new(PlotState.Tilled), new(PlotState.Tilled), new(PlotState.Uncleared),
            new(PlotState.Cleared), new(PlotState.Tilled), new(PlotState.Tilled),
        };

        p[0].Plant(Turnip);
        p[0].Water();

        p[1].Plant(Turnip);
        p[1].Water();
        GrowDays(p[1], Turnip, Turnip.DaysToFirstRipe, mutate: true);

        p[2].Plant(Berry);
        GrowDays(p[2], Berry, Berry.DaysToFirstRipe, mutate: false);
        p[2].TryHarvest(Berry, Yield, out _);
        p[2].Water();
        GrowDays(p[2], Berry, 1, mutate: false);
        p[2].Water();

        p[3].Plant(Turnip);
        p[3].ApplySeasonChange(Turnip, Season.Summer);

        p[4].AdvanceDay(null, FallowDays, () => false);

        p[8].Plant(Berry);
        GrowDays(p[8], Berry, Berry.DaysToFirstRipe, mutate: false);

        var anchors = new ItemStack?[GridWidth * GridHeight];
        anchors[Cell(0, 0)] = new ItemStack(TestBags.Turnip, TestBags.ThreeStars, 20, 3);
        anchors[Cell(1, 0)] = new ItemStack(Crate, null, 1, 5);
        anchors[Cell(3, 1)] = new ItemStack(TestBags.TurnipSeed, null, 5, 1);
        anchors[Cell(2, 2)] = new ItemStack(TestBags.MutatedTurnip, TestBags.OneStar, 4, 6);
        var bag = Bag.Restore(
            [new ItemStack(TestBags.MutatedTurnip, TestBags.OneStar, 3, 2), null, new ItemStack(TestBags.TurnipSeed, null, 12, 4)],
            GridWidth,
            GridHeight,
            anchors,
            Items);

        var board = CommissionBoard.Restore(
        [
            new PostedCommission(TestCommissions.HardA, new GameDate(2, Season.Summer, 16), "busy"),
            new PostedCommission(TestCommissions.Free, new GameDate(2, Season.Summer, 17), "plain"),
        ]);
        return new WorldState(
            new GameDate(2, Season.Summer, 17),
            PlotGrid.FromRows(new GridCell(-1, 2), 3, 3, p),
            bag,
            commissions: board,
            rating: new AdventureRating(57),
            seed: -12345,
            wallet: new Wallet(12345),
            debt: new Debt(principalCopper: 54321, interestCopper: 678),
            lastBasicAttacks: new Dictionary<string, string>
            {
                [CharacterDefinition.ProtagonistId] = TestCommissions.Bow.Id,
                ["a"] = TestBattles.BasicAttack.Id,
            },
            cargo: CargoBox.Restore(
                [new(TestBags.TurnipSeed, null, 20), new(TestBags.MutatedTurnip, TestBags.OneStar, 2), new(TestBags.TurnipSeed, null, 3)],
                Items),
            sightings: SkillSightings.Restore([("b", TestCommissions.Bow.Id), ("a", TestBattles.BasicAttack.Id)]),
            growth: PartyGrowth.Restore(
            [
                ("b", new CharacterGrowth
                {
                    Level = 3,
                    Experience = 40,
                    UnspentAttributePoints = 1,
                    Allocated = CharacterAttributes.Zero with { Strength = 2, Constitution = 1 },
                    UnspentCombatTalentPoints = 1,
                }),
                ("a", new CharacterGrowth
                {
                    Level = 2,
                    Experience = 0,
                    UnspentAttributePoints = 2,
                    Allocated = CharacterAttributes.Zero,
                    UnspentCombatTalentPoints = 1,
                }),
            ]));
    }

    /// <summary>现在配置的网格里 (x, y) 那一格的格号。</summary>
    private static int Cell(int x, int y) => (y * GridWidth) + x;

    /// <summary>网格里每一堆和它左上角那一格的 (列, 行)，从上到下、从左到右：与网格多宽无关，宽窄不同的两个背包也比得了。</summary>
    private static List<(int X, int Y, ItemStack Stack)> StacksByPosition(Bag bag) =>
    [
        .. bag.Slots
            .Select((stack, cell) => (Stack: stack, Cell: cell))
            .Where(s => s.Stack is not null)
            .Select(s => (s.Cell % bag.GridWidth, s.Cell / bag.GridWidth, s.Stack!.Value)),
    ];

    private static void GrowDays(Plot plot, CropDefinition crop, int days, bool mutate)
    {
        for (var i = 0; i < days; i++)
        {
            plot.AdvanceDay(crop, FallowDays, () => mutate);
        }
    }

    /// <summary>把一份存档的文本拆成按标识给的分片，与读档时交给各持有者的是同一个形状。</summary>
    private static Dictionary<string, JsonObject> ShardsOf(string text) =>
        JsonNode.Parse(text)![SaveFile.ShardsKey]!.AsObject().ToDictionary(p => p.Key, p => p.Value!.AsObject());

    private static SaveShardRegistry RegistryFor(PlotGrid plots)
    {
        var registry = new SaveShardRegistry();
        WorldShards.Register(registry, TestWorlds.NewGame(plots.Clone(), NewGameBag()));
        return registry;
    }

    private static string FormalSaveOf(WorldState world) =>
        SaveFile.WriteFormalSave(RegistryFor(world.Plots), WorldShards.Write(world));

    private static void AssertSameWorld(WorldState expected, WorldState actual)
    {
        Assert.Equal(expected.Date, actual.Date);
        Assert.Equal(
            (expected.Plots.Origin, expected.Plots.Width, expected.Plots.Height),
            (actual.Plots.Origin, actual.Plots.Width, actual.Plots.Height));
        Assert.Equal(PlotSnapshot.Of(expected), PlotSnapshot.Of(actual));
        Assert.Equal(expected.Bag.Carry, actual.Bag.Carry);
        Assert.Equal((expected.Bag.GridWidth, expected.Bag.GridHeight), (actual.Bag.GridWidth, actual.Bag.GridHeight));
        Assert.Equal(expected.Bag.Slots, actual.Bag.Slots);
        Assert.Equal(expected.Commissions.Posted, actual.Commissions.Posted);
        Assert.Equal(expected.Rating, actual.Rating);
        Assert.Equal(expected.Seed, actual.Seed);
        Assert.Equal(
            expected.LastBasicAttacks.OrderBy(p => p.Key, StringComparer.Ordinal),
            actual.LastBasicAttacks.OrderBy(p => p.Key, StringComparer.Ordinal));
        Assert.Equal(expected.Wallet.Copper, actual.Wallet.Copper);
        Assert.Equal(
            (expected.Debt.PrincipalCopper, expected.Debt.InterestCopper), (actual.Debt.PrincipalCopper, actual.Debt.InterestCopper));
        Assert.Equal(expected.Cargo.Stacks, actual.Cargo.Stacks);
        Assert.Equal(expected.UpLateLastNight, actual.UpLateLastNight);
        Assert.Equal(expected.Sightings.Pairs, actual.Sightings.Pairs);
        Assert.Equal(expected.Growth.Recorded, actual.Growth.Recorded);
    }

    [Fact]
    public void 日历地块与背包存进去读出来完全一致()
    {
        var world = BusyWorld();

        var back = WorldShards.Read(ShardsOf(FormalSaveOf(world)), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        AssertSameWorld(world, back);
        Assert.Contains(back.Plots.Cells, c => c.Plot.Mutated);
        Assert.Contains(back.Plots.Cells, c => c.Plot.WateredToday);
        Assert.Null(back.Bag.Carry[1]);
        Assert.Equal(TestBags.MutatedTurnip, back.Bag.Carry[0]?.ItemId);
        Assert.Equal(Crate, back.Bag.Slots[Cell(1, 0)]?.ItemId);
        Assert.False(back.Bag.CanAdd(Crate, null, 1));
    }

    /// <summary>读回来之后再进东西，序号接着各堆里最大的那个往后排，不从头数。</summary>
    [Fact]
    public void 读回来的背包序号接着往后排()
    {
        var back = WorldShards.Read(ShardsOf(FormalSaveOf(BusyWorld())), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.True(back.Bag.TryAdd(TestBags.TurnipSeed, null, 1));

        Assert.Equal(7, back.Bag.Carry[2]?.AcquiredSequence);
    }

    /// <summary>
    /// 接着排的那个序号是从各堆算出来的，不是另存的一格：改掉存档里一堆的序号再读回来，新进的东西跟着排到它后面。
    /// 另存一格的实现过不了这一条（设计仓 design/存档系统.md 的「派生量」一节）。
    /// </summary>
    [Fact]
    public void 改了存档里一堆的序号新进的东西跟着排到它后面()
    {
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        bag["gridAcquired"]![0] = 40;

        var back = WorldShards.ReadBag(bag, NewGameBag());
        Assert.True(back.TryAdd(TestBags.TurnipSeed, null, 1));

        Assert.Equal(41, back.Carry[2]?.AcquiredSequence);
    }

    /// <summary>分片按什么先后交进来、分片里各格按什么先后写，读出来都一样。</summary>
    [Fact]
    public void 分片按逆序与乱序读结果一致()
    {
        var world = BusyWorld();
        var shards = WorldShards.Write(world);
        var reversed = shards.Reverse().ToDictionary(p => p.Key, p => p.Value);
        var shuffledFields = shards.ToDictionary(
            p => p.Key,
            p => new JsonObject([.. p.Value.Reverse().Select(f => KeyValuePair.Create(f.Key, f.Value?.DeepClone()))]));

        var forward = WorldShards.Read(shards, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        AssertSameWorld(forward, WorldShards.Read(reversed, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));
        AssertSameWorld(forward, WorldShards.Read(shuffledFields, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));
        Assert.NotEqual(shards.Keys, reversed.Keys);
    }

    /// <summary>给地块加一项状态而不存它，这一条失败：那一项会在读档之后悄悄回到初始值。</summary>
    [Fact]
    public void 地块分片存的正是一格地的全部状态()
    {
        static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];
        var plotProperties = typeof(Plot).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToList();
        var recordProperties = typeof(PlotRecord).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

        Assert.Equal(plotProperties.Order(), recordProperties.Order());
        Assert.Equal(plotProperties.Select(CamelCase).Order(), WorldShards.PlotStateKeys.Order());
        Assert.Equal(
            WorldShards.PlotLayoutKeys.Concat(WorldShards.PlotStateKeys).Order(),
            WorldShards.WritePlots(BusyWorld().Plots).Select(p => p.Key).Order());
    }

    /// <summary>
    /// 给一堆加一项而不存它，这一条失败：那一项会在读档之后悄悄回到初始值。随身栏每一格是一堆的那几项，网格里每一堆再加
    /// 左上角在第几列、第几行。分片里也只有这几串与网格多大：接着排的序号由它们算得出来，另存一格这一条也失败。
    /// </summary>
    [Fact]
    public void 背包分片存的正是一堆的全部字段()
    {
        string[] stackFields = ["ItemId", "Stars", "Count", "AcquiredSequence"];
        const int positionFields = 2;
        var stackProperties = typeof(ItemStack).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

        Assert.Equal(stackFields.Order(), stackProperties.Order());
        Assert.Equal(stackFields.Length, WorldShards.BagCarryKeys.Count);
        Assert.Equal(stackFields.Length + positionFields, WorldShards.BagGridStackKeys.Count);
        Assert.Equal(
            WorldShards.BagCarryKeys.Concat(WorldShards.BagGridSizeKeys).Concat(WorldShards.BagGridStackKeys).Order(),
            WorldShards.WriteBag(BusyWorld().Bag).Select(p => p.Key).Order());
    }

    /// <summary>给货物箱里的一堆加一项而不存它，这一条失败：那一项会在读档之后悄悄没了。</summary>
    [Fact]
    public void 货物箱分片存的正是一堆的全部字段()
    {
        static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];
        var stackProperties = typeof(CargoStack).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

        Assert.Equal(stackProperties.Select(CamelCase).Order(), WorldShards.CargoKeys.Order());
        Assert.Equal(WorldShards.CargoKeys.Order(), WorldShards.WriteCargo(BusyWorld().Cargo).Select(p => p.Key).Order());
    }

    [Fact]
    public void 一份世界写的正是日历地块背包种子任务系统经济精力图鉴与成长那几个分片()
    {
        string[] expected =
        [
            WorldShards.CalendarId, WorldShards.PlotsId, WorldShards.BagId, WorldShards.SeedId, CommissionShard.Id, LoadoutShard.Id,
            WorldShards.WalletId, WorldShards.DebtId, WorldShards.CargoId, WorldShards.EnergyId, SightingShard.Id, GrowthShard.Id,
        ];

        Assert.Equal(expected, WorldShards.Write(BusyWorld()).Keys);
    }

    [Theory]
    [InlineData("空地带着作物标识", "(1, 3)")]
    [InlineData("计数为负", "(0, 3)")]
    [InlineData("阶段超出那种作物的阶段数", "(-1, 2)")]
    [InlineData("在长的作物记着变异", "(-1, 2)")]
    [InlineData("认不出的状态", "(0, 4)")]
    [InlineData("一串的项数不对", "「stage」")]
    public void 一格地记的几项彼此矛盾时被拒并点名哪一格(string broken, string named)
    {
        var plots = WorldShards.WritePlots(BusyWorld().Plots);
        switch (broken)
        {
            case "空地带着作物标识":
                plots["cropId"]![5] = "turnip";
                break;
            case "计数为负":
                plots["daysFallow"]![4] = -1;
                break;
            case "阶段超出那种作物的阶段数":
                plots["stage"]![0] = Turnip.RipeStage + 3;
                break;
            case "在长的作物记着变异":
                plots["mutated"]![0] = true;
                break;
            case "认不出的状态":
                plots["state"]![7] = "Flooded";
                break;
            case "一串的项数不对":
                plots["stage"]!.AsArray().RemoveAt(8);
                break;
        }

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadPlots(plots, Crops));

        Assert.Contains(named, e.Message);
    }

    /// <summary>有几处读不出来就报几处，不是撞到第一处就停。</summary>
    [Fact]
    public void 几格同时读不出来时一次全报()
    {
        var plots = WorldShards.WritePlots(BusyWorld().Plots);
        plots["cropId"]![5] = "turnip";
        plots["daysFallow"]![4] = -1;

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadPlots(plots, Crops));

        Assert.Contains("(1, 3)", e.Message);
        Assert.Contains("(0, 3)", e.Message);
    }

    [Fact]
    public void 地里那种作物找不到定义时被拒并点名哪一格与哪个标识()
    {
        var onlyTurnip = new Dictionary<string, CropDefinition> { [Turnip.Id] = Turnip };

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.ReadPlots(WorldShards.WritePlots(BusyWorld().Plots), onlyTurnip));

        Assert.Contains(Berry.Id, e.Message);
        Assert.Contains("(1, 2)", e.Message);
        Assert.Contains("(1, 4)", e.Message);
    }

    /// <summary>存档里有物品定义里找不到的标识：被拒，点名哪一格、哪个标识。网格里的一堆写成它左上角那一格的 (列, 行)。</summary>
    [Theory]
    [InlineData("carryItemId", 0, "随身栏第 1 格")]
    [InlineData("gridItemId", 2, "网格 (3, 1)")]
    public void 背包里认不出的物品被拒并点名哪一格与哪个标识(string key, int index, string named)
    {
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        bag[key]![index] = "item_ghost";

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(bag, NewGameBag()));

        Assert.Contains($"{named}：物品「item_ghost」不在册", e.Message);
    }

    /// <summary>存档里的网格比现在配置的宽或高：被拒，说清两边各多大。多出来的那一片没有地方放，而任何入口都不自动丢弃。</summary>
    [Theory]
    [InlineData(GridWidth - 1, GridHeight)]
    [InlineData(GridWidth, GridHeight - 1)]
    public void 存档里的网格比配置宽或高就被拒并说清两边各多大(int width, int height)
    {
        var saved = WorldShards.WriteBag(BusyWorld().Bag);

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(saved, NewGameBag(width, height, CarryCells)));

        Assert.Contains($"记的网格是 {GridWidth}×{GridHeight}", e.Message);
        Assert.Contains($"现在配置的网格是 {width}×{height}", e.Message);
    }

    /// <summary>
    /// 存档里的网格比现在配置的小（升了一级）：读得进来，每一堆还在原来那一列那一行，箱子照样盖着它那一块，新多出来的格空着。
    /// 照格号搬过去的实现过不了这一条：网格变宽之后，同一个格号是另一列另一行。
    /// </summary>
    [Fact]
    public void 存档里的网格比配置小就照现在的大小读_每一堆还在原来那一列那一行()
    {
        var world = BusyWorld();
        var bigger = NewGameBag(GridWidth + 2, GridHeight + 1, CarryCells);

        var back = WorldShards.ReadBag(WorldShards.WriteBag(world.Bag), bigger);

        Assert.Equal((bigger.GridWidth, bigger.GridHeight), (back.GridWidth, back.GridHeight));
        Assert.Equal(StacksByPosition(world.Bag), StacksByPosition(back));
        Assert.Equal(world.Bag.Carry, back.Carry);
        Assert.Equal(bigger.SlotCount - world.Bag.SlotCount + world.Bag.EmptySlotCount, back.EmptySlotCount);
    }

    /// <summary>存档里的随身栏比现在的格数多：被拒，说清两边各几格。</summary>
    [Fact]
    public void 存档里的随身栏比现在的格数多就被拒并说清两边各几格()
    {
        var saved = WorldShards.WriteBag(BusyWorld().Bag);

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.ReadBag(saved, NewGameBag(GridWidth, GridHeight, CarryCells - 1)));

        Assert.Contains($"随身栏有 {CarryCells} 格", e.Message);
        Assert.Contains($"只有 {CarryCells - 1} 格", e.Message);
    }

    /// <summary>存档里的随身栏比现在的格数少：读得进来，原来那几格不动，后面补空格。</summary>
    [Fact]
    public void 存档里的随身栏比现在的格数少就在后面补空格()
    {
        var world = BusyWorld();

        var back = WorldShards.ReadBag(WorldShards.WriteBag(world.Bag), NewGameBag(GridWidth, GridHeight, CarryCells + 2));

        Assert.Equal([.. world.Bag.Carry, null, null], back.Carry);
        Assert.Equal(world.Bag.Slots, back.Slots);
    }

    /// <summary>
    /// 随身栏六格时存的档读进游戏里现在的随身栏（<see cref="CarrySlotBar.SlotCount"/>，不是本类的测试用值）：前六格照旧，后面空着。
    /// </summary>
    [Fact]
    public void 随身栏六格时存的档读进现在的随身栏_前六格照旧_后面空着()
    {
        ItemStack?[] six =
        [
            new ItemStack(TestBags.MutatedTurnip, TestBags.OneStar, 3, 2), null, null, null, null,
            new ItemStack(TestBags.TurnipSeed, null, 12, 4),
        ];
        var old = Bag.Restore(six, GridWidth, GridHeight, new ItemStack?[GridWidth * GridHeight], Items);

        var back = WorldShards.ReadBag(WorldShards.WriteBag(old), NewGameBag(GridWidth, GridHeight, CarrySlotBar.SlotCount));

        Assert.Equal(CarrySlotBar.SlotCount, back.CarryCount);
        Assert.Equal(six, back.Carry.Take(six.Length));
        Assert.All(back.Carry.Skip(six.Length), slot => Assert.Null(slot));
    }

    /// <summary>随身栏的空格却记着件数、几颗星或序号：被拒，点名哪一格。</summary>
    [Theory]
    [InlineData("carryCount", "3")]
    [InlineData("carryStars", "1")]
    [InlineData("carryAcquired", "1")]
    public void 空格却记着东西就被拒并点名(string key, string valueJson)
    {
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        bag[key]![1] = JsonNode.Parse(valueJson);

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(bag, NewGameBag()));

        Assert.Contains("随身栏第 2 格是空格", e.Message);
    }

    /// <summary>
    /// 一堆的件数超过那种物品的堆上限、几颗星与物品带不带品质对不上或不在范围里、或者序号不为正：被拒，点名哪一格。
    /// </summary>
    [Theory]
    [InlineData("gridCount", 0, "21", "网格 (0, 0)")]
    [InlineData("gridCount", 1, "2", "网格 (1, 0)")]
    [InlineData("gridStars", 0, "null", "网格 (0, 0)")]
    [InlineData("gridStars", 0, "11", "网格 (0, 0)")]
    [InlineData("gridStars", 2, "1", "网格 (3, 1)")]
    [InlineData("carryStars", 0, "null", "随身栏第 1 格")]
    [InlineData("carryStars", 0, "0", "随身栏第 1 格")]
    [InlineData("gridAcquired", 2, "0", "网格 (3, 1)")]
    [InlineData("carryAcquired", 2, "0", "随身栏第 3 格")]
    public void 一堆记得与物品定义对不上就被拒并点名(string key, int index, string valueJson, string named)
    {
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        bag[key]![index] = JsonNode.Parse(valueJson);

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(bag, NewGameBag()));

        Assert.Contains($"{named}：", e.Message);
    }

    /// <summary>随身栏几格、网格里几堆各取种类那一串的项数：别的哪一串长短不一样，被拒并点名那一串。</summary>
    [Theory]
    [InlineData("carryCount")]
    [InlineData("gridCount")]
    [InlineData("gridY")]
    public void 背包几串不一样长就被拒并点名哪一串(string key)
    {
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        bag[key]!.AsArray().RemoveAt(0);

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(bag, NewGameBag()));

        Assert.Contains($"「{key}」", e.Message);
    }

    /// <summary>
    /// 网格里一堆的位置记坏了：左上角不在存档里那张网格里、两堆的左上角在同一格、没有物品标识、压着另一堆、往右下出了网格。
    /// 被拒，点名哪一堆。前三样是读的时候查的、点名第几堆；后两样要摆起来才看得出，点名它左上角那一格。
    /// </summary>
    [Theory]
    [InlineData("左上角在网格右边外面", "网格里第 3 堆（「item_turnip_seed」）的左上角 (4, 1) 不在存档里 4×3 的网格里")]
    [InlineData("左上角在网格上边外面", "网格里第 3 堆（「item_turnip_seed」）的左上角 (3, -1) 不在存档里 4×3 的网格里")]
    [InlineData("两堆的左上角在同一格", "网格里第 4 堆（「item_turnip_mutated」）与第 3 堆（「item_turnip_seed」）的左上角都在 (3, 1)")]
    [InlineData("没有物品标识", "网格里第 3 堆没有物品标识")]
    [InlineData("压着另一堆", "网格 (2, 1)：「item_turnip_mutated」与左上角在 (1, 0) 的「item_crate」压在一起")]
    [InlineData("往右下出了网格", "网格 (3, 0)：「item_crate」占 2×2 格，从这里往右下摆出了 4×3 的网格")]
    public void 网格里一堆的位置记坏了就被拒并点名哪一堆(string broken, string named)
    {
        // 网格里那几堆按左上角从上到下、从左到右写：第 1 堆 (0, 0) 芜菁、第 2 堆 (1, 0) 箱子、第 3 堆 (3, 1) 种子、第 4 堆 (2, 2) 变异芜菁。
        var bag = WorldShards.WriteBag(BusyWorld().Bag);
        switch (broken)
        {
            case "左上角在网格右边外面":
                bag["gridX"]![2] = GridWidth;
                break;
            case "左上角在网格上边外面":
                bag["gridY"]![2] = -1;
                break;
            case "两堆的左上角在同一格":
                bag["gridX"]![3] = 3;
                bag["gridY"]![3] = 1;
                break;
            case "没有物品标识":
                bag["gridItemId"]![2] = null;
                break;
            case "压着另一堆":
                bag["gridY"]![3] = 1;
                break;
            case "往右下出了网格":
                bag["gridX"]![1] = 3;
                break;
        }

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.ReadBag(bag, NewGameBag()));

        Assert.Contains(named, e.Message);
    }

    [Fact]
    public void 日历记的不是日历上的一天时被拒()
    {
        JsonObject[] broken =
        [
            new() { ["year"] = 0, ["season"] = "Spring", ["day"] = 1 },
            new() { ["year"] = 1, ["season"] = "Spring", ["day"] = Calendar.DaysPerSeason + 1 },
            new() { ["year"] = 1, ["season"] = "Monsoon", ["day"] = 1 },
            new() { ["year"] = 1, ["season"] = "Spring" },
            new() { ["year"] = "一", ["season"] = "Spring", ["day"] = 1 },
        ];

        Assert.All(broken, shard => Assert.Throws<InvalidDataException>(() => WorldShards.ReadCalendar(shard)));
    }

    [Fact]
    public void 缺一个分片时被拒并点名它()
    {
        var calendarOnly = new Dictionary<string, JsonObject> { [WorldShards.CalendarId] = WorldShards.WriteCalendar(Calendar.StartDate) };

        var e = Assert.Throws<InvalidDataException>(() => WorldShards.Read(calendarOnly, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));

        Assert.Contains(WorldShards.PlotsId, e.Message);
    }

    /// <summary>
    /// 注册之后交进去的那一份世界再怎么变，默认值也还是注册那一刻的：地是起始状态，背包是开新档时那个空背包，
    /// 委托板是开局那一天补满的那一块，冒险评级在开局那一档，种子是开新档那一个，钱包里是起始资金，债是本金。
    /// </summary>
    [Fact]
    public void 几个分片的存档默认值就是开新档时那一份()
    {
        var scene = PlotGrid.Rectangle(new GridCell(4, 5), width: 2, height: 3, PlotState.Tilled);
        var newGame = TestWorlds.NewGame(scene.Clone(), NewGameBag());
        string[] ids =
        [
            WorldShards.CalendarId, WorldShards.PlotsId, WorldShards.BagId, WorldShards.SeedId, CommissionShard.Id, LoadoutShard.Id,
            WorldShards.WalletId, WorldShards.DebtId, WorldShards.CargoId, WorldShards.EnergyId, SightingShard.Id, GrowthShard.Id,
        ];

        var registered = TestWorlds.NewGame(scene.Clone(), NewGameBag());
        var registry = new SaveShardRegistry();
        WorldShards.Register(registry, registered);
        registered.Plots.Cells.First().Plot.Plant(Turnip);
        registered.Commissions.Expire(Calendar.StartDate.Next().Next().Next());
        Assert.True(registered.Wallet.TrySpend(1));
        registered.Cargo.Deliver(TestBags.TurnipSeed, null, 1, Items);
        var fromDefaults = WorldShards.Read(registry.Shards.ToDictionary(s => s.Id, s => s.Default()), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.Equal(ids, registry.Shards.Select(s => s.Id));
        Assert.All(registry.Shards, s => Assert.Equal(SaveSide.FormalSave, s.Side));
        AssertSameWorld(newGame, fromDefaults);
    }

    /// <summary>
    /// 现在几点与用掉的精力不进存档：存档只在睡觉时写，那时精力已经回满，读回来就是醒来那一刻。分片照旧是那几个，
    /// 由「一份世界写的正是日历地块背包种子任务系统经济精力图鉴与成长那几个分片」那一条钉着。
    /// </summary>
    [Fact]
    public void 时刻与用掉的精力不进存档_读回来是醒来那一刻()
    {
        var config = TestEnergy.Config;
        var jin = TestCharacters.Definition("jin", constitution: 5);
        var world = BusyWorld();
        world.AdvanceHours(5);
        world.SpendEnergy(jin, 12, config);

        var back = WorldShards.Read(ShardsOf(FormalSaveOf(world)), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.Equal(ClockTime.Wake, back.Time);
        Assert.Equal(config.CapOf(jin.Attributes, upLateLastNight: false), back.EnergyLeftOf(jin, config));
    }

    /// <summary>
    /// 还没有每个人上一趟带的技能那一片的那一版存档：读进来谁都还没出过征，下一趟准备页上带角色定义上写的那一个；别的照旧。
    /// </summary>
    [Fact]
    public void 还没有带的技能那一片的存档读进来谁都还没出过征()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeLoadoutShard;
        Assert.True(root[SaveFile.ShardsKey]!.AsObject().Remove(LoadoutShard.Id));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.Empty(back.LastBasicAttacks);
        Assert.Equal(world.Date, back.Date);
        Assert.Equal(world.Commissions.Posted, back.Commissions.Posted);
        Assert.Equal(world.Bag.Slots, back.Bag.Slots);
    }

    /// <summary>还没有图鉴那一片的那一版存档：读进来什么都没见过，敌人的主动技能都画未知那一张；别的照旧。</summary>
    [Fact]
    public void 还没有图鉴那一片的存档读进来什么都没见过()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeSightingShard;
        Assert.True(root[SaveFile.ShardsKey]!.AsObject().Remove(SightingShard.Id));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.Empty(back.Sightings.Pairs);
        Assert.Equal(world.Date, back.Date);
        Assert.Equal(world.LastBasicAttacks.OrderBy(p => p.Key), back.LastBasicAttacks.OrderBy(p => p.Key));
    }

    /// <summary>同一版的存档缺图鉴那一片：被拒，理由同带的技能那一片。</summary>
    [Fact]
    public void 同一版的存档缺图鉴那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(SightingShard.Id);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(SightingShard.Id, e.Message);
    }

    /// <summary>还没有成长那一片的那一版存档：读进来谁都没记，个个照角色定义上开局那一级、经验从 0 起；别的照旧。</summary>
    [Fact]
    public void 还没有成长那一片的存档读进来谁都在开局那一级()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeGrowthShard;
        Assert.True(root[SaveFile.ShardsKey]!.AsObject().Remove(GrowthShard.Id));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.Empty(back.Growth.Recorded);
        Assert.Equal(CharacterGrowth.Start(TestCommissions.Combat.Characters["b"]), back.Growth.Of(TestCommissions.Combat.Characters["b"]));
        Assert.Equal(world.Date, back.Date);
        Assert.Equal(world.Sightings.Pairs, back.Sightings.Pairs);
    }

    /// <summary>同一版的存档缺成长那一片：被拒，理由同带的技能那一片。</summary>
    [Fact]
    public void 同一版的存档缺成长那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(GrowthShard.Id);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(GrowthShard.Id, e.Message);
    }

    /// <summary>同一版的存档缺带的技能那一片：被拒，那不是旧档，是被写坏了。</summary>
    [Fact]
    public void 同一版的存档缺带的技能那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(LoadoutShard.Id);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(LoadoutShard.Id, e.Message);
    }

    /// <summary>
    /// 还没有钱包与债那两片的那一版存档：读进来补开新档时那一份，钱包里是起始资金，债是本金、还没有利息；别的照旧。
    /// 规则在工作区根 desc/经营规则.md 的「开局」：起始资金只够买第一批种子，债务本金已经记在账上。
    /// </summary>
    [Fact]
    public void 还没有钱包与债那两片的存档读进来补起始资金与本金()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeMoneyShards;
        var shards = root[SaveFile.ShardsKey]!.AsObject();
        Assert.True(shards.Remove(WorldShards.WalletId));
        Assert.True(shards.Remove(WorldShards.DebtId));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.Equal(TestEconomy.Config.StartCopper, back.Wallet.Copper);
        Assert.Equal((TestEconomy.Config.DebtPrincipalCopper, 0), (back.Debt.PrincipalCopper, back.Debt.InterestCopper));
        Assert.Equal(world.Date, back.Date);
        Assert.Equal(world.Bag.Slots, back.Bag.Slots);
        Assert.Equal(world.Commissions.Posted, back.Commissions.Posted);
    }

    /// <summary>同一版的存档缺钱包那一片：被拒，那不是旧档，是被写坏了。</summary>
    [Fact]
    public void 同一版的存档缺钱包那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.WalletId);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(WorldShards.WalletId, e.Message);
    }

    [Theory]
    [InlineData(WorldShards.WalletId, "copper")]
    [InlineData(WorldShards.DebtId, "principalCopper")]
    [InlineData(WorldShards.DebtId, "interestCopper")]
    public void 记的钱为负被拒并点名那一格(string shardId, string key)
    {
        var shards = WorldShards.Write(BusyWorld());
        shards[shardId][key] = -1;

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.Read(shards, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));

        Assert.Contains(shardId, e.Message);
        Assert.Contains(key, e.Message);
    }

    /// <summary>还没有货物箱那一片的那一版存档：读进来是一个空箱，钱包、债与别的照旧。</summary>
    [Fact]
    public void 还没有货物箱那一片的存档读进来是一个空箱()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeCargoShard;
        Assert.True(root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.CargoId));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.True(back.Cargo.IsEmpty);
        Assert.Equal(world.Wallet.Copper, back.Wallet.Copper);
        Assert.Equal(world.Bag.Slots, back.Bag.Slots);
    }

    /// <summary>同一版的存档缺货物箱那一片：被拒，那不是旧档，是被写坏了。</summary>
    [Fact]
    public void 同一版的存档缺货物箱那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.CargoId);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(WorldShards.CargoId, e.Message);
    }

    /// <summary>熬夜那一项进存档：存档写在睡下那一刻，读回来的那一天主角的上限照样低；用掉的精力照旧不进。</summary>
    [Fact]
    public void 熬夜那一项进存档_读回来上限照样低()
    {
        var config = TestEnergy.Config;
        var jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
        var world = BusyWorld();
        world.SetUpLateLastNight(true);
        world.SpendEnergy(jin, 12, config);

        var back = WorldShards.Read(ShardsOf(FormalSaveOf(world)), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.True(back.UpLateLastNight);
        Assert.Equal(config.CapOf(jin.Attributes, upLateLastNight: true), back.EnergyLeftOf(jin, config));
    }

    /// <summary>还没有精力那一片的那一版存档：读进来昨晚没熬夜，上限是满的；别的照旧。</summary>
    [Fact]
    public void 还没有精力那一片的存档读进来昨晚没熬夜()
    {
        var world = BusyWorld();
        world.SetUpLateLastNight(true);
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeEnergyShard;
        Assert.True(root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.EnergyId));

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.False(back.UpLateLastNight);
        Assert.Equal(world.Date, back.Date);
        Assert.Equal(world.Cargo.Stacks, back.Cargo.Stacks);
    }

    /// <summary>同一版的存档缺精力那一片：被拒，那不是旧档，是被写坏了。</summary>
    [Fact]
    public void 同一版的存档缺精力那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.EnergyId);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(WorldShards.EnergyId, e.Message);
    }

    /// <summary>精力那一片里熬没熬夜记的不是真假：读档被拒，点名那一片与那一格。</summary>
    [Fact]
    public void 熬没熬夜记的不是真假被拒并点名()
    {
        var shards = WorldShards.Write(BusyWorld());
        shards[WorldShards.EnergyId]["upLateLastNight"] = 1;

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.Read(shards, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));

        Assert.Contains(WorldShards.EnergyId, e.Message);
        Assert.Contains("upLateLastNight", e.Message);
    }

    /// <summary>货物箱那一片里一堆认不出、件数超了堆上限、星数对不上或不是一个整数，读档被拒，点名那一片与第几堆。</summary>
    [Theory]
    [InlineData("itemId", "\"missing\"", "第 1 堆")]
    [InlineData("count", "21", "第 1 堆")]
    [InlineData("stars", "1", "第 1 堆")]
    [InlineData("stars", "\"common\"", "第 1 堆")]
    [InlineData("itemId", "null", "第 1 堆没有物品标识")]
    public void 货物箱里读不出来的那一堆被拒并点名(string key, string valueJson, string expected)
    {
        var shards = WorldShards.Write(BusyWorld());
        shards[WorldShards.CargoId][key]![0] = JsonNode.Parse(valueJson);

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.Read(shards, Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat));

        Assert.Contains(WorldShards.CargoId, e.Message);
        Assert.Contains(expected, e.Message);
    }

    /// <summary>
    /// 还没有世界种子与委托那两片的那一版存档：读进来补开新档时那一份的种子、委托板与冒险评级，日期、地与背包照旧。
    /// 那一版也还没有带的技能那一片。
    /// </summary>
    [Fact]
    public void 还没有种子与任务系统那两片的存档读进来补开新档那一份()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeCommissionShards;
        var shards = root[SaveFile.ShardsKey]!.AsObject();
        Assert.True(shards.Remove(WorldShards.SeedId));
        Assert.True(shards.Remove(CommissionShard.Id));
        Assert.True(shards.Remove(LoadoutShard.Id));
        var newGame = TestWorlds.NewGame(world.Plots.Clone(), NewGameBag());

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.Equal(world.Date, back.Date);
        Assert.Equal(PlotSnapshot.Of(world), PlotSnapshot.Of(back));
        Assert.Equal(world.Bag.Slots, back.Bag.Slots);
        Assert.Equal(newGame.Commissions.Posted, back.Commissions.Posted);
        Assert.Equal(AdventureRating.Start, back.Rating);
        Assert.Equal(TestCommissions.Seed, back.Seed);
    }

    /// <summary>
    /// 还没有背包那一片的那一版存档：读进来补一个空背包，日期与每一格地照旧。
    /// </summary>
    /// <remarks>那一版写出来的就是现在这样少了背包那一片的那一份；读得进来也说明最低兼容版本不高于那一版。</remarks>
    [Fact]
    public void 还没有背包那一片的存档读进来补一个空背包()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = BeforeBagShard;
        root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.BagId);

        var back = WorldShards.Read(SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.Equal(world.Date, back.Date);
        Assert.Equal(PlotSnapshot.Of(world), PlotSnapshot.Of(back));
        Assert.True(back.Bag.IsEmpty);
        Assert.Equal((GridWidth, GridHeight, CarryCells), (back.Bag.GridWidth, back.Bag.GridHeight, back.Bag.CarryCount));
    }

    /// <summary>那几版存档里的一格：种类、品质那一档的标识（不带品质的是 <c>null</c>）、件数、序号。</summary>
    private readonly record struct OldSlot(string ItemId, string? QualityId, int Count, int Acquired);

    /// <summary>改成网格之前那一版的背包那一片：一格一项，种类、品质、件数、序号各一串，随身栏是开头那几格。</summary>
    private static JsonObject FlatBag(IReadOnlyList<OldSlot?> slots) => new()
    {
        ["itemId"] = new JsonArray([.. slots.Select(s => JsonValue.Create(s?.ItemId))]),
        ["qualityId"] = new JsonArray([.. slots.Select(s => JsonValue.Create(s?.QualityId))]),
        ["count"] = new JsonArray([.. slots.Select(s => (JsonNode)JsonValue.Create(s?.Count ?? 0))]),
        ["acquired"] = new JsonArray([.. slots.Select(s => (JsonNode)JsonValue.Create(s?.Acquired ?? 0))]),
    };

    /// <summary>一份改成网格之前那一版的存档：日历与那片地照现在写，背包那一片换成那一版的形状。</summary>
    private static string FlatBagSave(WorldState world, IReadOnlyList<OldSlot?> slots)
    {
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = FlatBagVersion;
        root[SaveFile.ShardsKey]![WorldShards.BagId] = FlatBag(slots);
        return root.ToJsonString();
    }

    /// <summary>
    /// 改成网格之前那一版的存档读进来：开头那几格（随身栏几格那么多）进随身栏那一排，其余按原来的格号从左上往右下摆进网格，
    /// 一件不少；那一版的变异品质换成变异出来的那一种，品质换成几颗星。日期与每一格地照旧。写出去是现在的形状，再读回来一样。
    /// </summary>
    [Fact]
    public void 改成网格之前那一版的背包读进来_开头那几格进随身栏_其余照格号摆进网格()
    {
        var world = BusyWorld();
        var slots = new OldSlot?[CarryCells + 7];
        slots[0] = new OldSlot(TestBags.TurnipSeed, null, 12, 1);
        slots[2] = new OldSlot(TestBags.Turnip, OldCommonQuality, 3, 2);
        slots[CarryCells] = new OldSlot(TestBags.Turnip, OldMutatedQuality, 4, 3);
        slots[CarryCells + 6] = new OldSlot(TestBags.TurnipSeed, null, 2, 4);
        var registry = RegistryFor(world.Plots);

        var back = WorldShards.Read(SaveFile.ReadFormalSave(registry, FlatBagSave(world, slots)), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        Assert.Equal(world.Date, back.Date);
        Assert.Equal(PlotSnapshot.Of(world), PlotSnapshot.Of(back));
        Assert.Equal(
            [new ItemStack(TestBags.TurnipSeed, null, 12, 1), null, new ItemStack(TestBags.Turnip, TestBags.OneStar, 3, 2)],
            back.Bag.Carry);
        Assert.Equal(
            [
                (0, 0, new ItemStack(TestBags.MutatedTurnip, TestBags.OneStar, 4, 3)),
                (2, 1, new ItemStack(TestBags.TurnipSeed, null, 2, 4)),
            ],
            StacksByPosition(back.Bag));

        var again = WorldShards.Read(SaveFile.ReadFormalSave(registry, BaseSave.Write(registry, back)), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);
        AssertSameWorld(back, again);
    }

    /// <summary>几颗星在那几版存档里记成哪一档：每个星数挑一档，读进来换回同样几颗星（设计仓 design/背包系统.md 的「存在哪」一节）。</summary>
    private static string OldQualityOf(int stars) => stars switch
    {
        1 => OldCommonQuality,
        2 => "fine",
        3 => "superb",
        4 => "legendary",
        _ => throw new ArgumentOutOfRangeException(nameof(stars), $"那几版存档里没有能换成 {stars} 星的那一档"),
    };

    /// <summary>
    /// 一份品质还是档位标识的那几版的存档：照现在写，再把背包（随身栏与网格）与货物箱里每一堆的几颗星改回那几版的记法 ——
    /// 品质那一档的标识（<see cref="OldQualityOf"/>）。<paramref name="mutatedAsQuality"/> 时再往前一步：变异出来的那一种
    /// 也改回原来那一种、变异品质，那是变异还是品质的一个值的那几版。
    /// </summary>
    private static string QualityIdSave(WorldState world, int version, bool mutatedAsQuality)
    {
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.VersionKey] = version;
        var shards = root[SaveFile.ShardsKey]!.AsObject();
        (string Shard, string ItemKey, string StarsKey, string QualityKey)[] columns =
        [
            (WorldShards.BagId, "carryItemId", "carryStars", "carryQualityId"),
            (WorldShards.BagId, "gridItemId", "gridStars", "gridQualityId"),
            (WorldShards.CargoId, "itemId", "stars", "qualityId"),
        ];
        foreach (var (shard, itemKey, starsKey, qualityKey) in columns)
        {
            var stacks = shards[shard]!.AsObject();
            var itemIds = stacks[itemKey]!.AsArray();
            var qualityIds = new JsonArray(
                [.. stacks[starsKey]!.AsArray().Select(s => JsonValue.Create(s is null ? null : OldQualityOf(s.GetValue<int>())))]);
            Assert.True(stacks.Remove(starsKey));
            stacks[qualityKey] = qualityIds;
            if (!mutatedAsQuality)
            {
                continue;
            }

            for (var i = 0; i < itemIds.Count; i++)
            {
                if (itemIds[i]?.GetValue<string>() == TestBags.MutatedTurnip)
                {
                    itemIds[i] = TestBags.Turnip;
                    qualityIds[i] = OldMutatedQuality;
                }
            }
        }

        return root.ToJsonString();
    }

    /// <summary>
    /// 变异还是品质的一个值的那一版存档读进来：随身栏、网格与货物箱里记成原来那一种、变异品质的那几堆，换成变异出来的那一种，
    /// 品质换成几颗星，件数、位置与序号照旧，读回来与现在写的那一份一样。
    /// </summary>
    [Fact]
    public void 变异还是品质的那一版存档读进来_变异品质的那几堆换成变异出来的那一种()
    {
        var world = BusyWorld();
        var old = QualityIdSave(world, BeforeMutatedItems, mutatedAsQuality: true);
        Assert.Contains(OldMutatedQuality, old);

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), old), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        AssertSameWorld(world, back);
        Assert.Equal(TestBags.MutatedTurnip, back.Bag.Slots[Cell(2, 2)]?.ItemId);
        Assert.Contains(back.Cargo.Stacks, s => s.ItemId == TestBags.MutatedTurnip);
    }

    /// <summary>
    /// 品质还是档位标识的那一版存档读进来：随身栏、网格与货物箱里每一堆的那一档换成几颗星，件数、位置与序号照旧，
    /// 读回来与现在写的那一份一样。
    /// </summary>
    [Fact]
    public void 品质还是档位标识的那一版存档读进来_每一堆的那一档换成几颗星()
    {
        var world = BusyWorld();
        var old = QualityIdSave(world, BeforeStars, mutatedAsQuality: false);
        Assert.Contains("\"superb\"", old);
        Assert.Contains($"\"{TestBags.MutatedTurnip}\"", old);

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), old), Crops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        AssertSameWorld(world, back);
    }

    /// <summary>旧的那几档各换成几颗星（设计仓 design/背包系统.md 的「存在哪」一节）：随身栏、网格与货物箱的换法一样。</summary>
    [Theory]
    [InlineData("poor", 1)]
    [InlineData("common", 1)]
    [InlineData("fine", 2)]
    [InlineData("superb", 3)]
    [InlineData("legendary", 4)]
    public void 品质还是档位标识的那一版_旧的每一档换成几颗星(string oldQuality, int stars)
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(QualityIdSave(world, BeforeStars, mutatedAsQuality: false))!.AsObject();
        var shards = root[SaveFile.ShardsKey]!.AsObject();

        // 随身栏第 1 格、网格里第 1 堆、货物箱第 2 堆是带品质的那几堆。
        shards[WorldShards.BagId]!["carryQualityId"]![0] = oldQuality;
        shards[WorldShards.BagId]!["gridQualityId"]![0] = oldQuality;
        shards[WorldShards.CargoId]!["qualityId"]![1] = oldQuality;

        var back = WorldShards.Read(
            SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
            TestCommissions.Combat);

        Assert.Equal(stars, back.Bag.Carry[0]?.Stars);
        Assert.Equal(stars, back.Bag.Slots[Cell(0, 0)]?.Stars);
        Assert.Equal(stars, back.Cargo.Stacks[1].Stars);
    }

    /// <summary>那一版存档里一堆的那一档认不出：读档被拒，点名哪一堆与那个值，不悄悄当成 1 星。</summary>
    [Fact]
    public void 品质还是档位标识的那一版_认不出的那一档被拒并点名()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(QualityIdSave(world, BeforeStars, mutatedAsQuality: false))!.AsObject();
        root[SaveFile.ShardsKey]![WorldShards.BagId]!["gridQualityId"]![0] = "heirloom";

        var e = Assert.Throws<InvalidDataException>(
            () => WorldShards.Read(
                SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()), Crops, NewGameBag(), TestCommissions.Content,
                TestCommissions.Combat));

        Assert.Contains("网格里第 1 堆", e.Message);
        Assert.Contains("heirloom", e.Message);
    }

    /// <summary>改成网格之前那一版的背包比现在的随身栏加网格还多格：被拒，说清两边各几格。多出来的那几格没有地方放。</summary>
    [Fact]
    public void 改成网格之前那一版的背包格数比现在多就被拒并说清两边各几格()
    {
        var world = BusyWorld();
        var room = CarryCells + (GridWidth * GridHeight);
        var slots = new OldSlot?[room + 1];
        slots[0] = new OldSlot(TestBags.TurnipSeed, null, 12, 1);

        var e = Assert.Throws<InvalidDataException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), FlatBagSave(world, slots)));

        Assert.Contains($"记的背包有 {room + 1} 格", e.Message);
        Assert.Contains($"现在的背包只有 {room} 格", e.Message);
    }

    /// <summary>改成网格之前那一版的背包里，空格却记着东西：照那一版的规矩被拒，点名第几格。</summary>
    [Fact]
    public void 改成网格之前那一版的背包里空格却记着东西就被拒并点名()
    {
        var world = BusyWorld();
        var saved = JsonNode.Parse(FlatBagSave(world, new OldSlot?[CarryCells + 2]))!.AsObject();
        saved[SaveFile.ShardsKey]![WorldShards.BagId]!["count"]![CarryCells + 1] = 3;

        var e = Assert.Throws<InvalidDataException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), saved.ToJsonString()));

        Assert.Contains($"第 {CarryCells + 2} 格是空格", e.Message);
    }

    /// <summary>同一版的存档缺背包那一片：被拒，那不是旧档，是被写坏了。</summary>
    [Fact]
    public void 同一版的存档缺背包那一片就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        root[SaveFile.ShardsKey]!.AsObject().Remove(WorldShards.BagId);

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains(WorldShards.BagId, e.Message);
    }

    /// <summary>同一版的存档缺网格里那几堆的位置：被拒，那不是旧档，是被写坏了。网格里的东西不按项数推位置。</summary>
    [Fact]
    public void 同一版的存档缺网格里那几堆的位置就被拒()
    {
        var world = BusyWorld();
        var root = JsonNode.Parse(FormalSaveOf(world))!.AsObject();
        Assert.True(root[SaveFile.ShardsKey]![WorldShards.BagId]!.AsObject().Remove("gridX"));

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(RegistryFor(world.Plots), root.ToJsonString()));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains("「gridX」", e.Message);
    }

    /// <summary>追加内容永远是兼容的那一种：存档里存的是标识，多一种作物不碰任何一个已经存下的标识。</summary>
    [Fact]
    public void 只往作物定义里加一种作物旧存档照样打得开()
    {
        var world = BusyWorld();
        var text = FormalSaveOf(world);
        var moreCrops = new Dictionary<string, CropDefinition>(Crops)
        {
            ["radish"] = Turnip with { Id = "radish", YieldItemId = "item_radish" },
        };

        var back = WorldShards.Read(SaveFile.ReadFormalSave(RegistryFor(world.Plots), text), moreCrops, NewGameBag(), TestCommissions.Content, TestCommissions.Combat);

        AssertSameWorld(world, back);
    }
}
