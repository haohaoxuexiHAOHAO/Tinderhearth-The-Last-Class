using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Foundation;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 出一趟征那份需求的端到端：开新的一局，接一条、挑人、出发，打、撤离或打输，结算，回来当天再接被拒，睡一觉精力回满、委托板作废又补满。
/// </summary>
/// <remarks>
/// 委托、角色、名册、精力与作物都读工程里那几份（代码仓 data/ 下），只读不写；要的数从读进来的配置里取，不抄占位值。
/// 讨伐那一段用测试那一间小屋子与一下就打倒人的面板：这里判的是几块拼起来通不通，打得对不对在战斗那几个测试类里。
/// 世界种子与随机源都由测试给，每一条都可重复。换图、加载页、那一问与结算那一屏在引擎层，由作者照实机清单看。
/// </remarks>
public class FirstExpeditionE2ETests
{
    private const int FallowDays = 7;

    /// <summary>每个人一下就能打倒对面的人，同战斗区域那几条测试。</summary>
    private static readonly CombatConfig OneHit = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    private static readonly SkillDefinition[] OneHitAttack = [TestBattles.BasicAttackDealing(1000)];

    private static readonly GridCell Entrance = new(0, 1);
    private static readonly GridCell TargetCell = new(1, 1);

    private static readonly CommissionContent Commissions = ShippedCommissions.Content();
    private static readonly CombatContent Combat = ShippedCombat.Content();
    private static readonly IReadOnlyDictionary<string, CharacterDefinition> Characters = Combat.Characters;
    private static readonly EnergyConfig Energy = EnergyConfig.Parse(ShippedFile(EnergyConfig.ContentPath));
    private static readonly EconomyConfig Economy = EconomyConfig.Parse(ShippedFile(EconomyConfig.ContentPath));
    private static readonly RosterConfig Roster = RosterConfig.Parse(ShippedFile(RosterConfig.ContentPath));

    private static CharacterDefinition Jin => Characters[CharacterDefinition.ProtagonistId];

    private static IReadOnlyList<CharacterDefinition> Students => [.. Roster.StartingStudentIds.Select(id => Characters[id])];

