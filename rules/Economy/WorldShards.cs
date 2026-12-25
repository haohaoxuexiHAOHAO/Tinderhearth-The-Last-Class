using System.Globalization;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 世界状态的那几个分片：日历、那片地、主角的背包、名册里每个学生的背包、世界种子、任务系统那两块（板上的委托、每个人上一趟带的技能）、
/// 经济那三块（主角的钱包、他欠的债、家旁边的货物箱）、精力那一块（主角昨晚熬没熬夜）、图鉴那一块（见过哪一种敌人放过哪个技能）、
/// 成长那一块（每个人练到了哪，读写在 <see cref="GrowthShard"/>）与宝箱那一块（这一局开成了几个宝箱）。
/// 怎么写进存档、怎么读回来、存档默认值是什么。任务系统那两块的读写在 <see cref="CommissionShard"/> 与 <see cref="LoadoutShard"/>，
/// 图鉴那一块在 <see cref="SightingShard"/>，这里只把它们接进来。
/// </summary>
/// <remarks>
/// 都进正式存档：跨过一次睡眠还成立（设计仓 design/存档系统.md 的「进哪一侧」一节）。
/// 每个分片只读自己那一块，几块之间没有先后；各自读完之后才拼成一份世界。
///
/// 地块与背包那几块都按项排，每一项一串（地块是每一格上的值，从上到下、每行从左到右；背包是随身栏每一格、网格里每一堆）。
/// 这样一项状态就是分片里的一格。发行之前哪一块的形状改了、或者多了一块，存档版本加一、最低兼容版本跟着升，旧档不迁，
/// 测试存档删掉重开（设计仓 decisions/ADR-0043-发行之前不迁旧存档.md）；发行之后能迁就迁（设计仓
/// decisions/ADR-0017-版本更新对旧存档的两种后果.md）。
/// </remarks>
public static class WorldShards
{
    /// <summary>日历那个分片的标识。</summary>
    public const string CalendarId = "calendar";

    /// <summary>那片地那个分片的标识。</summary>
    public const string PlotsId = "plots";

    /// <summary>主角背包那个分片的标识。</summary>
    public const string BagId = "bag";

    /// <summary>学生背包那个分片的标识：名册里每个学生一个背包，一个学生一行。</summary>
    public const string StudentBagsId = "studentBags";

    /// <summary>世界种子那个分片的标识。</summary>
    public const string SeedId = "seed";

    /// <summary>主角钱包那个分片的标识。</summary>
    public const string WalletId = "wallet";

    /// <summary>主角欠的债那个分片的标识。</summary>
    public const string DebtId = "debt";

    /// <summary>家旁边的货物箱那个分片的标识。</summary>
    public const string CargoId = "cargo";

    /// <summary>精力那个分片的标识：精力上限里各自存的那几项，现在只有熬夜那一项。</summary>
    public const string EnergyId = "energy";

    /// <summary>宝箱那个分片的标识：这一局开成了几个宝箱，开下一个从它往下掷（<see cref="ChestOpening"/>）。</summary>
    public const string ChestsId = "chests";

    private const string ChestsOpenedKey = "opened";

    /// <summary>钱包、债与货物箱三个分片记在哪个系统名下，报错时点名用。</summary>
    private const string EconomyOwner = "经济系统";

    /// <summary>主角与学生的背包那两个分片记在哪个系统名下。</summary>
    private const string BagOwner = "背包系统";

    private const string UpLateLastNightKey = "upLateLastNight";

    private const string CargoItemIdKey = "itemId";
    private const string CargoStarsKey = "stars";
    private const string CargoCountKey = "count";

    private const string WorldSeedKey = "worldSeed";

    private const string CopperKey = "copper";
    private const string PrincipalKey = "principalCopper";
    private const string InterestKey = "interestCopper";

    private const string YearKey = "year";
    private const string SeasonKey = "season";
    private const string DayKey = "day";

    private const string OriginKey = "origin";
    private const string WidthKey = "width";
    private const string HeightKey = "height";

    private const string StateKey = "state";
    private const string CropIdKey = "cropId";
    private const string StageKey = "stage";
    private const string DaysInStageKey = "daysInStage";
    private const string WateredTodayKey = "wateredToday";
    private const string WateredDaysThisCropKey = "wateredDaysThisCrop";
    private const string DaysThisCropKey = "daysThisCrop";
    private const string DaysFallowKey = "daysFallow";
    private const string MutatedKey = "mutated";

    private const string CarryItemIdKey = "carryItemId";
    private const string CarryStarsKey = "carryStars";
    private const string CarryCountKey = "carryCount";
    private const string CarryAcquiredKey = "carryAcquired";
    private const string GridWidthKey = "gridWidth";
    private const string GridHeightKey = "gridHeight";
    private const string GridItemIdKey = "gridItemId";
    private const string GridStarsKey = "gridStars";
    private const string GridCountKey = "gridCount";
    private const string GridAcquiredKey = "gridAcquired";
    private const string GridXKey = "gridX";
    private const string GridYKey = "gridY";

    private const string StudentIdKey = "characterId";
    private const string StudentBagKey = "bag";

    /// <summary>地块那个分片里，一片地的摆法那几格。</summary>
    public static readonly IReadOnlyList<string> PlotLayoutKeys = [OriginKey, WidthKey, HeightKey];

