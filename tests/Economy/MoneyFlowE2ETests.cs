using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Config;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.Tests.UI;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 钱转起来那份需求的端到端：开一局新的，钱包里是起始资金、账上记着本金；订种子，钱少了、货在货物箱；拿进背包、播下、按天长熟、
/// 收上来；卖给补给队，钱多了；接一条要押金的委托、出发付押金，完成了押金与报酬一起回来；还一笔债；过完两季，第二季末那一晚记一次利息，
/// 按还欠的本金算。失败路径各一条：订货钱不够、押金付不起、背包放不下、还债钱不够、卖不了、撤出关卡。
/// </summary>
/// <remarks>
/// 作物、物品、委托、讨伐、名册、精力、背包与经济读的都是工程里那几份（代码仓 data/ 下），只读不写；要的数从读进来的配置里取，不抄起步值。
/// 冒险评级不归这一份：要押金的那一档要评级够，测试直接把评级放到那一档的线上。讨伐那一段用测试那一间小屋子与一下就打倒人的面板，
/// 同 <see cref="FirstExpeditionE2ETests"/>：这里判的是钱在几块之间转得对不对，打得对不对在战斗那几个测试类里。
/// 世界种子与随机源都由测试给，每一条都可重复；每一夜照游戏里那样写一次档，写进内存、不碰真文件。几页界面在引擎层，
/// 由作者照设计仓 reference/godot/钱转起来.md 的「跑一遍验收」看。
/// </remarks>
public class MoneyFlowE2ETests
{
    private const int FallowDays = 7;

    private static readonly HarvestYieldRule Yield = new(BaseCount: 4, MinWaterFactor: 0.5, MaxWaterFactor: 1.0);

    private static readonly ItemCatalog Items = ShippedItems.Load();
    private static readonly IReadOnlyDictionary<string, CropDefinition> Crops = CropSheetE2ETests.ShippedCrops();
    private static readonly CommissionContent Commissions = ShippedCommissions.Content();
    private static readonly CombatContent Combat = ShippedCombat.Content();
    private static readonly IReadOnlyDictionary<string, CharacterDefinition> Characters = Combat.Characters;
    private static readonly EnergyConfig Energy = EnergyConfig.Parse(ShippedFile(EnergyConfig.ContentPath));
    private static readonly EconomyConfig Economy = EconomyConfig.Parse(ShippedFile(EconomyConfig.ContentPath));
    private static readonly RosterConfig Roster = RosterConfig.Parse(ShippedFile(RosterConfig.ContentPath));
    private static readonly GameConfig Game = GameConfig.Parse(ShippedFile("config/game.json"));

    private static readonly TextCatalog Text = new(
        ContentJson.Parse<Dictionary<string, string>>(ShippedFile("text/zh-CN.json"), "text/zh-CN.json"));

    /// <summary>播下去的那两格。</summary>
    private static readonly GridCell[] Field = [new(0, 0), new(1, 0)];

    private static CharacterDefinition Jin => Characters[CharacterDefinition.ProtagonistId];

    private static IReadOnlyList<CharacterDefinition> Students => [.. Roster.StartingStudentIds.Select(id => Characters[id])];

    /// <summary>货架上有价、春季种得了、收成也有价的那几样种子，长得快的在前。</summary>
    private static IReadOnlyList<(ShelfItem Seed, CropDefinition Crop)> SpringSeeds =>
    [
        .. GeneralStore.Shelf(Crops.Values, Items)
            .Select(seed => (Seed: seed, Crop: CropDefinition.BySeed(Crops)[seed.ItemId]))
            .Where(p => p.Crop.Seasons.Contains(Season.Spring)
                && Prices.DealOf(p.Seed.ItemId, p.Seed.QualityId, Items) is not null
                && Items.Items[p.Crop.YieldItemId].BasePriceCopper is not null)
            .OrderBy(p => p.Crop.DaysToFirstRipe)
            .ThenBy(p => p.Seed.ItemId, StringComparer.Ordinal),
    ];

