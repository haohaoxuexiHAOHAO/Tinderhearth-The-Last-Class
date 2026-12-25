using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 升级与加点那份需求的端到端：开新的一局，一天出一趟、完成委托、结算拿经验，直到烬升一级；在属性那一页给他的体质加两点、确认，
/// 下一趟上场时 HP 上限变大。失败路径：撤出关卡那一趟没有委托经验；关卡里加不了点；那一项到了上限加不上。
/// </summary>
/// <remarks>
/// 委托、角色、名册、精力、经济与作物都读工程里那几份，只读不写；要的数从读进来的配置里取，不抄起步值：烬几趟升一级照配置数出来。
/// 每一趟的讨伐用出一趟征那几条的小屋子（<see cref="FirstExpeditionE2ETests.Area"/>）：烬一下打倒目标、走回入口撤离。
/// 下一趟的 HP 上限照工程里那一份讨伐配置算（面板跟着体质走），在一间放着烬、学生与一个敌人的小屋子里看。属性那一页的按钮在引擎层，
/// 这里走它照着的那几条规则（<see cref="AllocationDraft"/>、<see cref="AttributesPage.CanAllocateIn"/>），页面由作者照实机清单看。
/// </remarks>
public class GrowthE2ETests
{
    private const int FallowDays = 7;
    private const int MostDays = 20;

    private static readonly CommissionContent Commissions = ShippedCommissions.Content();
    private static readonly CombatContent Combat = ShippedCombat.Content();
    private static readonly EnergyConfig Energy = EnergyConfig.Parse(ShippedFile(EnergyConfig.ContentPath));
    private static readonly EconomyConfig Economy = EconomyConfig.Parse(ShippedFile(EconomyConfig.ContentPath));
    private static readonly RosterConfig Roster = RosterConfig.Parse(ShippedFile(RosterConfig.ContentPath));

    private static GrowthConfig Growth => Combat.Config.Growth;

    private static CharacterDefinition Jin => Combat.Characters[CharacterDefinition.ProtagonistId];

    private static IReadOnlyList<CharacterDefinition> Students => [.. Roster.StartingStudentIds.Select(id => Combat.Characters[id])];

    [Fact]
    public void 主路径_一天一趟拿经验直到烬升一级_加两点体质确认_下一趟HP上限变大()
    {
        var world = NewGame();
        var hpBefore = HpMaxOfJin(world.State.Growth);
        ExpeditionLedger? leveled = null;
        for (var day = 0; day < MostDays && leveled is null; day++)
        {
            var ledger = CompleteOneTrip(world.State);
            Assert.True(ledger.CommissionCompleted);
            Assert.All(ledger.Experience, g => Assert.True(g.Points > 0, $"{g.CharacterId} 这一趟一点经验都没拿到"));
            if (ledger.Experience[0].LeveledUp)
            {
                leveled = ledger;
            }

            Assert.True(Sleep(world).Advanced);
        }

        Assert.NotNull(leveled);
        var state = world.State;
        var jin = state.Growth.Of(Jin);
        Assert.Equal((Jin.Level + 1, Growth.AttributePointsPerLevel), (jin.Level, jin.UnspentAttributePoints));

        // 属性那一页：在基地里加得了；给体质加两点，第三点加不了（只有两点），确认那一下一次分进去。
        Assert.True(AttributesPage.CanAllocateIn(UIContext.Base));
        var draft = new AllocationDraft();
        Assert.True(draft.TryAdd(AttributeKind.Constitution, jin, Jin, Growth));
        Assert.True(draft.TryAdd(AttributeKind.Constitution, jin, Jin, Growth));
        Assert.Equal(AllocationRefusal.NotEnoughPoints, draft.RefusalToAdd(AttributeKind.Constitution, jin, Jin, Growth));
        state.Growth.Allocate(Jin, draft.Parts, Growth);

        var after = state.Growth.Of(Jin);
        Assert.Equal((0, Jin.Attributes.Constitution + 2), (after.UnspentAttributePoints, state.AttributesOf(Jin).Constitution));
        Assert.True(HpMaxOfJin(state.Growth) > hpBefore, "体质加了两点，下一趟上场时烬的 HP 上限没变大");
        Assert.True(state.EnergyCapOf(Jin, Energy) > Energy.CapOf(Jin.Attributes, upLateLastNight: false));
    }