    /// <summary>地块那个分片里，每一项状态各一格。它与 <see cref="Plot"/> 的公开属性一一对应，有测试盯着。</summary>
    public static readonly IReadOnlyList<string> PlotStateKeys =
    [
        StateKey, CropIdKey, StageKey, DaysInStageKey, WateredTodayKey,
        WateredDaysThisCropKey, DaysThisCropKey, DaysFallowKey, MutatedKey,
    ];

    /// <summary>背包那个分片里，随身栏那一排每一格的每一项各一串。它与 <see cref="ItemStack"/> 的字段一一对应，有测试盯着。</summary>
    public static readonly IReadOnlyList<string> BagCarryKeys = [CarryItemIdKey, CarryStarsKey, CarryCountKey, CarryAcquiredKey];

    /// <summary>背包那个分片里，网格几格宽、几格高那两格。</summary>
    public static readonly IReadOnlyList<string> BagGridSizeKeys = [GridWidthKey, GridHeightKey];

    /// <summary>背包那个分片里，网格里每一堆的每一项各一串：一堆的那几个字段，加它左上角那一格在第几列、第几行。</summary>
    /// <remarks>
    /// 以后给一堆加一项时留意：发行之后比它旧的存档缺那一串，按存档默认值补上的是一串空的，项数对不上、整份被拒 ——
    /// 所以那时要给背包那两个分片各声明一个升级补上那一串（<see cref="Register"/>）。发行之前不迁，见本类的说明。
    /// </remarks>
    public static readonly IReadOnlyList<string> BagGridStackKeys =
        [GridItemIdKey, GridStarsKey, GridCountKey, GridAcquiredKey, GridXKey, GridYKey];

    /// <summary>货物箱那个分片里，每一堆的每一项各一串。它与 <see cref="CargoStack"/> 的字段一一对应，有测试盯着。</summary>
    public static readonly IReadOnlyList<string> CargoKeys = [CargoItemIdKey, CargoStarsKey, CargoCountKey];

    /// <summary>把这几个分片注册进去，存档默认值取开新档时那一份世界。</summary>
    /// <param name="registry">要注册进去的那一份。</param>
    /// <param name="newGame">
    /// 开新档时那一份世界（<see cref="WorldState.NewGame"/> 交出来的）。这里当场写成一份，之后它怎么变都不影响默认值。
    /// 比当前旧、又不低于最低兼容版本的存档里缺哪一片，读进来就是它的那一片。
    /// </param>
    public static void Register(SaveShardRegistry registry, WorldState newGame)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(newGame);
        var studentBagsEmpty = newGame.StudentBags.Values.All(b => b.IsEmpty);
        if (newGame.Date != Calendar.StartDate || !newGame.Bag.IsEmpty || !studentBagsEmpty || !newGame.Cargo.IsEmpty)
        {
            throw new ArgumentException(
                $"存档默认值要取开新档时那一份世界：开局那一天、空背包、空的货物箱，交进来的是 {newGame.Date}、"
                    + $"主角的背包{(newGame.Bag.IsEmpty ? "空的" : "装着东西")}、学生的背包{(studentBagsEmpty ? "都是空的" : "有装着东西的")}、"
                    + $"货物箱{(newGame.Cargo.IsEmpty ? "空的" : "装着东西")}",
                nameof(newGame));
        }

