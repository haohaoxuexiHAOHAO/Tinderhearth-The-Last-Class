using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 准备页：主角钉在第一个、去不掉，至少带一名学生，人数在这一条支持的范围里，精力不够的带不上、写差多少，写几点回来；
/// 在这里退出就当没接，点出发那一刻那一条才离开委托板、记下今天出过征。
/// </summary>
/// <remarks>
/// 出得去那一道在设计仓 design/任务系统.md 的「接得下与出得去是两道检查」一节。用的是测试那一份委托：无门槛那一条 3 小时、每人 20 点精力、
/// 带 2 到 4 人。体质 5 的人精力上限是 40 + 6 × 5 = 70。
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

    private static WorldState World() => new(
        Day,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        CommissionBoard.Restore([Free, new PostedCommission(TestCommissions.HardA, Day, "plain")]),
        new AdventureRating(40),
        TestCommissions.Seed);

    private static ExpeditionPrep Prep(WorldState world, PostedCommission? posted = null) =>
        new(posted ?? Free, world, TestCommissions.Content, Jin, Students, Energy);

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
            CommissionBoard.Restore([posted]), AdventureRating.Start, TestCommissions.Seed);
        var prep = new ExpeditionPrep(posted, world, content, Jin, Students, Energy);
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
        var prep = Prep(World(), new PostedCommission(TestCommissions.HardA, Day, "plain"));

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
            () => new ExpeditionPrep(Free, World(), TestCommissions.Content, Jin, [Jin], Energy));
    }
}
