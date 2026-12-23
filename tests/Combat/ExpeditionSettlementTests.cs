using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 一趟出征的结算：三种收场都照表扣时间与去了的人的精力，委托完成或作废、都从手上拿掉，冒险评级照难度涨或掉、跨线升降一档、
/// 最低 E；委托完成时押金与报酬一起进主角的钱包，撤出关卡与失败不退押金、没有报酬；经验照收场分、够了就升级；
/// 结算过之后今天不能再出征。
/// </summary>
/// <remarks>
/// 每一种收场的后果在设计仓 design/任务系统.md 的「三种收场」一节。用的是测试那一份委托：无门槛那一条 3 小时、
/// 每人 20 点精力、不收押金；高那一档 6 小时、每人 40 点、押金 40 铜；每一条报酬 10 铜。完成涨 10 点、失败掉 5 点，
/// 攒到 40 点是 d 档。体质 5 的人精力上限是 40 + 6 × 5 = 70。除了写明的，每一趟都是主角带 a 去，b 留在家里；钱包是开新档时那一个。
/// 委托经验无门槛那一档 60、高那一档 120；升级照 <see cref="TestBattles.Growth"/>：每一级 100，没出战的补平均的一半。
/// </remarks>
public class ExpeditionSettlementTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);
    private static readonly EnergyConfig Energy = TestEnergy.Config;
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
    private static readonly CharacterDefinition A = TestCharacters.Definition("a", constitution: 5);
    private static readonly CharacterDefinition B = TestCharacters.Definition("b", constitution: 5);

    private static readonly PostedCommission Free = new(TestCommissions.Free, Day, "plain");
    private static readonly PostedCommission Hard = new(TestCommissions.HardA, Day, "plain");

    /// <summary>
    /// 板上无门槛与高那一档各一条，冒险评级 <paramref name="points"/> 点；主角带 <paramref name="going"/> 那几名学生（不给就是 a）
    /// 去了 <paramref name="templateId"/> 那一条。
    /// </summary>
    private static WorldState SetOff(
        string templateId, int points = 40, CommissionContent? content = null, IReadOnlyList<string>? going = null)
    {
        content ??= TestCommissions.Content;
        var world = new WorldState(
            Day,
            PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
            TestBags.Empty(),
            CommissionBoard.Restore([Free, Hard]),
            new AdventureRating(points),
            TestCommissions.Seed,
            TestEconomy.NewWallet(),
            TestEconomy.NewDebt());
        var prep = new ExpeditionPrep(
            new PostedCommission(templateId, Day, "plain"), world, content, TestCommissions.Combat, Jin, [A, B], Energy);
        foreach (var id in going ?? ["a"])
        {
            Assert.True(prep.Toggle(prep.Members.Single(m => m.Id == id)));
        }

        prep.Depart();
        return world;
    }

    /// <summary>结算：名册里的学生是 a 与 b，那一场打死的敌人照给的那几条，不给就是一个都没打死。</summary>
    private static ExpeditionLedger Settle(
        WorldState world, BattleOutcome outcome, CommissionContent? content = null, IReadOnlyList<Kill>? kills = null) =>
        ExpeditionSettlement.Settle(world, outcome, kills ?? [], content ?? TestCommissions.Content, TestCommissions.Combat, [A, B], Energy);

    private static string RankOf(AdventureRating rating) => rating.RankIn(TestCommissions.Config).Id;

    /// <summary>高那一档 6 小时、每人 40 点：6:30 去，12:30 回来；去了的两人从 70 扣到 30，留在家里的 b 不扣。</summary>
    [Theory]
    [InlineData(BattleOutcome.Completed)]
    [InlineData(BattleOutcome.Retreated)]
    [InlineData(BattleOutcome.Defeat)]
    public void 三种收场都照表扣时间与去了的每个人的精力(BattleOutcome outcome)
    {
        var world = SetOff(TestCommissions.HardA);

        Settle(world, outcome);

        Assert.Equal(ClockTime.At(12, 30), world.Time);
        Assert.Equal((30, 30, 70), (world.EnergyLeftOf(Jin, Energy), world.EnergyLeftOf(A, Energy), world.EnergyLeftOf(B, Energy)));
    }

    [Fact]
    public void 账上记着成了哪一种_用掉几小时_每人扣了几点_冒险评级涨掉几点()
    {
        var world = SetOff(TestCommissions.HardA);

        var ledger = Settle(world, BattleOutcome.Retreated);

        Assert.Equal(Hard, ledger.Commission);
        Assert.Equal(BattleOutcome.Retreated, ledger.Outcome);
        Assert.Equal((6, ClockTime.At(12, 30)), (ledger.Hours, ledger.BackAt));
        Assert.Equal([new SpentEnergy(CharacterDefinition.ProtagonistId, 40), new SpentEnergy("a", 40)], ledger.Energy);
        Assert.Equal((40, 35, -5), (ledger.RatingBefore.Points, ledger.RatingAfter.Points, ledger.RatingChange));
    }

    /// <summary>那一条出发时已经离开委托板：完成与作废都不回到板上，板上只剩没去的那一条。</summary>
    [Theory]
    [InlineData(BattleOutcome.Completed, true)]
    [InlineData(BattleOutcome.Retreated, false)]
    [InlineData(BattleOutcome.Defeat, false)]
    public void 成功的那一条完成_撤出关卡与失败的作废_都从手上拿掉(BattleOutcome outcome, bool completed)
    {
        var world = SetOff(TestCommissions.HardA);
        Assert.NotNull(world.Expedition);

        var ledger = Settle(world, outcome);

        Assert.Equal(completed, ledger.CommissionCompleted);
        Assert.Null(world.Expedition);
        Assert.Equal([Free], world.Commissions.Posted);
    }

    [Fact]
    public void 结算过之后今天不能再出征()
    {
        var world = SetOff(TestCommissions.Free);

        Settle(world, BattleOutcome.Completed);

        Assert.Contains(
            CommissionAcceptance.RefusalsFor(Hard, world, TestCommissions.Content), r => r is AcceptRefusal.DepartedToday);
    }

    /// <summary>35 点在 e 档，完成一条涨 10 点到 45，跨过 40 那条线升到 d 档。</summary>
    [Fact]
    public void 成功涨冒险评级_跨过一档的线就升一档()
    {
        var world = SetOff(TestCommissions.Free, points: 35);

        var ledger = Settle(world, BattleOutcome.Completed);

        Assert.Equal(45, world.Rating.Points);
        Assert.Equal(world.Rating, ledger.RatingAfter);
        Assert.Equal(("e", "d"), (RankOf(ledger.RatingBefore), RankOf(world.Rating)));
    }

    /// <summary>42 点在 d 档，撤出关卡与失败都掉 5 点到 37，掉到 40 那条线以下降回 e 档。</summary>
    [Theory]
    [InlineData(BattleOutcome.Retreated)]
    [InlineData(BattleOutcome.Defeat)]
    public void 撤出关卡与失败掉冒险评级_掉到线以下就降一档(BattleOutcome outcome)
    {
        var world = SetOff(TestCommissions.Free, points: 42);

        Settle(world, outcome);

        Assert.Equal(37, world.Rating.Points);
        Assert.Equal("e", RankOf(world.Rating));
    }

    /// <summary>3 点失败要掉 5 点，只掉到 0：最低是 e 档那条线。</summary>
    [Fact]
    public void 最低是E_扣不到零以下()
    {
        var world = SetOff(TestCommissions.Free, points: 3);

        var ledger = Settle(world, BattleOutcome.Defeat);

        Assert.Equal(0, world.Rating.Points);
        Assert.Equal(-3, ledger.RatingChange);
        Assert.Equal("e", RankOf(world.Rating));
    }

    /// <summary>高那一档改成完成涨 30、失败掉 15，无门槛那一档照旧涨 10、掉 5：都从 40 点去，去的是哪一档就照哪一档加扣。</summary>
    [Theory]
    [InlineData(TestCommissions.HardA, BattleOutcome.Completed, 70)]
    [InlineData(TestCommissions.HardA, BattleOutcome.Defeat, 25)]
    [InlineData(TestCommissions.Free, BattleOutcome.Completed, 50)]
    [InlineData(TestCommissions.Free, BattleOutcome.Defeat, 35)]
    public void 涨多少掉多少照这一条的难度查表(string templateId, BattleOutcome outcome, int points)
    {
        var low = TestCommissions.Config.Difficulties[0];
        var high = TestCommissions.Config.Difficulties[1] with { RatingGain = 30, RatingLoss = 15 };
        var content = CommissionContent.Build(TestCommissions.Content.Templates, TestCommissions.Config with { Difficulties = [low, high] });
        var world = SetOff(templateId, points: 40, content);

        Settle(world, outcome, content);

        Assert.Equal(points, world.Rating.Points);
    }

    /// <summary>
    /// 高那一档押金 40、报酬 10：出发时钱包少了 40；完成了押金与报酬一起回来，比出发前多 10；撤出关卡与失败押金不退、
    /// 没有报酬，比出发前少 40。无门槛那一条不收押金：完成了多 10，没成的一个铜都不变。
    /// </summary>
    [Theory]
    [InlineData(TestCommissions.HardA, BattleOutcome.Completed, 40, true, 10, 10)]
    [InlineData(TestCommissions.HardA, BattleOutcome.Retreated, 40, false, 0, -40)]
    [InlineData(TestCommissions.HardA, BattleOutcome.Defeat, 40, false, 0, -40)]
    [InlineData(TestCommissions.Free, BattleOutcome.Completed, 0, false, 10, 10)]
    [InlineData(TestCommissions.Free, BattleOutcome.Retreated, 0, false, 0, 0)]
    public void 完成时押金与报酬进钱包_撤出关卡与失败押金不退_没有报酬(
        string templateId, BattleOutcome outcome, int deposit, bool refunded, int reward, int change)
    {
        var start = TestEconomy.Config.StartCopper;
        var world = SetOff(templateId);
        Assert.Equal(start - deposit, world.Wallet.Copper);

        var ledger = Settle(world, outcome);

        Assert.Equal((deposit, refunded, reward), (ledger.DepositCopper, ledger.DepositRefunded, ledger.RewardCopper));
        Assert.Equal(start + change, world.Wallet.Copper);
    }

    /// <summary>钱包装不下押金加报酬那一笔：先核再改，抛出来，时钟、精力、冒险评级与钱包都不动，手上那一趟还在。</summary>
    [Fact]
    public void 钱包装不下这一笔就抛_世界一点不动()
    {
        var world = SetOff(TestCommissions.HardA);
        world.Wallet.Add(int.MaxValue - 5 - world.Wallet.Copper);

        Assert.Throws<OverflowException>(() => Settle(world, BattleOutcome.Completed));
        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal((70, 70), (world.EnergyLeftOf(Jin, Energy), world.EnergyLeftOf(A, Energy)));
        Assert.Equal(40, world.Rating.Points);
        Assert.Equal(int.MaxValue - 5, world.Wallet.Copper);
        Assert.NotNull(world.Expedition);
    }

    [Fact]
    public void 手上没有出发了的那一趟_结算不了()
    {
        var world = SetOff(TestCommissions.Free);
        Settle(world, BattleOutcome.Completed);
        var time = world.Time;

        Assert.Throws<InvalidOperationException>(() => Settle(world, BattleOutcome.Completed));
        Assert.Equal(time, world.Time);
    }

    /// <summary>胜利是讨伐那一间屋的收场，战斗区域里收不成它。</summary>
    [Fact]
    public void 胜利不是一趟出征的收场_世界一点不动()
    {
        var world = SetOff(TestCommissions.Free);

        Assert.Throws<ArgumentOutOfRangeException>(() => Settle(world, BattleOutcome.Victory));
        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.NotNull(world.Expedition);
    }

    /// <summary>高那一档给 120 点委托经验：去了的两人各 60；留在家里的 b 照这一趟平均的一半补 30。</summary>
    [Fact]
    public void 委托完成时委托经验去了的人平分_没出战的照平均补()
    {
        var world = SetOff(TestCommissions.HardA);

        var ledger = Settle(world, BattleOutcome.Completed);

        Assert.Equal([new GainedExperience(Jin.Id, 60, 1, 1), new GainedExperience("a", 60, 1, 1)], ledger.Experience);
        Assert.Equal([new GainedExperience("b", 30, 1, 1)], ledger.HomeExperience);
        Assert.Equal((60, 60, 30), (world.Growth.Of(Jin).Experience, world.Growth.Of(A).Experience, world.Growth.Of(B).Experience));
    }

    /// <summary>
    /// 撤出关卡与失败没有委托经验，击杀经验照样给：a 自己打死一个拿 10；主角打死的那个 20 点平分给在队的学生，只有 a，都给 a。
    /// 主角自己一点不拿；b 照平均 15 的一半补 7，除不尽的不给。
    /// </summary>
    [Theory]
    [InlineData(BattleOutcome.Retreated)]
    [InlineData(BattleOutcome.Defeat)]
    public void 撤出关卡与失败没有委托经验_击杀经验照样给_主角的平分给学生(BattleOutcome outcome)
    {
        var world = SetOff(TestCommissions.HardA);

        var ledger = Settle(world, outcome, kills: [new Kill("a", "foe", 10), new Kill(Jin.Id, "foe", 20)]);

        Assert.Equal([(Jin.Id, 0), ("a", 30)], ledger.Experience.Select(g => (g.CharacterId, g.Points)));
        Assert.Equal([("b", 7)], ledger.HomeExperience.Select(g => (g.CharacterId, g.Points)));
    }

    /// <summary>主角带 a、b 去无门槛那一条：委托经验 60 三人各 20；主角打死的那个 25 点 a、b 平分，各 12，除不尽的那 1 点不给谁。</summary>
    [Fact]
    public void 主角打死的经验在队的学生平分_除不尽的不给()
    {
        var world = SetOff(TestCommissions.Free, going: ["a", "b"]);

        var ledger = Settle(world, BattleOutcome.Completed, kills: [new Kill(Jin.Id, "foe", 25)]);

        Assert.Equal([(Jin.Id, 20), ("a", 32), ("b", 32)], ledger.Experience.Select(g => (g.CharacterId, g.Points)));
        Assert.Empty(ledger.HomeExperience);
    }

    /// <summary>
    /// a 打死一个给 250 点的，加上委托经验 60 一共 310：每一级 100，一下从 1 级升到 4 级、剩 10；升了 3 级给 6 点属性点，
    /// 升到 2 级与 4 级各给 1 点战斗天赋点。
    /// </summary>
    [Fact]
    public void 一次拿的经验够升好几级就照升了几级算()
    {
        var world = SetOff(TestCommissions.HardA);

        var ledger = Settle(world, BattleOutcome.Completed, kills: [new Kill("a", "foe", 250)]);

        Assert.Equal(new GainedExperience("a", 310, 1, 4), ledger.Experience[1]);
        Assert.True(ledger.Experience[1].LeveledUp);
        var a = world.Growth.Of(A);
        Assert.Equal((4, 10, 6, 2), (a.Level, a.Experience, a.UnspentAttributePoints, a.UnspentCombatTalentPoints));
    }

    /// <summary>打死敌人的人不在这一趟里：是调用方的错，先核再改，世界一点不动。</summary>
    [Fact]
    public void 打死敌人的人不在这一趟里就抛_世界一点不动()
    {
        var world = SetOff(TestCommissions.HardA);

        Assert.Throws<InvalidOperationException>(() => Settle(world, BattleOutcome.Completed, kills: [new Kill("b", "foe", 10)]));
        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal(40, world.Rating.Points);
        Assert.Empty(world.Growth.Recorded);
        Assert.NotNull(world.Expedition);
    }

    /// <summary>一点经验都没拿的人不记进成长那一份：存档里只记练过的人。</summary>
    [Fact]
    public void 一点没拿的人不记进成长那一份()
    {
        var world = SetOff(TestCommissions.HardA);

        var ledger = Settle(world, BattleOutcome.Defeat);

        Assert.All(ledger.Experience.Concat(ledger.HomeExperience), g => Assert.Equal((0, 1, 1), (g.Points, g.LevelBefore, g.LevelAfter)));
        Assert.Empty(world.Growth.Recorded);
    }

    /// <summary>出发之后 a 又用掉 60 点，只剩 10，付不起无门槛那一条的 20：先核再扣，谁都不扣、时钟不动、评级不变。</summary>
    [Fact]
    public void 有人付不起这一趟就抛_世界一点不动()
    {
        var world = SetOff(TestCommissions.Free);
        world.SpendEnergy(A, 60, Energy);

        Assert.Throws<InvalidOperationException>(() => Settle(world, BattleOutcome.Completed));
        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal((70, 10), (world.EnergyLeftOf(Jin, Energy), world.EnergyLeftOf(A, Energy)));
        Assert.Equal(40, world.Rating.Points);
        Assert.NotNull(world.Expedition);
    }
}
