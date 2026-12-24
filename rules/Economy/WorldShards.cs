using System.Globalization;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>
/// 世界状态的那几个分片：日历、那片地、主角的背包、世界种子、任务系统那两块（板上的委托、每个人上一趟带的技能）、
/// 经济那三块（主角的钱包、他欠的债、家旁边的货物箱）、精力那一块（主角昨晚熬没熬夜）、图鉴那一块（见过哪一种敌人放过哪个技能）
/// 与成长那一块（每个人练到了哪，读写在 <see cref="GrowthShard"/>）。
/// 怎么写进存档、怎么读回来、存档默认值是什么。任务系统那两块的读写在 <see cref="CommissionShard"/> 与 <see cref="LoadoutShard"/>，
/// 图鉴那一块在 <see cref="SightingShard"/>，这里只把它们接进来。
/// </summary>
/// <remarks>
/// 都进正式存档：跨过一次睡眠还成立（设计仓 design/存档系统.md 的「进哪一侧」一节）。
/// 每个分片只读自己那一块，几块之间没有先后；各自读完之后才拼成一份世界。
///
/// 地块与背包那两块都按项排，每一项一串（地块是每一格上的值，从上到下、每行从左到右；背包是随身栏每一格、网格里每一堆）。
/// 这样一项状态就是分片里的一格：以后加一项，旧存档缺的正是这一格，按存档默认值补（网格里那几堆补不上，见
/// <see cref="BagGridStackKeys"/>）；形状改了的那一版，旧档由那个分片声明的升级迁过来（设计仓
/// decisions/ADR-0015-存档的版本与缺字段口径.md）。
/// </remarks>
public static class WorldShards
{
    /// <summary>日历那个分片的标识。</summary>
    public const string CalendarId = "calendar";

    /// <summary>那片地那个分片的标识。</summary>
    public const string PlotsId = "plots";

    /// <summary>主角背包那个分片的标识。</summary>
    public const string BagId = "bag";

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

    /// <summary>钱包、债与货物箱三个分片记在哪个系统名下，报错时点名用。</summary>
    private const string EconomyOwner = "经济系统";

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

    // 改成网格之前那一版（存档第 2 版）的背包：一格一项，随身栏是开头那几格。只在升级时读。
    // 那一版的品质那一串换成星数之后才摆进网格，所以这里认的是换过之后的那个键（FlatStarsKey），那一版自己没有它。
    private const int LastFlatBagVersion = 2;
    private const string FlatItemIdKey = "itemId";
    private const string FlatStarsKey = "stars";
    private const string FlatCountKey = "count";
    private const string FlatAcquiredKey = "acquired";

    // 品质还是档位标识的那几版（存档第 11 版及更早）：背包与货物箱里每一堆记的是品质那一档的标识。只在升级时读。
    private const int LastQualityIdVersion = 11;
    private const string OldFlatQualityIdKey = "qualityId";
    private const string OldCarryQualityIdKey = "carryQualityId";
    private const string OldGridQualityIdKey = "gridQualityId";
    private const string OldCargoQualityIdKey = "qualityId";

    // 变异还是品质的一个值的那几版（存档第 10 版及更早）：变了的那一株收上来记成原来那一种、变异品质，
    // 没变的是日常那一档。背包与货物箱那两块只在升级时读这几个值。
    private const int LastMutatedQualityVersion = 10;
    private const string OldMutatedQualityId = "mutated";
    private const string OldHarvestQualityId = "common";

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
    /// 以后给一堆加一项时留意：比它旧的存档缺那一串，按存档默认值补上的是一串空的，项数对不上、整份被拒 ——
    /// 所以那一版要在背包那个分片的升级里给旧档补上那一串（<see cref="Register"/>）。
    /// </remarks>
    public static readonly IReadOnlyList<string> BagGridStackKeys =
        [GridItemIdKey, GridStarsKey, GridCountKey, GridAcquiredKey, GridXKey, GridYKey];

    /// <summary>货物箱那个分片里，每一堆的每一项各一串。它与 <see cref="CargoStack"/> 的字段一一对应，有测试盯着。</summary>
    public static readonly IReadOnlyList<string> CargoKeys = [CargoItemIdKey, CargoStarsKey, CargoCountKey];