    /// <summary>撤出关卡：没有委托经验，没打倒过谁，谁都一点经验没拿，也不记进成长那一份。</summary>
    [Fact]
    public void 失败路径_撤出关卡那一趟没有委托经验()
    {
        var state = NewGame().State;
        var trip = SetOff(state);

        var battle = FirstExpeditionE2ETests.Area(trip.Party);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);
        var ledger = ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);

        Assert.All(ledger.Experience, g => Assert.Equal(0, g.Points));
        Assert.Empty(state.Growth.Recorded);
    }

    [Fact]
    public void 失败路径_关卡里加不了点()
    {
        Assert.False(AttributesPage.CanAllocateIn(UIContext.Level));
    }

    /// <summary>体质已经到了上限、手上还有点：体质那一项加不上，别的项照旧加得了。</summary>
    [Fact]
    public void 失败路径_那一项到了上限加不上()
    {
        var full = CharacterGrowth.Start(Jin) with
        {
            UnspentAttributePoints = 5,
            Allocated = CharacterAttributes.Zero with { Constitution = Growth.AttributeMax - Jin.Attributes.Constitution },
        };
        var draft = new AllocationDraft();

        Assert.Equal(Growth.AttributeMax, full.AttributesOn(Jin).Constitution);
        Assert.Equal(AllocationRefusal.OverMax, draft.RefusalToAdd(AttributeKind.Constitution, full, Jin, Growth));
        Assert.False(draft.TryAdd(AttributeKind.Constitution, full, Jin, Growth));
        Assert.True(draft.TryAdd(AttributeKind.Strength, full, Jin, Growth));
    }

    /// <summary>接下无门槛的那一条、带名册里第一名学生去，烬一下打倒目标、走回入口撤离，结算。</summary>
    private static ExpeditionLedger CompleteOneTrip(WorldState state)
    {
        var trip = SetOff(state);
        var battle = FirstExpeditionE2ETests.Area(trip.Party);
        battle.UseSkill(battle.Current.BasicAttack, battle.Combatants.Single(c => c.IsTarget));
        FirstExpeditionE2ETests.EndTurns(battle, 3);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Completed, battle.Outcome);
        return ExpeditionSettlement.Settle(state, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy);
    }

    private static Expedition SetOff(WorldState state)
    {
        var posted = state.Commissions.Posted.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));
        var prep = new ExpeditionPrep(posted, state, Commissions, Combat, Jin, Students, Energy);
        Assert.True(prep.Toggle(prep.Members[1]));
        return prep.Depart();
    }

    /// <summary>照这一份成长在一间小屋子里开打，烬上场时的 HP 上限：面板照工程里那一份配置、跟着属性走。</summary>
    private static int HpMaxOfJin(PartyGrowth growth)
    {
        var room = BattleRoom.Create(
            TestBattles.Floor(3, 1),
            [],
            [
                new StartingPosition(new GridCell(0, 0), Jin.Id, CombatSide.Ally, Target: false),
                new StartingPosition(new GridCell(1, 0), Students[0].Id, CombatSide.Ally, Target: false),
                new StartingPosition(new GridCell(2, 0), "diren1", CombatSide.Enemy, Target: false),
            ],
            Combat.Characters);
        return Battle.Start(room, Combat, TestBattles.NoRolls, growth, loot: null).Combatants[0].Panel.HpMax;
    }

    private static CurrentWorld NewGame() => new(
        WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), TestBags.Empty(), Commissions, Economy, TestCommissions.Seed,
            Students));

    private static SettlementOutcome Sleep(CurrentWorld world) =>
        StandardSettlement.Create(
                CropSheetE2ETests.ShippedCrops(), Commissions, Students, Economy, Energy, FallowDays, () => false, _ => { }, _ => { })
            .EndDay(world, DayEndSource.Sleep);

    private static string ShippedFile(string contentPath) => File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", contentPath));
}