        var calendarDefault = WriteCalendar(newGame.Date);
        var plotsDefault = WritePlots(newGame.Plots);
        var bagDefault = WriteBag(newGame.Bag);
        var studentBagsDefault = WriteStudentBags(newGame.StudentBags);
        var seedDefault = WriteSeed(newGame.Seed);
        var commissionsDefault = CommissionShard.Write(newGame.Commissions, newGame.Rating);
        var loadoutsDefault = LoadoutShard.Write(newGame.LastBasicAttacks);
        var walletDefault = WriteWallet(newGame.Wallet);
        var debtDefault = WriteDebt(newGame.Debt);
        var cargoDefault = WriteCargo(newGame.Cargo);
        var energyDefault = WriteEnergy(newGame.UpLateLastNight);
        var sightingsDefault = SightingShard.Write(newGame.Sightings);
        var growthDefault = GrowthShard.Write(newGame.Growth);
        var chestsDefault = WriteChests(newGame.ChestsOpened);
        registry.Register(new(
            Id: CalendarId, Owner: "日历", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)calendarDefault.DeepClone()));
        registry.Register(new(
            Id: PlotsId, Owner: "地块系统", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)plotsDefault.DeepClone()));
        registry.Register(new(
            Id: BagId, Owner: BagOwner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)bagDefault.DeepClone()));
        registry.Register(new(
            Id: StudentBagsId, Owner: BagOwner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)studentBagsDefault.DeepClone()));
        registry.Register(new(
            Id: SeedId, Owner: "世界种子", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)seedDefault.DeepClone()));
        registry.Register(new(
            Id: CommissionShard.Id, Owner: CommissionShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)commissionsDefault.DeepClone()));
        registry.Register(new(
            Id: LoadoutShard.Id, Owner: LoadoutShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)loadoutsDefault.DeepClone()));
        registry.Register(new(
            Id: WalletId, Owner: EconomyOwner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)walletDefault.DeepClone()));
        registry.Register(new(
            Id: DebtId, Owner: EconomyOwner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)debtDefault.DeepClone()));
        registry.Register(new(
            Id: CargoId, Owner: EconomyOwner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)cargoDefault.DeepClone()));
        registry.Register(new(
            Id: EnergyId, Owner: "精力", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)energyDefault.DeepClone()));
        registry.Register(new(
            Id: SightingShard.Id, Owner: SightingShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)sightingsDefault.DeepClone()));
        registry.Register(new(
            Id: GrowthShard.Id, Owner: GrowthShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)growthDefault.DeepClone()));
        registry.Register(new(
            Id: ChestsId, Owner: "战利品系统", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)chestsDefault.DeepClone()));
    }

    /// <summary>一份世界写成几个分片，按标识给。</summary>
    public static Dictionary<string, JsonObject> Write(WorldState world)
    {
        ArgumentNullException.ThrowIfNull(world);

        return new()
        {
            [CalendarId] = WriteCalendar(world.Date),
            [PlotsId] = WritePlots(world.Plots),
            [BagId] = WriteBag(world.Bag),
            [StudentBagsId] = WriteStudentBags(world.StudentBags),
            [SeedId] = WriteSeed(world.Seed),
            [CommissionShard.Id] = CommissionShard.Write(world.Commissions, world.Rating),
            [LoadoutShard.Id] = LoadoutShard.Write(world.LastBasicAttacks),
            [WalletId] = WriteWallet(world.Wallet),
            [DebtId] = WriteDebt(world.Debt),
            [CargoId] = WriteCargo(world.Cargo),
            [EnergyId] = WriteEnergy(world.UpLateLastNight),
            [SightingShard.Id] = SightingShard.Write(world.Sightings),
            [GrowthShard.Id] = GrowthShard.Write(world.Growth),
            [ChestsId] = WriteChests(world.ChestsOpened),
        };
    }

    /// <summary>从几个分片读回一份世界。缺一个分片、或者哪一格读不出来，当场报错说清是哪一格。</summary>
    /// <param name="shards">按标识给的分片，先后不限。</param>
    /// <param name="crops">按标识找作物定义。地里那种作物找不到时，那一格读不出来。</param>
    /// <param name="newGame">
    /// 开新档时那一份世界（<see cref="WorldState.NewGame"/>）：现在配置的格数、在册物品与名册里有谁，都从它的那几个背包读。
    /// </param>
    /// <param name="commissions">委托模板与配置。板上那一条的模板或特性不在册时，那一条读不出来。</param>
    /// <param name="combat">讨伐要读的角色与技能。一个人上一趟带的那一个不在册、或者不是普通攻击时，那一行读不出来。</param>
    public static WorldState Read(
        IReadOnlyDictionary<string, JsonObject> shards,
        IReadOnlyDictionary<string, CropDefinition> crops,
        WorldState newGame,
        CommissionContent commissions,
        CombatContent combat)
    {
        ArgumentNullException.ThrowIfNull(shards);
        ArgumentNullException.ThrowIfNull(crops);
        ArgumentNullException.ThrowIfNull(newGame);
        ArgumentNullException.ThrowIfNull(commissions);
        ArgumentNullException.ThrowIfNull(combat);

        var newGameBag = newGame.Bag;
        var date = ReadCalendar(Shard(shards, CalendarId));
        var plots = ReadPlots(Shard(shards, PlotsId), crops);
        var bag = ReadBag(Shard(shards, BagId), newGameBag);
        var studentBags = ReadStudentBags(Shard(shards, StudentBagsId), newGame.StudentBags);
        var seed = ReadSeed(Shard(shards, SeedId));
        var (board, rating) = CommissionShard.Read(Shard(shards, CommissionShard.Id), commissions);
        var lastBasicAttacks = LoadoutShard.Read(Shard(shards, LoadoutShard.Id), combat);
        var wallet = ReadWallet(Shard(shards, WalletId));
        var debt = ReadDebt(Shard(shards, DebtId));
        var cargo = ReadCargo(Shard(shards, CargoId), newGameBag.Items);
        var upLateLastNight = ReadEnergy(Shard(shards, EnergyId));
        var sightings = SightingShard.Read(Shard(shards, SightingShard.Id), combat);
        var growth = GrowthShard.Read(Shard(shards, GrowthShard.Id), combat);
        var chestsOpened = ReadChests(Shard(shards, ChestsId));
        return new WorldState(
            date, plots, bag, commissions: board, rating: rating, seed: seed, wallet: wallet, debt: debt,
            lastBasicAttacks: lastBasicAttacks, cargo: cargo, upLateLastNight: upLateLastNight, sightings: sightings, growth: growth,
            studentBags: studentBags, chestsOpened: chestsOpened);
    }

    /// <summary>宝箱那一块：这一局开成了几个宝箱。</summary>
    public static JsonObject WriteChests(int opened) => new() { [ChestsOpenedKey] = opened };

    /// <summary>读宝箱那一块。开过几个不是不小于 0 的整数，当场报错说清。</summary>
    public static int ReadChests(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{ChestsId}」";
        var opened = ShardFields.Int(ShardFields.Required(shard, ChestsOpenedKey, where), $"{where}的「{ChestsOpenedKey}」");
        return opened >= 0
            ? opened
            : throw new InvalidDataException($"{where}的「{ChestsOpenedKey}」是 {opened}：开成了几个宝箱不会少于 0");
    }

    /// <summary>精力那一块：主角昨晚熬没熬夜。压低几点不存，照配置算（<see cref="WorldState.UpLateLastNight"/>）。</summary>
    public static JsonObject WriteEnergy(bool upLateLastNight) => new() { [UpLateLastNightKey] = upLateLastNight };

    /// <summary>读精力那一块。</summary>
    public static bool ReadEnergy(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{EnergyId}」";
        return ShardFields.Bool(ShardFields.Required(shard, UpLateLastNightKey, where), $"{where}的「{UpLateLastNightKey}」");
    }

    /// <summary>家旁边的货物箱那一块：一堆一项，物品、星数、件数各一串，按送来的先后排。不带品质的那一堆星数写 null。</summary>
    public static JsonObject WriteCargo(CargoBox cargo)
    {
        ArgumentNullException.ThrowIfNull(cargo);
        return new JsonObject
        {
            [CargoItemIdKey] = new JsonArray([.. cargo.Stacks.Select(s => JsonValue.Create(s.ItemId))]),
            [CargoStarsKey] = new JsonArray([.. cargo.Stacks.Select(s => JsonValue.Create(s.Stars))]),
            [CargoCountKey] = new JsonArray([.. cargo.Stacks.Select(s => (JsonNode)JsonValue.Create(s.Count))]),
        };
    }

    /// <summary>
    /// 读家旁边的货物箱那一块。哪一项类型不对、一堆没有物品标识，先一次列全；都读得出来，再由货物箱点名哪一堆不在册、
    /// 星数对不上或件数不对（<see cref="CargoBox.Restore"/>）。
    /// </summary>
    /// <param name="shard">货物箱那一块。</param>
    /// <param name="items">在册的物品。</param>
    public static CargoBox ReadCargo(JsonObject shard, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(items);

        const string where = $"分片「{CargoId}」";
        var itemIds = ShardFields.Array(ShardFields.Required(shard, CargoItemIdKey, where), $"{where}的「{CargoItemIdKey}」");
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), itemIds.Count, $"{where}的「{key}」");

        var starColumn = Column(CargoStarsKey);
        var counts = Column(CargoCountKey);
        var problems = new List<string>();
        var stacks = new List<CargoStack>(itemIds.Count);
        for (var i = 0; i < itemIds.Count; i++)
        {
            var at = $"{where}第 {i + 1} 堆";
            try
            {
                var itemId = ShardFields.StringOrNull(itemIds[i], $"{at}的「{CargoItemIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有物品标识");
                var stars = ShardFields.IntOrNull(starColumn[i], $"{at}的「{CargoStarsKey}」");
                var count = ShardFields.Int(counts[i], $"{at}的「{CargoCountKey}」");
                stacks.Add(new CargoStack(itemId, stars, count));
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
        }

        try
        {
            return CargoBox.Restore(stacks, items);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException($"{where}：{e.Message}", e);
        }
    }

    /// <summary>主角钱包那一块：有多少钱，以铜计。</summary>
    public static JsonObject WriteWallet(Wallet wallet)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        return new() { [CopperKey] = wallet.Copper };
    }

    /// <summary>读主角钱包那一块。记的钱为负时被拒。</summary>
    public static Wallet ReadWallet(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{WalletId}」";
        return new Wallet(Copper(shard, CopperKey, where));
    }

    /// <summary>主角欠的债那一块：还欠的本金与欠着的利息，都以铜计。</summary>
    public static JsonObject WriteDebt(Debt debt)
    {
        ArgumentNullException.ThrowIfNull(debt);
        return new() { [PrincipalKey] = debt.PrincipalCopper, [InterestKey] = debt.InterestCopper };
    }

    /// <summary>读主角欠的债那一块。本金或利息为负时被拒。</summary>
    public static Debt ReadDebt(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{DebtId}」";
        return new Debt(Copper(shard, PrincipalKey, where), Copper(shard, InterestKey, where));
    }

    /// <summary>一格以铜记的钱：要在、是整数、不为负。</summary>
    private static int Copper(JsonObject shard, string key, string where)
    {
        var copper = ShardFields.Int(ShardFields.Required(shard, key, where), $"{where}的「{key}」");
        return copper >= 0 ? copper : throw new InvalidDataException($"{where}的「{key}」记的钱是 {copper}，不得为负");
    }

    /// <summary>世界种子那一块。</summary>
    public static JsonObject WriteSeed(int seed) => new() { [WorldSeedKey] = seed };

    /// <summary>读世界种子那一块。</summary>
    public static int ReadSeed(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{SeedId}」";
        return ShardFields.Int(ShardFields.Required(shard, WorldSeedKey, where), $"{where}的「{WorldSeedKey}」");
    }

    /// <summary>日历那一块：年、季、日。</summary>
    public static JsonObject WriteCalendar(GameDate date) => new()
    {
        [YearKey] = date.Year,
        [SeasonKey] = date.Season.ToString(),
        [DayKey] = date.Day,
    };

    /// <summary>读日历那一块。记的不是日历上的一天（第 0 年、一季第 31 天这一类）时被拒。</summary>
    public static GameDate ReadCalendar(JsonObject shard)
    {
        ArgumentNullException.ThrowIfNull(shard);

        const string where = $"分片「{CalendarId}」";
        var year = ShardFields.Int(ShardFields.Required(shard, YearKey, where), $"{where}的「{YearKey}」");
        var season = ShardFields.EnumName<Season>(ShardFields.Required(shard, SeasonKey, where), $"{where}的「{SeasonKey}」");
        var day = ShardFields.Int(ShardFields.Required(shard, DayKey, where), $"{where}的「{DayKey}」");
        try
        {
            return new GameDate(year, season, day);
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new InvalidDataException($"{where}记的不是日历上的一天：{e.Message}", e);
        }
    }

    /// <summary>那片地那一块：摆法，加上每一项状态各一串。</summary>
    public static JsonObject WritePlots(PlotGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);

        var records = grid.Cells.Select(c => c.Plot.ToRecord()).ToList();
        return new JsonObject
        {
            [OriginKey] = new JsonObject { ["x"] = grid.Origin.X, ["y"] = grid.Origin.Y },
            [WidthKey] = grid.Width,
            [HeightKey] = grid.Height,
            [StateKey] = Column(records, r => JsonValue.Create(r.State.ToString())),
            [CropIdKey] = Column(records, r => JsonValue.Create(r.CropId)),
            [StageKey] = Column(records, r => JsonValue.Create(r.Stage)),
            [DaysInStageKey] = Column(records, r => JsonValue.Create(r.DaysInStage)),
            [WateredTodayKey] = Column(records, r => JsonValue.Create(r.WateredToday)),
            [WateredDaysThisCropKey] = Column(records, r => JsonValue.Create(r.WateredDaysThisCrop)),
            [DaysThisCropKey] = Column(records, r => JsonValue.Create(r.DaysThisCrop)),
            [DaysFallowKey] = Column(records, r => JsonValue.Create(r.DaysFallow)),
            [MutatedKey] = Column(records, r => JsonValue.Create(r.Mutated)),
        };
    }

    /// <summary>读那片地那一块。哪一格读不出来、或者记的几项彼此矛盾，全部问题一次列出来。</summary>
    public static PlotGrid ReadPlots(JsonObject shard, IReadOnlyDictionary<string, CropDefinition> crops)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(crops);

        const string where = $"分片「{PlotsId}」";
        var origin = ShardFields.Object(ShardFields.Required(shard, OriginKey, where), $"{where}的「{OriginKey}」");
        var originCell = new GridCell(
            ShardFields.Int(ShardFields.Required(origin, "x", $"{where}的「{OriginKey}」"), $"{where}的「{OriginKey}」的 x"),
            ShardFields.Int(ShardFields.Required(origin, "y", $"{where}的「{OriginKey}」"), $"{where}的「{OriginKey}」的 y"));
        var width = ShardFields.Int(ShardFields.Required(shard, WidthKey, where), $"{where}的「{WidthKey}」");
        var height = ShardFields.Int(ShardFields.Required(shard, HeightKey, where), $"{where}的「{HeightKey}」");
        var cells = (long)width * height;
        if (width < 1 || height < 1 || cells > int.MaxValue)
        {
            throw new InvalidDataException($"{where}记的是一片 {width}×{height} 的地，两个方向都要至少 1 格");
        }

        var count = (int)cells;
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), count, $"{where}的「{key}」");

        var states = Column(StateKey);
        var cropIds = Column(CropIdKey);
        var stages = Column(StageKey);
        var daysInStage = Column(DaysInStageKey);
        var wateredToday = Column(WateredTodayKey);
        var wateredDays = Column(WateredDaysThisCropKey);
        var daysThisCrop = Column(DaysThisCropKey);
        var daysFallow = Column(DaysFallowKey);
        var mutated = Column(MutatedKey);

        var plots = new List<Plot>(count);
        var problems = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var at = $"{where}第 {new GridCell(originCell.X + (i % width), originCell.Y + (i / width))} 格";
            try
            {
                var record = new PlotRecord(
                    State: ShardFields.EnumName<PlotState>(states[i], $"{at}的「{StateKey}」"),
                    CropId: ShardFields.StringOrNull(cropIds[i], $"{at}的「{CropIdKey}」"),
                    Stage: ShardFields.Int(stages[i], $"{at}的「{StageKey}」"),
                    DaysInStage: ShardFields.Int(daysInStage[i], $"{at}的「{DaysInStageKey}」"),
                    WateredToday: ShardFields.Bool(wateredToday[i], $"{at}的「{WateredTodayKey}」"),
                    WateredDaysThisCrop: ShardFields.Int(wateredDays[i], $"{at}的「{WateredDaysThisCropKey}」"),
                    DaysThisCrop: ShardFields.Int(daysThisCrop[i], $"{at}的「{DaysThisCropKey}」"),
                    DaysFallow: ShardFields.Int(daysFallow[i], $"{at}的「{DaysFallowKey}」"),
                    Mutated: ShardFields.Bool(mutated[i], $"{at}的「{MutatedKey}」"));
                var crop = record.CropId is string id && crops.TryGetValue(id, out var definition) ? definition : null;
                var contradictions = Plot.Problems(record, crop);
                if (contradictions.Count > 0)
                {
                    problems.Add($"{at}：{string.Join("；", contradictions)}");
                    continue;
                }

                plots.Add(Plot.Restore(record, crop));
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return problems.Count == 0
            ? PlotGrid.FromRows(originCell, width, height, plots)
            : throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
    }

    /// <summary>
    /// 主角背包那一块：随身栏那一排一格一项，网格几格宽、几格高，网格里一堆一项、带着它左上角那一格在第几列第几行，
    /// 按左上角从上到下、从左到右排。随身栏的空格种类与星数写 null、件数与序号写 0；不带品质的那一堆星数写 null；网格里的空格不记。
    /// </summary>
    /// <remarks>
    /// 位置与网格多大都写明，读回来不靠项数推：配置里的网格后来变大了，每一堆照旧在原来那一列那一行。
    /// 之后新进的东西排在哪个序号后面取各堆里最大的那个，不另存（设计仓 design/存档系统.md 的「派生量」一节）。
    /// </remarks>
    public static JsonObject WriteBag(Bag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return BagJson(bag.Carry, bag.GridWidth, bag.GridHeight, bag.Slots);
    }

    /// <summary>
    /// 读主角背包那一块。存档里的网格比现在配置的宽或高、随身栏比现在的格数多，被拒，说清两边各多大；小的照现在的大小读，
    /// 每一堆还在原来那一列那一行，随身栏后面补空格。
    /// </summary>
    /// <remarks>
    /// 别的问题分两步报，每一步一次列全：先是读不出来的 —— 哪一项类型不对、随身栏的空格却记着东西、网格里一堆没有物品标识、
    /// 左上角不在存档里那张网格里、两堆的左上角在同一格，点名随身栏第几格、网格里第几堆；都读得出来，再是与物品定义和网格
    /// 对不上的 —— 物品认不出、星数对不上、件数或序号不对、随身栏里放着占不止一格的东西、出了网格或压在一起，由
    /// <see cref="Bag"/> 读回那一步点名随身栏第几格、网格里左上角在哪一格的那一堆。
    /// </remarks>
    /// <param name="shard">背包那一块，现在的形状。</param>
    /// <param name="newGameBag">开新档时的背包：现在配置的网格多大、随身栏几格与在册物品都从它读。</param>
    public static Bag ReadBag(JsonObject shard, Bag newGameBag) => ReadBag(shard, newGameBag, $"分片「{BagId}」");

    /// <summary>读一个背包那一块，报错时开头写 <paramref name="where"/>：主角的那一个点名分片，学生的再点名是谁。见另一个重载。</summary>
    private static Bag ReadBag(JsonObject shard, Bag newGameBag, string where)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(newGameBag);

        var width = ShardFields.Int(ShardFields.Required(shard, GridWidthKey, where), $"{where}的「{GridWidthKey}」");
        var height = ShardFields.Int(ShardFields.Required(shard, GridHeightKey, where), $"{where}的「{GridHeightKey}」");
        if (width < 1 || height < 1)
        {
            throw new InvalidDataException($"{where}记的网格是 {width}×{height}，至少要 1×1");
        }

        if (width > newGameBag.GridWidth || height > newGameBag.GridHeight)
        {
            throw new InvalidDataException(
                $"{where}记的网格是 {width}×{height}，而现在配置的网格是 {newGameBag.GridWidth}×{newGameBag.GridHeight}"
                    + " —— 多出来的那一片没有地方放");
        }

        var problems = new List<string>();
        var savedCarry = ReadCells(shard, BagCarryKeys, where, "随身栏", problems);
        if (savedCarry.Length > newGameBag.CarryCount)
        {
            throw new InvalidDataException(
                $"{where}记的随身栏有 {savedCarry.Length} 格，而现在的随身栏只有 {newGameBag.CarryCount} 格 —— 多出来的那几格没有地方放");
        }

        var anchors = ReadGridStacks(shard, width, height, where, problems);
        if (problems.Count > 0)
        {
            throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
        }

        var carry = new ItemStack?[newGameBag.CarryCount];
        savedCarry.CopyTo(carry, 0);
        try
        {
            // 先照存档里那张网格核一遍（出没出网格、压没压在一起），再照现在的大小摆：每一堆还在原来那一列那一行。
            var saved = Bag.Restore(carry, width, height, anchors, newGameBag.Items);
            if (width == newGameBag.GridWidth && height == newGameBag.GridHeight)
            {
                return saved;
            }

            var resized = new ItemStack?[newGameBag.SlotCount];
            for (var cell = 0; cell < anchors.Length; cell++)
            {
                resized[(cell / width * newGameBag.GridWidth) + (cell % width)] = anchors[cell];
            }

            return Bag.Restore(carry, newGameBag.GridWidth, newGameBag.GridHeight, resized, newGameBag.Items);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException($"{where}：{e.Message}", e);
        }
    }

    /// <summary>
    /// 学生背包那一块：一个学生一行，按角色标识排。他是谁一串，他的背包一串，每一个背包的形状与主角背包那一块相同（<see cref="WriteBag"/>）。
    /// </summary>
    /// <remarks>
    /// 按行排，不拿角色标识当键：读档时分片里的键照存档默认值核，同一版缺了哪一个就拒、多出来的就丢（设计仓
    /// decisions/ADR-0015-存档的版本与缺字段口径.md）。拿标识当键的话，名册里没有的那个人的背包会被当成多出来的那一格悄悄丢掉，
    /// 名册里多了一个人又会被当成缺字段拒掉。
    /// </remarks>
    public static JsonObject WriteStudentBags(IReadOnlyDictionary<string, Bag> bags)
    {
        ArgumentNullException.ThrowIfNull(bags);
        var rows = bags.OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
        return new JsonObject
        {
            [StudentIdKey] = new JsonArray([.. rows.Select(p => JsonValue.Create(p.Key))]),
            [StudentBagKey] = new JsonArray([.. rows.Select(p => (JsonNode)WriteBag(p.Value))]),
        };
    }

    /// <summary>读学生背包那一块：每一行的背包照主角背包的读法读（<see cref="ReadBag(JsonObject, Bag)"/>），报错时点名第几行、是谁。</summary>
    /// <remarks>
    /// 记着名册里没有的人、同一个人记了两行，被拒：那一份东西没有地方放，而任何入口都不自动丢弃。名册里有、存档里没有的，给一个空背包：
    /// 往开局名册里加一个人是加内容，旧档照样打得开（设计仓 decisions/ADR-0017-版本更新对旧存档的两种后果.md）。
    /// 几行的问题一次全报，一行一处。
    /// </remarks>
    /// <param name="shard">学生背包那一块。</param>
    /// <param name="newGameBags">开新档时每个学生的背包：名册里有谁、现在配置的网格多大与在册物品都从它读。</param>
    public static IReadOnlyDictionary<string, Bag> ReadStudentBags(JsonObject shard, IReadOnlyDictionary<string, Bag> newGameBags)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(newGameBags);

        const string where = $"分片「{StudentBagsId}」";
        var ids = ShardFields.Array(ShardFields.Required(shard, StudentIdKey, where), $"{where}的「{StudentIdKey}」");
        var savedBags = ShardFields.Array(ShardFields.Required(shard, StudentBagKey, where), ids.Count, $"{where}的「{StudentBagKey}」");
        var problems = new List<string>();
        var bags = new Dictionary<string, Bag>(StringComparer.Ordinal);
        var rowOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ids.Count; i++)
        {
            var at = $"{where}第 {i + 1} 行";
            try
            {
                var id = ShardFields.StringOrNull(ids[i], $"{at}的「{StudentIdKey}」")
                    ?? throw new InvalidDataException($"{at}没有角色标识");
                if (!rowOf.TryAdd(id, i))
                {
                    problems.Add($"{at}与第 {rowOf[id] + 1} 行都记着「{id}」的背包 —— 一个人只有一个背包");
                }
                else if (!newGameBags.TryGetValue(id, out var newGameBag))
                {
                    problems.Add($"{at}记着「{id}」的背包，名册里却没有这个人 —— 那一份东西没有地方放");
                }
                else if (savedBags[i] is not JsonObject saved)
                {
                    problems.Add($"{at}（「{id}」）的背包不是一个对象");
                }
                else
                {
                    bags[id] = ReadBag(saved, newGameBag, $"{at}（「{id}」）的背包");
                }
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
        }

        foreach (var (id, newGameBag) in newGameBags)
        {
            bags.TryAdd(id, newGameBag.Clone());
        }

        return bags;
    }

    /// <summary>照现在的形状写一份背包那一块，见 <see cref="WriteBag"/>。</summary>
    /// <param name="carry">随身栏那一排每一格的那一堆。</param>
    /// <param name="width">网格几格宽。</param>
    /// <param name="height">网格几格高。</param>
    /// <param name="anchors">网格每一格记的那一堆，按格号排：一堆记在它左上角那一格。</param>
    private static JsonObject BagJson(IReadOnlyList<ItemStack?> carry, int width, int height, IReadOnlyList<ItemStack?> anchors)
    {
        var stacks = Enumerable.Range(0, anchors.Count)
            .Where(cell => anchors[cell] is not null)
            .Select(cell => (Stack: anchors[cell]!.Value, X: cell % width, Y: cell / width))
            .ToList();
        return new JsonObject
        {
            [CarryItemIdKey] = new JsonArray([.. carry.Select(s => JsonValue.Create(s?.ItemId))]),
            [CarryStarsKey] = new JsonArray([.. carry.Select(s => JsonValue.Create(s?.Stars))]),
            [CarryCountKey] = new JsonArray([.. carry.Select(s => (JsonNode)JsonValue.Create(s?.Count ?? 0))]),
            [CarryAcquiredKey] = new JsonArray([.. carry.Select(s => (JsonNode)JsonValue.Create(s?.AcquiredSequence ?? 0))]),
            [GridWidthKey] = width,
            [GridHeightKey] = height,
            [GridItemIdKey] = new JsonArray([.. stacks.Select(s => JsonValue.Create(s.Stack.ItemId))]),
            [GridStarsKey] = new JsonArray([.. stacks.Select(s => JsonValue.Create(s.Stack.Stars))]),
            [GridCountKey] = new JsonArray([.. stacks.Select(s => (JsonNode)JsonValue.Create(s.Stack.Count))]),
            [GridAcquiredKey] = new JsonArray([.. stacks.Select(s => (JsonNode)JsonValue.Create(s.Stack.AcquiredSequence))]),
            [GridXKey] = new JsonArray([.. stacks.Select(s => (JsonNode)JsonValue.Create(s.X))]),
            [GridYKey] = new JsonArray([.. stacks.Select(s => (JsonNode)JsonValue.Create(s.Y))]),
        };
    }

    /// <summary>
    /// 一格一项的那四串（种类、星数、件数、序号，按 <paramref name="keys"/> 的先后）：每一格是一堆或者空格，四串要一样长。
    /// 空格却记着东西、哪一项读不出来，记进 <paramref name="problems"/>，格号从 1 数。
    /// </summary>
    private static ItemStack?[] ReadCells(
        JsonObject shard, IReadOnlyList<string> keys, string where, string row, List<string> problems)
    {
        var itemIds = ShardFields.Array(ShardFields.Required(shard, keys[0], where), $"{where}的「{keys[0]}」");
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), itemIds.Count, $"{where}的「{key}」");

        var starColumn = Column(keys[1]);
        var counts = Column(keys[2]);
        var acquired = Column(keys[3]);

        var cells = new ItemStack?[itemIds.Count];
        for (var i = 0; i < cells.Length; i++)
        {
            var at = $"{where}{row}第 {i + 1} 格";
            try
            {
                var itemId = ShardFields.StringOrNull(itemIds[i], $"{at}的「{keys[0]}」");
                var stars = ShardFields.IntOrNull(starColumn[i], $"{at}的「{keys[1]}」");
                var count = ShardFields.Int(counts[i], $"{at}的「{keys[2]}」");
                var sequence = ShardFields.Int(acquired[i], $"{at}的「{keys[3]}」");
                if (itemId is not null)
                {
                    cells[i] = new ItemStack(itemId, stars, count, sequence);
                }
                else if (stars is not null || count != 0 || sequence != 0)
                {
                    problems.Add(
                        $"{at}是空格，星数、件数与序号却不是空的（{stars?.ToString(CultureInfo.InvariantCulture) ?? "null"} 星、{count} 件、序号 {sequence}）");
                }
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return cells;
    }

    /// <summary>
    /// 网格里那几堆，摆成存档里那张网格每一格记的那一堆（一堆记在它左上角那一格）。几串要一样长；一堆没有物品标识、
    /// 左上角不在那张网格里、两堆的左上角在同一格、哪一项读不出来，记进 <paramref name="problems"/>，点名第几堆（从 1 数）。
    /// </summary>
    private static ItemStack?[] ReadGridStacks(JsonObject shard, int width, int height, string where, List<string> problems)
    {
        var itemIds = ShardFields.Array(ShardFields.Required(shard, GridItemIdKey, where), $"{where}的「{GridItemIdKey}」");
        JsonArray Column(string key) =>
            ShardFields.Array(ShardFields.Required(shard, key, where), itemIds.Count, $"{where}的「{key}」");

        var starColumn = Column(GridStarsKey);
        var counts = Column(GridCountKey);
        var acquired = Column(GridAcquiredKey);
        var xs = Column(GridXKey);
        var ys = Column(GridYKey);

        var anchors = new ItemStack?[width * height];
        var owners = new int?[width * height];
        for (var k = 0; k < itemIds.Count; k++)
        {
            var at = $"{where}网格里第 {k + 1} 堆";
            try
            {
                var itemId = ShardFields.StringOrNull(itemIds[k], $"{at}的「{GridItemIdKey}」");
                var stars = ShardFields.IntOrNull(starColumn[k], $"{at}的「{GridStarsKey}」");
                var count = ShardFields.Int(counts[k], $"{at}的「{GridCountKey}」");
                var sequence = ShardFields.Int(acquired[k], $"{at}的「{GridAcquiredKey}」");
                var x = ShardFields.Int(xs[k], $"{at}的「{GridXKey}」");
                var y = ShardFields.Int(ys[k], $"{at}的「{GridYKey}」");
                if (itemId is null)
                {
                    problems.Add($"{at}没有物品标识 —— 网格里只记有东西的那几堆");
                    continue;
                }

                if (x < 0 || x >= width || y < 0 || y >= height)
                {
                    problems.Add($"{at}（「{itemId}」）的左上角 ({x}, {y}) 不在存档里 {width}×{height} 的网格里");
                    continue;
                }

                var cell = (y * width) + x;
                if (owners[cell] is { } other)
                {
                    problems.Add($"{at}（「{itemId}」）与第 {other + 1} 堆（「{anchors[cell]!.Value.ItemId}」）的左上角都在 ({x}, {y})");
                    continue;
                }

                owners[cell] = k;
                anchors[cell] = new ItemStack(itemId, stars, count, sequence);
            }
            catch (InvalidDataException e)
            {
                problems.Add(e.Message);
            }
        }

        return anchors;
    }

    private static JsonObject Shard(IReadOnlyDictionary<string, JsonObject> shards, string id) =>
        shards.TryGetValue(id, out var shard) && shard is not null
            ? shard
            : throw new InvalidDataException($"存档里缺分片「{id}」");

    private static JsonArray Column(IEnumerable<PlotRecord> records, Func<PlotRecord, JsonNode?> cell) =>
        new([.. records.Select(cell)]);
}