    /// <summary>
    /// 改成网格之前那一版的背包那一块：一格一项，种类、星数、件数、序号各一串，随身栏是开头那几格。星数那一串是升级时
    /// 从那一版的品质那一串换来的（<see cref="QualityIdsToStars"/>）。
    /// </summary>
    private static readonly IReadOnlyList<string> FlatBagKeys = [FlatItemIdKey, FlatStarsKey, FlatCountKey, FlatAcquiredKey];

    /// <summary>
    /// 品质还是档位标识的那几版，每一档换成几颗星，旧档名（已退役）粗劣与寻常 1 星、精良 2 星、极品 3 星、传奇 4 星
    /// （设计仓 design/背包系统.md 的「存在哪」一节）。变异那一档先在 <see cref="MutatedQualityToItems"/> 换成变异出来的那一种、
    /// 日常那一档；换不成的（那一样写了不会变异）照收成那一档算 1 星。
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> OldQualityStars = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["poor"] = 1,
        ["common"] = 1,
        ["fine"] = 2,
        ["superb"] = 3,
        ["legendary"] = 4,
        [OldMutatedQualityId] = 1,
    };

    /// <summary>把这几个分片注册进去，存档默认值取开新档时那一份世界。</summary>
    /// <param name="registry">要注册进去的那一份。</param>
    /// <param name="newGame">
    /// 开新档时那一份世界（<see cref="WorldState.NewGame"/> 交出来的）。这里当场写成一份，之后它怎么变都不影响默认值。
    /// 旧版本的存档里缺哪一片，读进来就是它的那一片：没有背包那一片的补空背包，没有种子与委托那两片的补它的种子与开局那块板，
    /// 没有带的技能那一片的补谁都还没出过征，没有钱包与债那两片的补起始资金与债务本金，没有货物箱那一片的补一个空箱，
    /// 没有精力那一片的补昨晚没熬夜，没有图鉴那一片的补什么都没见过。
    /// 改成网格之前那一版的背包那一片，升级时照它的背包网格多大、随身栏几格摆；变异还是品质的一个值的那几版，
    /// 背包与货物箱里变异品质的那几堆，照它背包里的在册物品换成变异出来的那一种；品质还是档位标识的那几版，
    /// 背包与货物箱里每一堆的品质换成几颗星。
    /// </param>
    public static void Register(SaveShardRegistry registry, WorldState newGame)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(newGame);
        if (newGame.Date != Calendar.StartDate || !newGame.Bag.IsEmpty || !newGame.Cargo.IsEmpty)
        {
            throw new ArgumentException(
                $"存档默认值要取开新档时那一份世界：开局那一天、空背包、空的货物箱，交进来的是 {newGame.Date}、"
                    + $"背包{(newGame.Bag.IsEmpty ? "空的" : "装着东西")}、货物箱{(newGame.Cargo.IsEmpty ? "空的" : "装着东西")}",
                nameof(newGame));
        }

        var calendarDefault = WriteCalendar(newGame.Date);
        var plotsDefault = WritePlots(newGame.Plots);
        var bagDefault = WriteBag(newGame.Bag);
        var seedDefault = WriteSeed(newGame.Seed);
        var commissionsDefault = CommissionShard.Write(newGame.Commissions, newGame.Rating);
        var loadoutsDefault = LoadoutShard.Write(newGame.LastBasicAttacks);
        var walletDefault = WriteWallet(newGame.Wallet);
        var debtDefault = WriteDebt(newGame.Debt);
        var cargoDefault = WriteCargo(newGame.Cargo);
        var energyDefault = WriteEnergy(newGame.UpLateLastNight);
        var sightingsDefault = SightingShard.Write(newGame.Sightings);
        var growthDefault = GrowthShard.Write(newGame.Growth);
        var newGameBag = newGame.Bag.Clone();
        registry.Register(new(
            Id: CalendarId, Owner: "日历", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)calendarDefault.DeepClone()));
        registry.Register(new(
            Id: PlotsId, Owner: "地块系统", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)plotsDefault.DeepClone()));
        registry.Register(new(
            Id: BagId, Owner: "背包系统", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)bagDefault.DeepClone(),
            Upgrade: (version, saved) => UpgradeBag(version, saved, newGameBag)));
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
            Default: () => (JsonObject)cargoDefault.DeepClone(),
            Upgrade: (version, saved) => UpgradeCargo(version, saved, newGameBag.Items)));
        registry.Register(new(
            Id: EnergyId, Owner: "精力", Side: SaveSide.FormalSave,
            Default: () => (JsonObject)energyDefault.DeepClone()));
        registry.Register(new(
            Id: SightingShard.Id, Owner: SightingShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)sightingsDefault.DeepClone()));
        registry.Register(new(
            Id: GrowthShard.Id, Owner: GrowthShard.Owner, Side: SaveSide.FormalSave,
            Default: () => (JsonObject)growthDefault.DeepClone()));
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
            [SeedId] = WriteSeed(world.Seed),
            [CommissionShard.Id] = CommissionShard.Write(world.Commissions, world.Rating),
            [LoadoutShard.Id] = LoadoutShard.Write(world.LastBasicAttacks),
            [WalletId] = WriteWallet(world.Wallet),
            [DebtId] = WriteDebt(world.Debt),
            [CargoId] = WriteCargo(world.Cargo),
            [EnergyId] = WriteEnergy(world.UpLateLastNight),
            [SightingShard.Id] = SightingShard.Write(world.Sightings),
            [GrowthShard.Id] = GrowthShard.Write(world.Growth),
        };
    }

    /// <summary>从几个分片读回一份世界。缺一个分片、或者哪一格读不出来，当场报错说清是哪一格。</summary>
    /// <param name="shards">按标识给的分片，先后不限。</param>
    /// <param name="crops">按标识找作物定义。地里那种作物找不到时，那一格读不出来。</param>
    /// <param name="newGameBag">开新档时的背包：现在配置的格数与在册物品都从它读。</param>
    /// <param name="commissions">委托模板与配置。板上那一条的模板或特性不在册时，那一条读不出来。</param>
    /// <param name="combat">讨伐要读的角色与技能。一个人上一趟带的那一个不在册、或者不是普通攻击时，那一行读不出来。</param>
    public static WorldState Read(
        IReadOnlyDictionary<string, JsonObject> shards,
        IReadOnlyDictionary<string, CropDefinition> crops,
        Bag newGameBag,
        CommissionContent commissions,
        CombatContent combat)
    {
        ArgumentNullException.ThrowIfNull(shards);
        ArgumentNullException.ThrowIfNull(crops);
        ArgumentNullException.ThrowIfNull(newGameBag);
        ArgumentNullException.ThrowIfNull(commissions);
        ArgumentNullException.ThrowIfNull(combat);

        var date = ReadCalendar(Shard(shards, CalendarId));
        var plots = ReadPlots(Shard(shards, PlotsId), crops);
        var bag = ReadBag(Shard(shards, BagId), newGameBag);
        var seed = ReadSeed(Shard(shards, SeedId));
        var (board, rating) = CommissionShard.Read(Shard(shards, CommissionShard.Id), commissions);
        var lastBasicAttacks = LoadoutShard.Read(Shard(shards, LoadoutShard.Id), combat);
        var wallet = ReadWallet(Shard(shards, WalletId));
        var debt = ReadDebt(Shard(shards, DebtId));
        var cargo = ReadCargo(Shard(shards, CargoId), newGameBag.Items);
        var upLateLastNight = ReadEnergy(Shard(shards, EnergyId));
        var sightings = SightingShard.Read(Shard(shards, SightingShard.Id), combat);
        var growth = GrowthShard.Read(Shard(shards, GrowthShard.Id), combat);
        return new WorldState(
            date, plots, bag, commissions: board, rating: rating, seed: seed, wallet: wallet, debt: debt,
            lastBasicAttacks: lastBasicAttacks, cargo: cargo, upLateLastNight: upLateLastNight, sightings: sightings, growth: growth);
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
    /// <param name="shard">背包那一块，现在的形状。更早几版的，读档时已经照背包那个分片的升级迁过来。</param>
    /// <param name="newGameBag">开新档时的背包：现在配置的网格多大、随身栏几格与在册物品都从它读。</param>
    public static Bag ReadBag(JsonObject shard, Bag newGameBag)
    {
        ArgumentNullException.ThrowIfNull(shard);
        ArgumentNullException.ThrowIfNull(newGameBag);

        const string where = $"分片「{BagId}」";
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
    /// 背包那个分片的升级，照版本依次走：变异还是品质的一个值的那几版，先把变异品质的那几堆换成变异出来的那一种
    /// （<see cref="MutatedQualityToItems"/>）；品质还是档位标识的那几版，再把品质换成几颗星（<see cref="QualityIdsToStars"/>）；
    /// 改成网格之前那一版，最后摆成现在的形状（<see cref="FlatBagToGrid"/>）。
    /// </summary>
    /// <remarks>
    /// 换值排在换形状之前：前两步只动物品与品质那几串，一格一项与网格两种形状上做法一样；摆进网格那一步读的已经是星数。
    /// 比这几步都新的就是现在的样子：别的分片改了、版本往上走时，这一片原样交回去。
    /// </remarks>
    private static JsonObject UpgradeBag(int version, JsonObject saved, Bag newGameBag)
    {
        IReadOnlyList<(string ItemIdKey, string QualityIdKey, string StarsKey)> columns = version <= LastFlatBagVersion
            ? [(FlatItemIdKey, OldFlatQualityIdKey, FlatStarsKey)]
            : [(CarryItemIdKey, OldCarryQualityIdKey, CarryStarsKey), (GridItemIdKey, OldGridQualityIdKey, GridStarsKey)];
        var bag = UpgradeStacks(version, saved, columns, newGameBag.Items);
        return version <= LastFlatBagVersion ? FlatBagToGrid(bag, newGameBag) : bag;
    }

    /// <summary>货物箱那个分片的升级：与背包那一片同样的两步换值（<see cref="UpgradeStacks"/>），形状没改过。</summary>
    private static JsonObject UpgradeCargo(int version, JsonObject saved, ItemCatalog items) =>
        UpgradeStacks(version, saved, [(CargoItemIdKey, OldCargoQualityIdKey, CargoStarsKey)], items);

    /// <summary>背包与货物箱共用的那两步换值：变异品质换成变异出来的那一种，再把品质换成几颗星。比那几版新的原样交回去。</summary>
    private static JsonObject UpgradeStacks(
        int version,
        JsonObject saved,
        IReadOnlyList<(string ItemIdKey, string QualityIdKey, string StarsKey)> columns,
        ItemCatalog items)
    {
        var stacks = version <= LastMutatedQualityVersion ? MutatedQualityToItems(saved, columns, items) : saved;
        return version <= LastQualityIdVersion ? QualityIdsToStars(stacks, columns) : stacks;
    }

    /// <summary>
    /// 品质还是档位标识的那几版：品质那一串换成星数那一串，每一档照 <see cref="OldQualityStars"/> 换，空的照旧是空的。
    /// 交回的是一份新的，交进来的那一份不改。
    /// </summary>
    /// <remarks>
    /// 认不出的那一档原样搬过去，交给读的那一步报（星数要是一个整数）；品质那一串缺了、不是一串，不搬，读的那一步报缺星数那一串。
    /// </remarks>
    private static JsonObject QualityIdsToStars(
        JsonObject saved, IReadOnlyList<(string ItemIdKey, string QualityIdKey, string StarsKey)> columns)
    {
        var upgraded = (JsonObject)saved.DeepClone();
        foreach (var (_, qualityIdKey, starsKey) in columns)
        {
            if (upgraded[qualityIdKey] is not JsonArray qualityIds)
            {
                continue;
            }

            upgraded[starsKey] = new JsonArray([.. qualityIds.Select(StarsOf)]);
            upgraded.Remove(qualityIdKey);
        }

        return upgraded;

        static JsonNode? StarsOf(JsonNode? quality) =>
            TextOf(quality) is { } id && OldQualityStars.TryGetValue(id, out var stars)
                ? JsonValue.Create(stars)
                : quality?.DeepClone();
    }

    /// <summary>
    /// 变异还是品质的一个值的那几版：品质记着变异的那几堆，换成那一种变异出来的那一种、日常那一档品质，件数与位置照旧。
    /// 交回的是一份新的，交进来的那一份不改。
    /// </summary>
    /// <remarks>
    /// 那几版里变异品质只出在收成上，现在变异出来的是另一种物品（设计仓 design/物品系统.md 的「品质是几颗星」一节）。
    /// 认不出的物品、写了不会变异的，原样留着；哪一串缺了、类型不对，也原样交给读的那一步，由它照常报。
    /// </remarks>
    /// <param name="saved">那一块，那一版的形状。</param>
    /// <param name="columns">要换的那几串：物品标识那一串与品质那一串，一项对一项；星数那一串这一步不用。</param>
    /// <param name="items">在册的物品：变成哪一种读它。</param>
    private static JsonObject MutatedQualityToItems(
        JsonObject saved, IReadOnlyList<(string ItemIdKey, string QualityIdKey, string StarsKey)> columns, ItemCatalog items)
    {
        var upgraded = (JsonObject)saved.DeepClone();
        foreach (var (itemIdKey, qualityIdKey, _) in columns)
        {
            if (upgraded[itemIdKey] is not JsonArray itemIds || upgraded[qualityIdKey] is not JsonArray qualityIds)
            {
                continue;
            }

            for (var i = 0; i < Math.Min(itemIds.Count, qualityIds.Count); i++)
            {
                if (TextOf(qualityIds[i]) == OldMutatedQualityId
                    && TextOf(itemIds[i]) is string itemId
                    && items.Items.TryGetValue(itemId, out var item)
                    && item.MutatesIntoId is string mutatedInto)
                {
                    itemIds[i] = mutatedInto;
                    qualityIds[i] = OldHarvestQualityId;
                }
            }
        }

        return upgraded;
    }

    /// <summary>一格里是字符串就交回它，别的（空、数、对象）都是 <c>null</c>。升级只认得出来的才换，认不出的留给读的那一步报。</summary>
    private static string? TextOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>
    /// 改成网格之前那一版（一格一项、随身栏是开头那几格）变成现在的形状。开头那几格（随身栏几格那么多）
    /// 进随身栏那一排，其余的按原来的格号从左上往右下摆进现在配置的网格（设计仓 design/背包系统.md「存在哪」那一节）。
    /// </summary>
    /// <remarks>
    /// 原来的格数比随身栏加网格还多就被拒，说清两边各几格：多出来的那几格没有地方放，而任何入口都不自动丢弃。
    /// 那一版的东西全占 1 格，所以按格号摆不会压在一起；物品认不出、件数不对这些留给读的那一步一起报。
    /// </remarks>
    private static JsonObject FlatBagToGrid(JsonObject saved, Bag newGameBag)
    {
        const string where = $"分片「{BagId}」（改成网格之前那一版）";
        var problems = new List<string>();
        var cells = ReadCells(saved, FlatBagKeys, where, "", problems);
        var room = newGameBag.CarryCount + newGameBag.SlotCount;
        if (cells.Length > room)
        {
            throw new InvalidDataException(
                $"{where}记的背包有 {cells.Length} 格，而现在的背包只有 {room} 格（随身栏 {newGameBag.CarryCount} 格、"
                    + $"网格 {newGameBag.GridWidth}×{newGameBag.GridHeight}）—— 多出来的那几格没有地方放");
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException($"{where}有 {problems.Count} 处读不出来：\n  " + string.Join("\n  ", problems));
        }

        var carry = new ItemStack?[newGameBag.CarryCount];
        var anchors = new ItemStack?[newGameBag.SlotCount];
        for (var i = 0; i < cells.Length; i++)
        {
            if (i < carry.Length)
            {
                carry[i] = cells[i];
            }
            else
            {
                anchors[i - carry.Length] = cells[i];
            }
        }

        return BagJson(carry, newGameBag.GridWidth, newGameBag.GridHeight, anchors);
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