    [Fact]
    public void 主路径_接无门槛那一条带一名学生_清完撤离_结算回家_当天再接被拒_睡一觉精力回满_委托板作废又补满()
    {
        var world = NewGame();
        var state = world.State;
        Assert.Equal(Commissions.Config.BoardSize, state.Commissions.Posted.Count);
        var firstBoard = state.Commissions.Posted.ToList();
        var posted = firstBoard.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));
        var template = CommissionBoard.TemplateOf(posted, Commissions);
        var cost = Commissions.CostOf(template);
        Assert.Empty(CommissionAcceptance.RefusalsFor(posted, state, Commissions));

        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);
        Assert.True(prep.Toggle(prep.Members[1]));
        Assert.Empty(prep.Refusals);
        var copies = Copies(state, posted);
        var copper = state.Wallet.Copper;
        var trip = prep.Depart();
        Assert.Same(trip, state.Expedition);
        Assert.Equal(copies - 1, Copies(state, posted));
        Assert.Equal((0, copper), (trip.DepositCopper, state.Wallet.Copper));

        var battle = Area(trip.Party);
        var target = battle.Combatants.Single(c => c.IsTarget);
        battle.UseSkill(battle.Current.BasicAttack, target);
        Assert.Equal(0, battle.TargetsLeft);
        Assert.Null(battle.Outcome);
        EndTurns(battle, 3);
        Assert.True(battle.Current.IsProtagonist);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Completed, battle.Outcome);

        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);
        Assert.True(ledger.CommissionCompleted);
        Assert.Null(state.Expedition);

        // 委托经验两人平分；目标是主角打死的，那一份击杀经验平分给在队的学生。
        var share = Commissions.DifficultyOf(template).Experience / trip.Party.Count;
        var kill = Assert.Single(battle.Kills);
        Assert.Equal(Jin.Id, kill.KillerId);
        Assert.True(kill.Experience > 0);
        Assert.Equal([(Jin.Id, share), (Students[0].Id, share + kill.Experience)], ledger.Experience.Select(g => (g.CharacterId, g.Points)));
        Assert.Empty(ledger.HomeExperience);
        Assert.Equal(CharacterGrowth.Start(Jin).Gain(share, Combat.Config.Growth).After, state.Growth.Of(Jin));
        Assert.Equal((template.RewardCopper, copper + template.RewardCopper), (ledger.RewardCopper, state.Wallet.Copper));
        Assert.Equal((trip.BackAt, ClockTime.Wake.PlusHours(cost.Hours)), (state.Time, ledger.BackAt));
        Assert.All(trip.Party, id => Assert.Equal(CapOf(id) - cost.Energy, state.EnergyLeftOf(Characters[id], Energy)));
        Assert.Equal(Commissions.DifficultyOf(template).RatingGain, ledger.RatingChange);
        Assert.All(
            state.Commissions.Posted,
            p => Assert.Contains(CommissionAcceptance.RefusalsFor(p, state, Commissions), r => r is AcceptRefusal.DepartedToday));

        Assert.True(Sleep(world).Advanced);
        var nextDay = world.State;
        Assert.Equal(ClockTime.Wake, nextDay.Time);
        Assert.False(nextDay.DepartedToday);
        Assert.All(trip.Party, id => Assert.Equal(CapOf(id), nextDay.EnergyLeftOf(Characters[id], Energy)));
        Assert.Equal(ledger.RatingAfter, nextDay.Rating);
        Assert.Equal(Commissions.Config.BoardSize, nextDay.Commissions.Posted.Count);

        // 第一天上板的那几条，过了有效那几天就作废，空出来的格子又补满。
        for (var day = 1; day < CommissionBoard.ValidDays; day++)
        {
            Assert.True(Sleep(world).Advanced);
        }

        Assert.Empty(world.State.Commissions.Posted.Intersect(firstBoard));
        Assert.Equal(Commissions.Config.BoardSize, world.State.Commissions.Posted.Count);
    }

    /// <summary>
    /// 目标还在时撤离：那一问在引擎层，这里判的是让它弹出来的那个局面（撤得了、还剩目标），与确认之后那一下。
    /// 冒险评级先放在第二档那条线上，掉一点就降回最低那一档。
    /// </summary>
    [Fact]
    public void 失败路径_没清完撤离_判撤出关卡_那一条作废_冒险评级掉_时间与精力照扣()
    {
        var world = NewGame();
        var state = world.State;
        var line = Commissions.Config.AdventureRanks[1].MinPoints;
        state.SetRating(new AdventureRating(line));
        var copper = state.Wallet.Copper;
        var (trip, template) = SetOff(state);
        var cost = Commissions.CostOf(template);
        var loss = Commissions.DifficultyOf(template).RatingLoss;
        var copies = Copies(state, trip.Commission);

        var battle = Area(trip.Party);
        Assert.Null(battle.RefusalToWithdraw());
        Assert.True(battle.TargetsLeft > 0);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);

        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);
        Assert.False(ledger.CommissionCompleted);
        Assert.Null(state.Expedition);
        Assert.Equal((0, copper), (ledger.RewardCopper, state.Wallet.Copper));
        Assert.All(ledger.Experience, g => Assert.Equal(0, g.Points));
        Assert.Equal(copies, Copies(state, trip.Commission));
        Assert.Equal(Math.Max(0, line - loss), state.Rating.Points);
        Assert.Equal(ClockTime.Wake.PlusHours(cost.Hours), state.Time);
        Assert.All(trip.Party, id => Assert.Equal(CapOf(id) - cost.Energy, state.EnergyLeftOf(Characters[id], Energy)));
    }

    /// <summary>目标站在烬旁边：轮到它时一下打倒烬，这一场判失败。</summary>
    [Fact]
    public void 失败路径_主角倒下判失败_那一条作废_时间与精力照扣()
    {
        var world = NewGame();
        var state = world.State;
        var (trip, template) = SetOff(state);
        var cost = Commissions.CostOf(template);

        var battle = Area(trip.Party);
        var jin = battle.Current;
        EndTurns(battle, trip.Party.Count);
        Assert.True(battle.Current.IsTarget);
        battle.UseSkill(battle.Current.BasicAttack, jin);
        Assert.True(jin.IsDown);
        Assert.Equal(BattleOutcome.Defeat, battle.Outcome);

        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);
        Assert.False(ledger.CommissionCompleted);
        Assert.Null(state.Expedition);
        Assert.Equal(ClockTime.Wake.PlusHours(cost.Hours), state.Time);
        Assert.All(trip.Party, id => Assert.Equal(CapOf(id) - cost.Energy, state.EnergyLeftOf(Characters[id], Energy)));

        // 敌人打倒主角不算击杀，没有委托经验，谁都没拿到经验。
        Assert.Empty(battle.Kills);
        Assert.All(ledger.Experience, g => Assert.Equal((0, g.LevelBefore), (g.Points, g.LevelAfter)));
    }

    /// <summary>学生今天剩下的精力比这一趟要的少一点：那一格点不上，一名学生都带不上就出不了发。</summary>
    [Fact]
    public void 失败路径_精力不够的学生带不上()
    {
        var state = NewGame().State;
        var posted = FreeOne(state);
        var cost = Commissions.CostOf(CommissionBoard.TemplateOf(posted, Commissions));
        var student = Students[0];
        state.SpendEnergy(student, CapOf(student.Id) - cost.Energy + 1, Energy);

        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);

        Assert.False(prep.Toggle(prep.Members.Single(m => m.Id == student.Id)));
        Assert.Contains(prep.Refusals, r => r is DepartRefusal.NoStudent);
        Assert.Throws<InvalidOperationException>(prep.Depart);
        Assert.Contains(posted, state.Commissions.Posted);
    }

    /// <summary>一直往后推，推到这一条用掉的小时加上去回不到最晚那一刻为止：那一条接不了，写明几点才回得来。</summary>
    [Fact]
    public void 失败路径_回不到最晚回来那一刻以前的那一条接不了()
    {
        var state = NewGame().State;
        var posted = FreeOne(state);
        var cost = Commissions.CostOf(CommissionBoard.TemplateOf(posted, Commissions));
        while (state.Time.PlusHours(cost.Hours).Minutes <= CommissionAcceptance.LatestReturn.Minutes)
        {
            state.AdvanceHours(1);
        }

        var late = Assert.Single(CommissionAcceptance.RefusalsFor(posted, state, Commissions).OfType<AcceptRefusal.BackTooLate>());
        Assert.Equal(state.Time.PlusHours(cost.Hours), late.BackAt);
    }

    [Fact]
    public void 失败路径_委托模板缺目标载入被拒()
    {
        var files = ShippedCommissions.Files();
        var path = files.Keys.First(k => k.StartsWith(CommissionTemplate.ContentDirectory + "/", StringComparison.Ordinal));
        var json = JsonNode.Parse(files[path])!.AsObject();
        Assert.True(json.Remove("objectiveKey"));
        files[path] = json.ToJsonString();

        var e = Assert.Throws<InvalidDataException>(() => ShippedCommissions.Content(files));
        Assert.Contains(path, e.Message, StringComparison.Ordinal);
    }

    /// <summary>那一块没接入口：出发那一下就拦住，引擎那一侧照这一串拒绝出发，那一条留在板上。</summary>
    [Fact]
    public void 失败路径_战斗区域没有入口出不了发()
    {
        IReadOnlyList<string> party = [Jin.Id, Students[0].Id];
        var layout = new BattleAreaLayout(
            HasEntrance: false,
            AllyCells: CommissionTemplate.LargestParty,
            Spots: [new AreaSpot("EnemyA", "diren1", CombatSide.Enemy, Target: true)],
            HeadIcons: party.ToHashSet(StringComparer.Ordinal));

        var problems = BattleAreaCheck.Problems(layout, CommissionTemplate.LargestParty, party, _ => true);

        Assert.Contains(problems, p => p.Contains("入口", StringComparison.Ordinal));
    }

    /// <summary>开新的一局：工程里那份委托与经济配置与开局名册，测试那个世界种子，一小片锄过的地，空背包。</summary>
    private static CurrentWorld NewGame() => new(
        WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), TestBags.Empty(), Commissions, Economy, TestCommissions.Seed,
            Students));

    /// <summary>板上与这一条一模一样的有几条：同一份模板、同一天上板、同一个特性的两条分不出来，板上可以都有。</summary>
    private static int Copies(WorldState state, PostedCommission posted) => state.Commissions.Posted.Count(p => p == posted);

    /// <summary>板上无门槛的那一条：补满时保底有一条。</summary>
    private static PostedCommission FreeOne(WorldState state) =>
        state.Commissions.Posted.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));

    /// <summary>接下无门槛的那一条，带上名册里第一名学生出发。</summary>
    private static (Expedition Trip, CommissionTemplate Template) SetOff(WorldState state)
    {
        var posted = FreeOne(state);
        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);
        Assert.True(prep.Toggle(prep.Members[1]));
        return (prep.Depart(), prep.Template);
    }

    /// <summary>
    /// 那一块战斗区域：带去的人照准备页上的先后站上我方那几格，主角站在入口；要清的那个敌人在入口旁边，另一个敌人在远处。
    /// 出手照准备页上的先后，再是目标，再是另一个敌人。钱转起来的端到端也从这里打（<see cref="Tinderhearth.Rules.Tests.Economy.MoneyFlowE2ETests"/>）。
    /// </summary>
    internal static Battle Area(IReadOnlyList<string> party)
    {
        GridCell[] allyCells = [Entrance, new(0, 2), new(0, 0)];
        List<(CharacterDefinition, CombatSide, GridCell)> positions =
        [
            .. party.Select((id, i) => (TestBattles.Character(id, agility: 9 - i), CombatSide.Ally, allyCells[i])),
            (TestBattles.Character("diren1", agility: 5), CombatSide.Enemy, TargetCell),
            (TestBattles.Character("diren2", agility: 4), CombatSide.Enemy, new GridCell(5, 0)),
        ];
        return TestBattles.Start(6, 3, [.. positions], static () => 0.0, OneHit, OneHitAttack, entrance: Entrance, targets: [TargetCell]);
    }

    internal static void EndTurns(Battle battle, int count)
    {
        for (var i = 0; i < count; i++)
        {
            battle.EndTurn();
        }
    }

    private static SettlementOutcome Sleep(CurrentWorld world) =>
        StandardSettlement.Create(
                CropSheetE2ETests.ShippedCrops(), Commissions, Students, Economy, Energy, FallowDays, () => false, _ => { }, _ => { })
            .EndDay(world, DayEndSource.Sleep);

    /// <summary>这个人没熬夜时的精力上限：这几条都是醒来就出征、回来就睡，睡下时不到 22:00，没人熬夜。</summary>
    private static int CapOf(string id) => Energy.CapOf(Characters[id].Attributes, upLateLastNight: false);

    private static string ShippedFile(string contentPath) => File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", contentPath));
}
