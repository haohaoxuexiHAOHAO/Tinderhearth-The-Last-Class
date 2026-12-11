using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 准备页：主角钉在第一个、去不掉，至少带一名学生，人数在这一条支持的范围里，精力不够的带不上、写差多少，写几点回来；
/// 每人带一个兵器攻击，几个都能挑，默认是上一趟带的，换了只在这一趟里算；
/// 在这里退出就当没接、押金不付，点出发那一刻付押金，那一条才离开委托板、记下今天出过征与每个人带的兵器攻击。
/// </summary>
/// <remarks>
/// 出得去那一道在设计仓 design/任务系统.md 的「接得下与出得去」一节。用的是测试那一份委托：无门槛那一条 3 小时、每人 20 点精力、
/// 带 2 到 4 人、不收押金；高那一档押金 40 铜。体质 5 的人精力上限是 40 + 6 × 5 = 70。能挑的兵器攻击是测试的普通攻击与测试的弓（<see cref="TestCommissions.Combat"/>），
/// 每个人的角色定义上写的是前一个。
/// </remarks>
public class ExpeditionPrepTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);
    private static readonly EnergyConfig Energy = new() { CapBase = 40, CapPerConstitution = 6 };
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);

    private static readonly CharacterDefinition[] Students =
    [
        TestCharacters.Definition("a", constitution: 5),
        TestCharacters.Definition("b", constitution: 5),
        TestCharacters.Definition("c", constitution: 5),
        TestCharacters.Definition("d", constitution: 5),
    ];

    private static readonly PostedCommission Free = new(TestCommissions.Free, Day, "plain");

    private static readonly PostedCommission Hard = new(TestCommissions.HardA, Day, "plain");

    /// <summary>板上无门槛与高那一档各一条、冒险评级在 d 档的世界；主角的钱包给定或是开新档时那一个。</summary>
    private static WorldState World(IReadOnlyDictionary<string, string>? lastBasicAttacks = null, Wallet? wallet = null) => new(
        Day,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        CommissionBoard.Restore([Free, Hard]),
        new AdventureRating(40),
        TestCommissions.Seed,
        wallet ?? TestEconomy.NewWallet(),
        TestEconomy.NewDebt(),
        lastBasicAttacks);

    private static ExpeditionPrep Prep(WorldState world, PostedCommission? posted = null) =>
        new(posted ?? Free, world, TestCommissions.Content, TestCommissions.Combat, Jin, Students, Energy);

    private static PrepMember Member(ExpeditionPrep prep, string id) => prep.Members.Single(m => m.Id == id);

    [Fact]
    public void 主角钉在第一个_一直带着_去不掉()
    {
        var prep = Prep(World());

        Assert.True(prep.Members[0].IsProtagonist);
        Assert.Equal([CharacterDefinition.ProtagonistId, "a", "b", "c", "d"], prep.Members.Select(m => m.Id));
        Assert.False(prep.Toggle(prep.Members[0]));
        Assert.True(prep.IsPicked(prep.Members[0]));
        Assert.Equal([CharacterDefinition.ProtagonistId], prep.Party.Select(m => m.Id));
    }

    [Fact]
    public void 一名学生都不带_出不了发()
    {
        var prep = Prep(World());

        Assert.IsType<DepartRefusal.NoStudent>(Assert.Single(prep.Refusals));
        Assert.Throws<InvalidOperationException>(prep.Depart);
    }

    [Fact]
    public void 带上一名学生就出得去_再点一下放下()
    {
        var prep = Prep(World());

        Assert.True(prep.Toggle(Member(prep, "b")));
        Assert.Empty(prep.Refusals);
        Assert.True(prep.Toggle(Member(prep, "b")));
        Assert.False(prep.IsPicked(Member(prep, "b")));
    }

    /// <summary>这一条带 2 到 4 人：主角加四名学生是 5 人，多了。</summary>
    [Fact]
    public void 人数超过这一条支持的_出不了发并写明几人()
    {
        var prep = Prep(World());
        foreach (var id in new[] { "a", "b", "c", "d" })
        {
            Assert.True(prep.Toggle(Member(prep, id)));
        }

        var size = Assert.IsType<DepartRefusal.PartySize>(Assert.Single(prep.Refusals));
        Assert.Equal((5, 2, 4), (size.Count, size.Min, size.Max));
    }

    [Fact]
    public void 人数少于这一条最少的_出不了发()
    {
        var three = TestCommissions.Template("three", TestCommissions.Low) with { MinParty = 3, MaxParty = 3 };
        var content = CommissionContent.Build(new Dictionary<string, CommissionTemplate> { ["three"] = three }, TestCommissions.Config);
        var posted = new PostedCommission("three", Day, "plain");
        var world = new WorldState(
            Day, PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty(),
            CommissionBoard.Restore([posted]), AdventureRating.Start, TestCommissions.Seed, TestEconomy.NewWallet(),
            TestEconomy.NewDebt());
        var prep = new ExpeditionPrep(posted, world, content, TestCommissions.Combat, Jin, Students, Energy);
        prep.Toggle(Member(prep, "a"));

        var size = Assert.IsType<DepartRefusal.PartySize>(Assert.Single(prep.Refusals));
        Assert.Equal((2, 3, 3), (size.Count, size.Min, size.Max));
    }

    /// <summary>a 今天用掉了 55 点，只剩 15，这一趟要 20：差 5，点不上。</summary>
    [Fact]
    public void 精力不够的学生带不上_写差多少()
    {
        var world = World();
        world.SpendEnergy(Students[0], 55, Energy);
        var prep = Prep(world);
        var a = Member(prep, "a");

        Assert.Equal((15, 20, 5), (a.EnergyLeft, a.EnergyNeeded, a.Short));
        Assert.False(a.CanAfford);
        Assert.False(prep.Toggle(a));
        Assert.False(prep.IsPicked(a));
    }

    [Fact]
    public void 主角精力不够_出不了发并写差多少()
    {
        var world = World();
        world.SpendEnergy(Jin, 60, Energy);
        var prep = Prep(world);
        prep.Toggle(Member(prep, "a"));

        var low = Assert.IsType<DepartRefusal.ProtagonistShort>(Assert.Single(prep.Refusals));
        Assert.Equal(10, low.Short);
    }

    [Fact]
    public void 每人写还有几点与这一趟要花几点()
    {
        var prep = Prep(World(), Hard);

        Assert.All(prep.Members, m => Assert.Equal((70, 40), (m.EnergyLeft, m.EnergyNeeded)));
    }

    /// <summary>6:30 接 3 小时那一条，9:30 回来。</summary>
    [Fact]
    public void 写着几点回来()
    {
        var prep = Prep(World());

        Assert.Equal(ClockTime.At(9, 30), prep.BackAt);
        Assert.Equal(3, prep.Hours);
    }

    /// <summary>在准备页退出就是不点出发：挑了谁都只在这一页里，板上那一条还在，今天还能接。</summary>
    [Fact]
    public void 在准备页退出就当没接_板上那一条还在_今天还能接()
    {
        var world = World();
        var before = world.Commissions.Posted.ToList();
        var prep = Prep(world);
        prep.Toggle(Member(prep, "a"));

        Assert.Equal(before, world.Commissions.Posted);
        Assert.False(world.DepartedToday);
        Assert.Empty(CommissionAcceptance.RefusalsFor(Free, world, TestCommissions.Content));
    }

    [Fact]
    public void 出发那一刻那一条离开委托板_记下今天出过征_交回这一趟()
    {
        var world = World();
        var prep = Prep(world);
        prep.Toggle(Member(prep, "c"));
        prep.Toggle(Member(prep, "a"));

        var trip = prep.Depart();

        Assert.Same(trip, world.Expedition);
        Assert.Equal(Free, trip.Commission);
        Assert.Equal([CharacterDefinition.ProtagonistId, "a", "c"], trip.Party);
        Assert.Equal((ClockTime.Wake, ClockTime.At(9, 30)), (trip.SetOffAt, trip.BackAt));
        Assert.DoesNotContain(Free, world.Commissions.Posted);
        Assert.Single(world.Commissions.Posted);
        Assert.True(world.DepartedToday);
        Assert.Contains(
            CommissionAcceptance.RefusalsFor(world.Commissions.Posted[0], world, TestCommissions.Content),
            r => r is AcceptRefusal.DepartedToday);
    }

    /// <summary>出发不拨时钟、不扣精力：在战斗区域里时钟停着，这一趟的时间与精力在一趟收场时一次扣掉（<see cref="ExpeditionSettlement"/>）。</summary>
    [Fact]
    public void 出发不拨时钟_几点与精力都与出发前一样()
    {
        var world = World();
        var prep = Prep(world);
        prep.Toggle(Member(prep, "a"));
        var energy = (world.EnergyLeftOf(Jin, Energy), world.EnergyLeftOf(Students[0], Energy));

        prep.Depart();

        Assert.Equal(ClockTime.Wake, world.Time);
        Assert.Equal(energy, (world.EnergyLeftOf(Jin, Energy), world.EnergyLeftOf(Students[0], Energy)));
    }

    [Fact]
    public void 这一条已经接不下了就出不了发_世界一点不动()
    {
        var world = World();
        world.RecordDeparture(TestCommissions.Trip());
        var prep = Prep(world);
        prep.Toggle(Member(prep, "a"));
        var before = world.Commissions.Posted.ToList();

        Assert.Throws<InvalidOperationException>(prep.Depart);
        Assert.Equal(before, world.Commissions.Posted);
    }

    /// <summary>高那一档押金 40 铜：点出发那一刻从主角的钱包付，交回的这一趟记着付了多少。无门槛那一条不收，钱包不动。</summary>
    [Theory]
    [InlineData(TestCommissions.HardA, 40)]
    [InlineData(TestCommissions.Free, 0)]
    public void 出发那一刻从主角的钱包付押金_这一趟记着付了多少(string templateId, int deposit)
    {
        var world = World();
        var copper = world.Wallet.Copper;
        var prep = Prep(world, new PostedCommission(templateId, Day, "plain"));
        prep.Toggle(Member(prep, "a"));

        var trip = prep.Depart();

        Assert.Equal(deposit, trip.DepositCopper);
        Assert.Equal(copper - deposit, world.Wallet.Copper);
    }

    /// <summary>在准备页里挑了人、换了兵器再退出：押金没付，钱包一个铜都不少。</summary>
    [Fact]
    public void 在准备页退出不付押金()
    {
        var world = World();
        var copper = world.Wallet.Copper;
        var prep = Prep(world, Hard);
        prep.Toggle(Member(prep, "a"));
        prep.ChooseBasicAttack(Member(prep, "a"), TestCommissions.Bow);

        Assert.Equal(copper, world.Wallet.Copper);
        Assert.Empty(CommissionAcceptance.RefusalsFor(Hard, world, TestCommissions.Content));
    }

    /// <summary>钱包里只有 39 铜，付不起高那一档的 40：出不了发，板上那一条还在，钱包不动，今天还没出过征。</summary>
    [Fact]
    public void 押金付不起就出不了发_世界一点不动()
    {
        var world = World(wallet: new Wallet(39));
        var prep = Prep(world, Hard);
        prep.Toggle(Member(prep, "a"));
        var before = world.Commissions.Posted.ToList();

        Assert.Empty(prep.Refusals);
        Assert.Throws<InvalidOperationException>(prep.Depart);
        Assert.Equal(before, world.Commissions.Posted);
        Assert.Equal(39, world.Wallet.Copper);
        Assert.False(world.DepartedToday);
        Assert.Null(world.Expedition);
    }

    [Fact]
    public void 板上没有的那一条拿不走()
    {
        var board = CommissionBoard.Restore([Free]);

        board.Take(Free);

        Assert.Empty(board.Posted);
        Assert.Throws<InvalidOperationException>(() => board.Take(Free));
    }

    [Fact]
    public void 学生里不许有主角()
    {
        Assert.Throws<ArgumentException>(
            () => new ExpeditionPrep(Free, World(), TestCommissions.Content, TestCommissions.Combat, Jin, [Jin], Energy));
    }

    [Fact]
    public void 页上的人不在讨伐那份内容里就抛并点名()
    {
        var stranger = TestCharacters.Definition("zz", constitution: 5);

        var e = Assert.Throws<ArgumentException>(
            () => new ExpeditionPrep(Free, World(), TestCommissions.Content, TestCommissions.Combat, Jin, [stranger], Energy));

        Assert.Contains("zz", e.Message, StringComparison.Ordinal);
    }

    /// <summary>能挑的是讨伐那份内容里的每一个普通攻击，按标识排；从没出过征的人带角色定义上写的那一个。</summary>
    [Fact]
    public void 几个兵器攻击都能挑_从没出过征的人带角色定义上写的那一个()
    {
        var prep = Prep(World());

        Assert.Equal([TestBattles.BasicAttack.Id, TestCommissions.Bow.Id], prep.BasicAttacks.Select(s => s.Id));
        Assert.All(prep.Members, m => Assert.Equal(TestBattles.BasicAttack.Id, prep.BasicAttackOf(m).Id));
    }

    [Fact]
    public void 默认带的是这个人上一趟带的那一个()
    {
        var prep = Prep(World(lastBasicAttacks: new Dictionary<string, string> { ["a"] = TestCommissions.Bow.Id }));

        Assert.Equal(TestCommissions.Bow.Id, prep.BasicAttackOf(Member(prep, "a")).Id);
        Assert.Equal(TestBattles.BasicAttack.Id, prep.BasicAttackOf(Member(prep, "b")).Id);
        Assert.Equal(TestBattles.BasicAttack.Id, prep.BasicAttackOf(prep.Members[0]).Id);
    }

    /// <summary>
    /// 主角与带上的 b 各换成弓，还没带上的 c 换回普通攻击：出发时这一趟记的是主角与 b 的，也记成他们上一趟带的；
    /// c 没去，他上一趟带的照旧是弓；a 从没去过，不记。
    /// </summary>
    [Fact]
    public void 换了的只在这一趟里算_出发时记在这一趟上_也记成上一趟带的()
    {
        var world = World(lastBasicAttacks: new Dictionary<string, string> { ["c"] = TestCommissions.Bow.Id });
        var prep = Prep(world);
        Assert.True(prep.ChooseBasicAttack(prep.Members[0], TestCommissions.Bow));
        Assert.True(prep.ChooseBasicAttack(Member(prep, "b"), TestCommissions.Bow));
        Assert.True(prep.ChooseBasicAttack(Member(prep, "c"), TestBattles.BasicAttack));
        Assert.True(prep.Toggle(Member(prep, "b")));

        var trip = prep.Depart();

        Assert.Equal(2, trip.BasicAttacks.Count);
        Assert.Equal(TestCommissions.Bow.Id, trip.BasicAttacks[CharacterDefinition.ProtagonistId]);
        Assert.Equal(TestCommissions.Bow.Id, trip.BasicAttacks["b"]);
        Assert.Equal(TestCommissions.Bow.Id, world.LastBasicAttacks[CharacterDefinition.ProtagonistId]);
        Assert.Equal(TestCommissions.Bow.Id, world.LastBasicAttacks["b"]);
        Assert.Equal(TestCommissions.Bow.Id, world.LastBasicAttacks["c"]);
        Assert.False(world.LastBasicAttacks.ContainsKey("a"));
    }

    /// <summary>出发之后在那一页上再换，交出去的那一趟带的不变：一趟里换不了。</summary>
    [Fact]
    public void 出发之后再换_这一趟带的不变()
    {
        var world = World();
        var prep = Prep(world);
        Assert.True(prep.Toggle(Member(prep, "a")));
        Assert.True(prep.ChooseBasicAttack(Member(prep, "a"), TestCommissions.Bow));
        var trip = prep.Depart();

        prep.ChooseBasicAttack(Member(prep, "a"), TestBattles.BasicAttack);

        Assert.Equal(TestCommissions.Bow.Id, trip.BasicAttacks["a"]);
        Assert.Equal(TestCommissions.Bow.Id, world.LastBasicAttacks["a"]);
    }

    /// <summary>精力不够的人这一趟去不了，换不了；换的不是普通攻击是调用方的错，当场抛。</summary>
    [Fact]
    public void 精力不够的人换不了_换的不是普通攻击就抛()
    {
        var world = World();
        world.SpendEnergy(Students[0], 55, Energy);
        var prep = Prep(world);

        Assert.False(prep.ChooseBasicAttack(Member(prep, "a"), TestCommissions.Bow));
        Assert.Equal(TestBattles.BasicAttack.Id, prep.BasicAttackOf(Member(prep, "a")).Id);
        Assert.Throws<ArgumentException>(() => prep.ChooseBasicAttack(Member(prep, "b"), TestBattles.Defend));
    }

    /// <summary>上一趟带的进正式存档：写成存档的文本再读回来，下一趟准备页上默认的还是它。</summary>
    [Fact]
    public void 上一趟带的存过再读_准备页上默认的还是它()
    {
        var world = World();
        var prep = Prep(world);
        Assert.True(prep.Toggle(Member(prep, "a")));
        Assert.True(prep.ChooseBasicAttack(Member(prep, "a"), TestCommissions.Bow));
        prep.Depart();
        var newGame = TestWorlds.NewGame(PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled), TestBags.Empty());
        var registry = new SaveShardRegistry();
        WorldShards.Register(registry, newGame);

        var back = BaseSave.LoadOrNew(
            BaseSave.Write(registry, world), registry, new Dictionary<string, CropDefinition>(), TestCommissions.Content,
            TestCommissions.Combat, newGame);
        var next = Prep(back, Hard);

        Assert.Equal(TestCommissions.Bow.Id, next.BasicAttackOf(Member(next, "a")).Id);
        Assert.Equal(TestBattles.BasicAttack.Id, next.BasicAttackOf(Member(next, "b")).Id);
    }
}