    [Fact]
    public void 主路径_开局有钱有债_订种子种出来卖掉_接委托付押金完成拿回_还一笔_第二季末记一次利息()
    {
        var run = new Run();
        var state = run.World.State;

        // 开一局新的：钱包里是起始资金，账上记着本金、还没有利息。
        Assert.Equal(Economy.StartCopper, state.Wallet.Copper);
        Assert.Equal((Economy.DebtPrincipalCopper, 0), (state.Debt.PrincipalCopper, state.Debt.InterestCopper));

        // 订两件种子：钱少了那一笔，货落进家旁边的货物箱。
        var (seed, crop) = SpringSeeds[0];
        var ordered = Assert.IsType<OrderResult.Ordered>(Ordering.Place(state, seed, Field.Length, Items));
        Assert.Equal(Economy.StartCopper - ordered.TotalCopper, state.Wallet.Copper);
        var delivered = Assert.Single(state.Cargo.Stacks);
        Assert.Equal((seed.ItemId, Field.Length), (delivered.ItemId, delivered.Count));

        // 从货物箱拿进随身栏第一格，播下两格，睡到长熟。
        Assert.Equal(CargoTakeResult.Taken, CargoTaking.Take(state, 0, BagPlace.Carry(0)));
        Assert.Empty(state.Cargo.Stacks);
        foreach (var cell in Field)
        {
            Assert.Equal(PlantResult.Planted, Planting.TryPlantFromBag(PlotAt(state, cell), state.Bag, 0, SeedOf));
        }

        for (var night = 0; night < crop.DaysToFirstRipe; night++)
        {
            run.Sleep();
        }

        // 收上来，整堆卖给补给队：钱多了卖掉的那几笔。睡过之后世界换了一份，现读。
        state = run.World.State;
        foreach (var cell in Field)
        {
            Assert.Equal(HarvestStatus.Stored, Harvesting.ByProtagonist(PlotAt(state, cell), crop, Yield, state.Bag).Status);
        }

        var beforeSale = state.Wallet.Copper;
        var earned = 0;
        while (PlaceOf(state.Bag, crop.YieldItemId) is { } place)
        {
            earned += Assert.IsType<SaleResult.Sold>(Selling.Sell(state, place, Items)).TotalCopper;
        }

        Assert.True(earned > 0);
        Assert.Equal(beforeSale + earned, state.Wallet.Copper);

        // 接一条要押金的委托：出发那一刻钱少了押金那一笔；清完撤离，押金与报酬一起回来。
        var posted = run.PostedWithDeposit();
        state = run.World.State;
        var template = CommissionBoard.TemplateOf(posted, Commissions);
        var deposit = Commissions.DepositOf(template);
        RaiseRatingFor(state, template);
        Assert.Empty(CommissionAcceptance.RefusalsFor(posted, state, Commissions));
        var beforeTrip = state.Wallet.Copper;
        var trip = SetOff(state, posted);
        Assert.Equal((deposit, beforeTrip - deposit), (trip.DepositCopper, state.Wallet.Copper));

        var battle = FirstExpeditionE2ETests.Area(trip.Party);
        battle.UseSkill(battle.Current.BasicAttack, battle.Combatants.Single(c => c.IsTarget));
        FirstExpeditionE2ETests.EndTurns(battle, 3);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Completed, battle.Outcome);
        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);
        Assert.Equal((true, template.RewardCopper), (ledger.DepositRefunded, ledger.RewardCopper));
        Assert.Equal(beforeTrip + template.RewardCopper, state.Wallet.Copper);

        // 在游戏菜单里还一笔：钱少了那一笔，本金少了那一笔（还没有利息可抵）。
        var step = Assert.IsType<RepayChoice.Step>(DebtPage.Choices(Economy)[0]);
        var beforeRepay = state.Wallet.Copper;
        Assert.IsType<RepayResult.Repaid>(Repaying.Repay(state, step));
        var principal = Economy.DebtPrincipalCopper - step.Copper;
        Assert.Equal(beforeRepay - step.Copper, state.Wallet.Copper);
        Assert.Equal((principal, 0), (state.Debt.PrincipalCopper, state.Debt.InterestCopper));

        // 过完两季：春季最后那一晚不记（第一季免息），夏季最后那一晚按还欠的本金记一次。
        Assert.Equal(Season.Spring, state.Date.Season);
        while (run.World.State.Date != new GameDate(1, Season.Autumn, 1))
        {
            run.Sleep();
        }

        var expected = decimal.ToInt32(decimal.Floor(principal * (decimal)Economy.DebtQuarterlyRate));
        Assert.True(expected > 0);
        Assert.Equal(0, run.SummaryOf(new GameDate(1, Season.Spring, Calendar.DaysPerSeason)).InterestCopper);
        Assert.Equal(expected, run.SummaryOf(new GameDate(1, Season.Summer, Calendar.DaysPerSeason)).InterestCopper);
        Assert.Equal(expected, run.Summaries.Sum(s => s.InterestCopper));
        Assert.Equal((principal, expected), (run.World.State.Debt.PrincipalCopper, run.World.State.Debt.InterestCopper));

        // 关掉游戏再进来：读回最后那一夜写的档，钱与债都对得上。
        var back = run.LoadLastSave();
        Assert.Equal(run.World.State.Wallet.Copper, back.Wallet.Copper);
        Assert.Equal((principal, expected), (back.Debt.PrincipalCopper, back.Debt.InterestCopper));
    }

    [Fact]
    public void 失败路径_订货钱不够只拒不扣()
    {
        var state = new Run().World.State;
        var seed = SpringSeeds[0].Seed;
        var unit = Ordering.QuoteOf(state.Wallet, seed, 1, Items).UnitCopper!.Value;
        Assert.True(state.Wallet.TrySpend(state.Wallet.Copper - (unit - 1)));

        Assert.Equal(new OrderResult.ShortOfMoney(1), Ordering.Place(state, seed, 1, Items));
        Assert.Equal(unit - 1, state.Wallet.Copper);
        Assert.Empty(state.Cargo.Stacks);
    }

    /// <summary>评级够了、钱比押金少 1 铜：那一条接不了，板上那一条写还差多少；无门槛那一条照样接得了。</summary>
    [Fact]
    public void 失败路径_押金付不起接不了_写差多少_无门槛那一条照样接得了()
    {
        var run = new Run();
        var posted = run.PostedWithDeposit();
        var state = run.World.State;
        var template = CommissionBoard.TemplateOf(posted, Commissions);
        RaiseRatingFor(state, template);
        Assert.True(state.Wallet.TrySpend(state.Wallet.Copper - (Commissions.DepositOf(template) - 1)));

        Assert.Equal(new AcceptRefusal.DepositShort(1), Assert.Single(CommissionAcceptance.RefusalsFor(posted, state, Commissions)));
        var row = CommissionBoardPage.Rows(state, Commissions, Text).First(r => r.Posted == posted);
        Assert.False(row.Acceptable);
        Assert.Contains(MoneyText.Of(1, Text), row.RefusalLine);
        var free = state.Commissions.Posted.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));
        Assert.Empty(CommissionAcceptance.RefusalsFor(free, state, Commissions));
    }

    /// <summary>背包每一格都满着一样东西：订来的那一样拿不进去，一件不少地留在货物箱里。</summary>
    [Fact]
    public void 失败路径_背包放不下时货留在货物箱()
    {
        var state = new Run().World.State;
        var (filler, other) = (SpringSeeds[0].Seed, SpringSeeds[1].Seed);
        var limit = Items.Items[filler.ItemId].StackLimit;
        var stacks = 0;
        while (state.Bag.TryAdd(filler.ItemId, filler.QualityId, limit))
        {
            stacks++;
        }

        Assert.Equal(state.Bag.CarryCount + state.Bag.SlotCount, stacks);
        Assert.IsType<OrderResult.Ordered>(Ordering.Place(state, other, 1, Items));

        Assert.Equal(CargoTakeResult.Blocked, CargoTaking.Take(state, 0, BagPlace.Carry(0)));
        Assert.Equal(CargoTakeResult.Blocked, CargoTaking.Take(state, 0, BagPlace.Grid(0)));
        var left = Assert.Single(state.Cargo.Stacks);
        Assert.Equal((other.ItemId, 1), (left.ItemId, left.Count));
        Assert.DoesNotContain(state.Bag.Carry.Concat(state.Bag.Slots), s => s?.ItemId == other.ItemId);
    }

    [Fact]
    public void 失败路径_还债钱不够被拒_钱与债一个铜都不动()
    {
        var state = new Run().World.State;
        var step = Assert.IsType<RepayChoice.Step>(DebtPage.Choices(Economy)[0]);
        Assert.True(state.Wallet.TrySpend(state.Wallet.Copper - (step.Copper - 1)));

        Assert.Equal(new RepayResult.Refused(new RepayRefusal.ShortOfMoney(1)), Repaying.Repay(state, step));
        Assert.Equal(step.Copper - 1, state.Wallet.Copper);
        Assert.Equal((Economy.DebtPrincipalCopper, 0), (state.Debt.PrincipalCopper, state.Debt.InterestCopper));
    }

    /// <summary>
    /// 还没有价的拿工程里一样没给价的宝石；定义上不能卖的工程里还没有，换一份物品表，把一样收成改成不能卖，别的照旧。
    /// 两样都被拒，背包与钱包都不动。
    /// </summary>
    [Fact]
    public void 失败路径_不能卖的与还没有价的被拒_背包与钱包都不动()
    {
        var state = new Run().World.State;
        var quality = Items.Qualities.First().Id;
        var gem = Items.Items.Values.Where(i => i.BasePriceCopper is null).OrderBy(i => i.Id, StringComparer.Ordinal).First();
        var harvest = Items.Items[SpringSeeds[0].Crop.YieldItemId];
        var items = ItemCatalog.Build(
            [.. Items.Items.Values.Select(item => item.Id == harvest.Id ? item with { Sellable = false } : item)],
            Items.Categories.Values,
            Items.Rarities,
            Items.Qualities,
            PaletteFile.ReadPalette().BandOf);
        Assert.True(state.Bag.TryAdd(gem.Id, gem.HasQuality ? quality : null, 1));
        Assert.True(state.Bag.TryAdd(harvest.Id, harvest.HasQuality ? quality : null, 1));
        var copper = state.Wallet.Copper;

        Assert.Equal(new SaleResult.Refused(SaleRefusal.NoPrice), Selling.Sell(state, PlaceOf(state.Bag, gem.Id)!.Value, items));
        Assert.Equal(new SaleResult.Refused(SaleRefusal.NotSellable), Selling.Sell(state, PlaceOf(state.Bag, harvest.Id)!.Value, items));
        Assert.Equal(copper, state.Wallet.Copper);
        Assert.NotNull(PlaceOf(state.Bag, gem.Id));
        Assert.NotNull(PlaceOf(state.Bag, harvest.Id));
    }

    [Fact]
    public void 失败路径_撤出关卡押金不退_没有报酬()
    {
        var run = new Run();
        var posted = run.PostedWithDeposit();
        var state = run.World.State;
        var template = CommissionBoard.TemplateOf(posted, Commissions);
        var deposit = Commissions.DepositOf(template);
        RaiseRatingFor(state, template);
        var before = state.Wallet.Copper;
        var trip = SetOff(state, posted);

        var battle = FirstExpeditionE2ETests.Area(trip.Party);
        Assert.True(battle.TargetsLeft > 0);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);
        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);

        Assert.Equal((deposit, false, 0), (ledger.DepositCopper, ledger.DepositRefunded, ledger.RewardCopper));
        Assert.Equal(before - deposit, state.Wallet.Copper);
    }

    /// <summary>冒险评级不归这一份：把它放到接得到这一条难度的那一档的线上。</summary>
    private static void RaiseRatingFor(WorldState state, CommissionTemplate template) =>
        state.SetRating(new AdventureRating(Commissions.Config.RankNeededFor(template.DifficultyId).MinPoints));

    /// <summary>接下这一条，带上名册里第一名学生出发。</summary>
    private static Expedition SetOff(WorldState state, PostedCommission posted)
    {
        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);
        Assert.True(prep.Toggle(prep.Members[1]));
        return prep.Depart();
    }

    private static CropDefinition? SeedOf(string itemId) => CropDefinition.BySeed(Crops).GetValueOrDefault(itemId);

    private static Plot PlotAt(WorldState state, GridCell cell) =>
        state.Plots.TryGet(cell, out var plot) ? plot : throw new InvalidOperationException($"没有 {cell} 这一格");

    /// <summary>背包里这一样的第一堆在哪：先找随身栏那一排，再找网格；没有是 <c>null</c>。</summary>
    private static BagPlace? PlaceOf(Bag bag, string itemId)
    {
        for (var i = 0; i < bag.Carry.Count; i++)
        {
            if (bag.Carry[i]?.ItemId == itemId)
            {
                return BagPlace.Carry(i);
            }
        }

        for (var i = 0; i < bag.Slots.Count; i++)
        {
            if (bag.Slots[i]?.ItemId == itemId)
            {
                return BagPlace.Grid(i);
            }
        }

        return null;
    }

    private static string ShippedFile(string contentPath) => File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", contentPath));

    /// <summary>一局：开新档那一份世界、每日结算那唯一的入口，每一夜写的档与醒来交出的摘要都留着。</summary>
    private sealed class Run
    {
        private readonly SaveShardRegistry _registry = new();
        private readonly WorldState _newGame;
        private readonly DailySettlement _settlement;
        private string? _saved;

        public Run()
        {
            _newGame = WorldState.NewGame(
                PlotGrid.Rectangle(new GridCell(0, 0), width: Field.Length, height: 1, PlotState.Tilled),
                Bag.NewGame(Game, Items, CarrySlotBar.SlotCount),
                Commissions,
                Economy,
                TestCommissions.Seed,
                Students);
            WorldShards.Register(_registry, _newGame);
            _settlement = StandardSettlement.Create(
                Crops, Commissions, Students, Economy, TestEnergy.Config, FallowDays, () => false,
                world => _saved = BaseSave.Write(_registry, world), Summaries.Add);
            World = new CurrentWorld(_newGame.Clone());
        }

        public CurrentWorld World { get; }

        /// <summary>醒来那一步交出的摘要，一夜一份，照先后。</summary>
        public List<SettlementSummary> Summaries { get; } = [];

        /// <summary>睡一觉：走结算那唯一的入口，这一天必须推进。</summary>
        public void Sleep()
        {
            var outcome = _settlement.EndDay(World, DayEndSource.Sleep);
            Assert.True(outcome.Advanced, outcome.Reason);
        }

        /// <summary>结算那一天是 <paramref name="settled"/> 的那一份摘要。</summary>
        public SettlementSummary SummaryOf(GameDate settled) => Summaries.Single(s => s.SettledDate == settled);

        /// <summary>读回最后那一夜写的档。</summary>
        public WorldState LoadLastSave() =>
            BaseSave.LoadOrNew(_saved ?? throw new InvalidOperationException("还没睡过，没有档可读"), _registry, Crops, Commissions,
                Combat, _newGame);

        /// <summary>
        /// 板上第一条要押金的委托。板是照世界种子与日期掷的，今天板上没有就睡一夜再看；
        /// 委托有效那几天过两轮还没有，就是工程里的模板或补满条数变了。
        /// </summary>
        public PostedCommission PostedWithDeposit()
        {
            for (var night = 0; ; night++)
            {
                var found = World.State.Commissions.Posted
                    .FirstOrDefault(p => Commissions.DepositOf(CommissionBoard.TemplateOf(p, Commissions)) > 0);
                if (found is not null)
                {
                    return found;
                }

                Assert.True(night < 2 * CommissionBoard.ValidDays, "委托有效那几天过了两轮，板上还没有一条要押金的");
                Sleep();
            }
        }
    }
}
