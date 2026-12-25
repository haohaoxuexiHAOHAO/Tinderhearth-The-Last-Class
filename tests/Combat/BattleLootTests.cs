using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 打死敌人掉东西：我方的人打死敌人那一刻照敌人的掉落掷，拿到的进打死他的那个人的背包；学生的进他自己的；
/// 放不下的装进包裹留在那一格，只有他挨着拿得了，拿一次用掉那一件占回合的事；
/// 被敌人打死的、被掉血状态弄死的、讨伐那一间屋里打死的什么都不给，也不掷。
/// </summary>
/// <remarks>
/// 每个人一下就能打倒对面的人：一下掷两次（命中、暴击），掷出 0 就命中、不暴击。掉落每一条掷一次，掉了的是会变异的再掷一次。
/// 随机数照给的先后吐，多掷一次用例就失败（<see cref="TestBattles.Rolls"/>），所以掷了几次也在核。
/// </remarks>
public class BattleLootTests
{
    private static readonly CombatConfig OneHit = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    private static readonly SkillDefinition[] OneHitAttack = [TestBattles.BasicAttackDealing(1000)];

    private static readonly LootConfig Half = new() { MutationChance = 0.5 };

    private static readonly GridCell JinCell = new(0, 0);
    private static readonly GridCell FoeCell = new(1, 0);
    private static readonly GridCell OtherFoeCell = new(3, 0);
    private static readonly GridCell StudentCell = new(4, 0);

    [Fact]
    public void 主角打死敌人_掉的进主角的背包_记一条拿到了什么()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null, count: 2), Drop(TestBags.Turnip, stars: TestBags.ThreeStars, count: 1)],
            TestBattles.Rolls(0, 0, 0.1, 0.1, 0.9));

        Strike(battle, FoeCell);

        Assert.Equal(
            [(TestBags.TurnipSeed, (int?)null, 2), (TestBags.Turnip, TestBags.ThreeStars, 1)],
            Contents(bags[CharacterDefinition.ProtagonistId]));
        var looted = Assert.Single(battle.Log.OfType<BattleEvent.Looted>());
        Assert.Equal((Get(battle, "jin"), Get(battle, "diren1")), (looted.Killer, looted.Victim));
        Assert.Equal(
            [(TestBags.TurnipSeed, (int?)null, 2), (TestBags.Turnip, TestBags.ThreeStars, 1)],
            looted.Gained.Select(s => (s.Item.Id, s.Stars, s.Count)));
        Assert.Empty(looted.Left);
        Assert.Empty(battle.Parcels);
        Assert.IsType<BattleEvent.Downed>(battle.Log[^2]);
    }

    [Fact]
    public void 学生打死的进他自己的背包_不进主角的()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null, count: 3)],
            TestBattles.Rolls(0, 0, 0.1, 0, 0, 0.1),
            secondFoe: true);

        Strike(battle, FoeCell);
        battle.EndTurn();
        Assert.Equal("xuesheng", battle.Current.Character.Id);
        Strike(battle, OtherFoeCell);

        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 3)], Contents(bags[CharacterDefinition.ProtagonistId]));
        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 3)], Contents(bags["xuesheng"]));
        Assert.Equal(["jin", "xuesheng"], battle.Log.OfType<BattleEvent.Looted>().Select(l => l.Killer.Character.Id));
    }

    /// <summary>掷出的数小于那一条的几率才掉：等于几率不掉。掉不掉一条一条掷，前一条没掉不挡后一条。</summary>
    [Fact]
    public void 掷出的数小于几率才掉()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null, chance: 0.5), Drop(TestBags.Turnip, stars: TestBags.OneStar, chance: 0.5)],
            TestBattles.Rolls(0, 0, 0.5, 0.49, 0.9));

        Strike(battle, FoeCell);

        Assert.Equal([(TestBags.Turnip, (int?)TestBags.OneStar, 1)], Contents(bags[CharacterDefinition.ProtagonistId]));
    }

    [Fact]
    public void 一样都没掉的不记那一条()
    {
        var (battle, bags) = Start([Drop(TestBags.TurnipSeed, stars: null, chance: 0.5)], TestBattles.Rolls(0, 0, 0.7));

        Strike(battle, FoeCell);

        Assert.True(bags[CharacterDefinition.ProtagonistId].IsEmpty);
        Assert.Empty(battle.Log.OfType<BattleEvent.Looted>());
    }

    /// <summary>拿到手那一刻掷变异：掷出的数小于配置里的几率就是它变异出来的那一种，星数照那一条写的。</summary>
    [Fact]
    public void 会变异的掷中了_拿到的是变异出来的那一种_星数照写的()
    {
        var (battle, bags) = Start([Drop(TestBags.Turnip, stars: TestBags.ThreeStars)], TestBattles.Rolls(0, 0, 0.1, 0.2));

        Strike(battle, FoeCell);

        Assert.Equal([(TestBags.MutatedTurnip, (int?)TestBags.ThreeStars, 1)], Contents(bags[CharacterDefinition.ProtagonistId]));
        var looted = Assert.Single(battle.Log.OfType<BattleEvent.Looted>());
        Assert.Equal(TestBags.MutatedTurnip, Assert.Single(looted.Gained).Item.Id);
    }

    /// <summary>不会变异的不掷变异：给的随机数刚好够命中、暴击与掉不掉那三掷，多掷一次用例就失败。</summary>
    [Fact]
    public void 不会变异的不掷变异()
    {
        var (battle, bags) = Start([Drop(TestBags.TurnipSeed, stars: null)], TestBattles.Rolls(0, 0, 0.1));

        Strike(battle, FoeCell);

        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 1)], Contents(bags[CharacterDefinition.ProtagonistId]));
    }

    /// <summary>
    /// 放不下的那一条整份装进包裹，留在敌人倒下那一格，是打死他的那个人的；放得下的照给。日志那一条的留在原地那一半写着它。
    /// </summary>
    [Fact]
    public void 背包放不下的装进包裹_留在敌人倒下那一格_是打死他的人的()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null, count: 2), Drop(TestBags.Turnip, stars: TestBags.OneStar, count: 1)],
            TestBattles.Rolls(0, 0, 0.1, 0.1, 0.9),
            bagSlots: 1);

        Strike(battle, FoeCell);

        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 2)], Contents(bags[CharacterDefinition.ProtagonistId]));
        var looted = Assert.Single(battle.Log.OfType<BattleEvent.Looted>());
        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 2)], looted.Gained.Select(s => (s.Item.Id, s.Stars, s.Count)));
        Assert.Equal([(TestBags.Turnip, (int?)TestBags.OneStar, 1)], looted.Left.Select(s => (s.Item.Id, s.Stars, s.Count)));
        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal((FoeCell, Get(battle, "jin")), (parcel.Cell, parcel.Owner));
        Assert.Equal([new CargoStack(TestBags.Turnip, TestBags.OneStar, 1)], parcel.Stacks);
    }

    /// <summary>被敌人打死的什么都不给，也不掷：随机数只够那一下的命中与暴击。</summary>
    [Fact]
    public void 被敌人打死的什么都不给_也不掷()
    {
        var student = TestBattles.Character("xuesheng", agility: 5) with { Drops = [Drop(TestBags.TurnipSeed, stars: null)] };
        var foe = TestBattles.Character("diren1", agility: 1);
        var bags = Bags(4, "xuesheng");
        var battle = TestBattles.Start(
            3,
            1,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
                (student, CombatSide.Ally, new GridCell(1, 0)),
                (foe, CombatSide.Enemy, new GridCell(2, 0)),
            ],
            TestBattles.Rolls(0, 0),
            OneHit,
            OneHitAttack,
            loot: new BattleLoot(bags, TestBags.Items, Half));

        battle.EndTurn();
        battle.EndTurn();
        Assert.Equal("diren1", battle.Current.Character.Id);
        Strike(battle, new GridCell(1, 0));

        Assert.True(Get(battle, "xuesheng").IsDown);
        Assert.Empty(battle.Log.OfType<BattleEvent.Looted>());
        Assert.All(bags.Values, bag => Assert.True(bag.IsEmpty));
    }

    /// <summary>开打时挂着的掉血状态弄死的不算谁的击杀，也不掉东西（施加的人跟挂它的技能一起做，设计仓台账 GP-18）。</summary>
    [Fact]
    public void 被掉血状态弄死的什么都不给()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null)],
            TestBattles.NoRolls,
            holding: new Dictionary<GridCell, StatusApplication[]>
            {
                [FoeCell] = [TestBattles.Holding(CombatStatusIds.Burn, perLayer: 1000)],
            });

        battle.EndTurn();
        battle.EndTurn();

        Assert.True(Get(battle, "diren1").IsDown);
        Assert.Empty(battle.Log.OfType<BattleEvent.Looted>());
        Assert.True(bags[CharacterDefinition.ProtagonistId].IsEmpty);
    }

    /// <summary>讨伐那一间屋不给背包：打死敌人不掉东西，也不掷，随机数只够那一下的命中与暴击。</summary>
    [Fact]
    public void 讨伐那一间屋不掉东西_也不掷()
    {
        var battle = TestBattles.Start(
            5,
            1,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, JinCell),
                (Foe(Drop(TestBags.TurnipSeed, stars: null)), CombatSide.Enemy, FoeCell),
                (TestBattles.Character("xuesheng", agility: 5), CombatSide.Ally, StudentCell),
            ],
            TestBattles.Rolls(0, 0),
            OneHit,
            OneHitAttack);

        Strike(battle, FoeCell);

        Assert.True(Get(battle, "diren1").IsDown);
        Assert.Empty(battle.Log.OfType<BattleEvent.Looted>());
    }

    /// <summary>
    /// 包裹只有打死他的那个人拿得了：打的那一回合那一件已经用掉；轮到学生、轮到敌人都不是他们的；下一回合轮到烬、挨着它才拿得了。
    /// 背包那一处放不下不算拿，什么都不改；腾出地方再拿，拿进去了用掉那一件、剩下的行动力减半，拿空了包裹就没了。
    /// </summary>
    [Fact]
    public void 包裹只有打死他的人拿得了_拿一次用掉那一件占回合的事_拿空了就没了()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.Turnip, stars: TestBags.OneStar)], TestBattles.Rolls(0, 0, 0.1, 0.9), secondFoe: true, bagSlots: 1);
        var jinBag = bags[CharacterDefinition.ProtagonistId];
        Assert.True(jinBag.TryAdd(TestBags.TurnipSeed, null, 20));

        Strike(battle, FoeCell);
        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal(ParcelTakeResult.TurnActionUsed, battle.RefusalToTake(parcel));
        battle.EndTurn();
        Assert.Equal(("xuesheng", ParcelTakeResult.NotYours), (battle.Current.Character.Id, battle.RefusalToTake(parcel)));
        battle.EndTurn();
        Assert.Equal(("diren2", ParcelTakeResult.NotYours), (battle.Current.Character.Id, battle.RefusalToTake(parcel)));
        battle.EndTurn();
        Assert.Equal(("jin", (ParcelTakeResult?)null), (battle.Current.Character.Id, battle.RefusalToTake(parcel)));

        Assert.Equal(ParcelTakeResult.Blocked, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.False(battle.TurnActionUsed);
        Assert.Equal([new CargoStack(TestBags.Turnip, TestBags.OneStar, 1)], parcel.Stacks);

        Assert.True(jinBag.TryRemoveAt(0, 20));
        Assert.Equal(ParcelTakeResult.Taken, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));

        Assert.Equal([(TestBags.Turnip, (int?)TestBags.OneStar, 1)], Contents(jinBag));
        Assert.Empty(battle.Parcels);
        Assert.Equal((true, 2), (battle.TurnActionUsed, battle.ActionPoints));
        var took = Assert.IsType<BattleEvent.TookFromParcel>(battle.Log[^1]);
        Assert.Equal((Get(battle, "jin"), FoeCell), (took.Who, took.Cell));
        Assert.Equal((TestBags.Turnip, (int?)TestBags.OneStar, 1), (took.Taken.Item.Id, took.Taken.Stars, took.Taken.Count));
    }

    /// <summary>合进背包里同一样没满的那一堆，合到堆上限为止：拿了一部分也算拿了一次，剩下的留在包裹里，日志写合进去的那几件。</summary>
    [Fact]
    public void 包裹里的只合进去一部分_剩下的留着_也算拿了一次()
    {
        var (battle, bags) = Start([Drop(TestBags.TurnipSeed, stars: null, count: 3)], TestBattles.Rolls(0, 0, 0.1), secondFoe: true, bagSlots: 1);
        var jinBag = bags[CharacterDefinition.ProtagonistId];
        Assert.True(jinBag.TryAdd(TestBags.TurnipSeed, null, 19));

        Strike(battle, FoeCell);
        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal([new CargoStack(TestBags.TurnipSeed, null, 3)], parcel.Stacks);
        battle.EndTurn();
        battle.EndTurn();
        battle.EndTurn();

        Assert.Equal(ParcelTakeResult.PartlyTaken, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));

        Assert.Equal([(TestBags.TurnipSeed, (int?)null, 20)], Contents(jinBag));
        Assert.Equal([new CargoStack(TestBags.TurnipSeed, null, 2)], Assert.Single(battle.Parcels).Stacks);
        Assert.Equal(1, Assert.IsType<BattleEvent.TookFromParcel>(battle.Log[^1]).Taken.Count);
        Assert.Equal(ParcelTakeResult.TurnActionUsed, battle.RefusalToTake(parcel));
    }

    /// <summary>同一个人打死的敌人倒在同一格：合进他那一个包裹，同一样的摞在一堆上。</summary>
    [Fact]
    public void 同一个人的敌人倒在同一格_合进他那一个包裹()
    {
        var (battle, bags) = Start(
            [Drop(TestBags.TurnipSeed, stars: null, count: 2)], TestBattles.Rolls(0, 0, 0.1, 0, 0, 0.1), secondFoe: true, bagSlots: 1);
        Assert.True(bags[CharacterDefinition.ProtagonistId].TryAdd(TestBags.Turnip, TestBags.OneStar, 20));

        Strike(battle, FoeCell);
        battle.EndTurn();
        battle.EndTurn();
        Assert.Equal("diren2", battle.Current.Character.Id);
        Assert.NotNull(battle.MoveTo(FoeCell));
        battle.EndTurn();
        Strike(battle, FoeCell);

        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal((FoeCell, Get(battle, "jin")), (parcel.Cell, parcel.Owner));
        Assert.Equal([new CargoStack(TestBags.TurnipSeed, null, 4)], parcel.Stacks);
        Assert.Same(parcel, battle.ParcelAt(FoeCell));
        Assert.Null(battle.ParcelAt(JinCell));
    }

    /// <summary>离包裹远了拿不了：站在它那一格上或挨着它才够得着。拿过之后移动重置退不回去，不然退回去那一件也还回来了。</summary>
    [Fact]
    public void 离包裹远了拿不了_拿过之后移动重置退不回去()
    {
        var foe = Foe([Drop(TestBags.TurnipSeed, stars: null)]);
        var bags = Bags(1, "xuesheng");
        Assert.True(bags[CharacterDefinition.ProtagonistId].TryAdd(TestBags.Turnip, TestBags.OneStar, 20));
        var battle = TestBattles.Start(
            5,
            3,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
                (foe, CombatSide.Enemy, new GridCell(1, 0)),
                (TestBattles.Character("xuesheng", agility: 5), CombatSide.Ally, new GridCell(4, 2)),
                (Foe([], "diren2"), CombatSide.Enemy, new GridCell(4, 0)),
            ],
            TestBattles.Rolls(0, 0, 0.1),
            OneHit,
            OneHitAttack,
            loot: new BattleLoot(bags, TestBags.Items, Half));
        Strike(battle, new GridCell(1, 0));
        var parcel = Assert.Single(battle.Parcels);
        battle.EndTurn();
        battle.EndTurn();
        battle.EndTurn();

        Assert.NotNull(battle.MoveTo(new GridCell(0, 2)));
        Assert.Equal(ParcelTakeResult.NotBeside, battle.RefusalToTake(parcel));
        Assert.Equal(ParcelTakeResult.NotBeside, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.Null(battle.ParcelAt(new GridCell(0, 2)));

        Assert.NotNull(battle.MoveTo(new GridCell(0, 1)));
        Assert.True(bags[CharacterDefinition.ProtagonistId].TryRemoveAt(0, 20));
        Assert.True(battle.CanResetMove);
        Assert.Equal(ParcelTakeResult.Taken, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.False(battle.CanResetMove);
    }

    [Fact]
    public void 失败路径_我方有人没给背包_开打被拒并点名()
    {
        var error = Assert.Throws<ArgumentException>(() => Start([], TestBattles.NoRolls, studentHasBag: false));

        Assert.Contains("我方的 xuesheng 没有背包", error.Message, StringComparison.Ordinal);
    }

    /// <summary>掉落写错的一次全报，开打就被拒：不等打死他那一刻才发现掷不出来。</summary>
    [Fact]
    public void 失败路径_掉落对不上物品_开打被拒_一次全报()
    {
        var error = Assert.Throws<InvalidDataException>(
            () => Start([Drop("no_such_item", stars: 1), Drop(TestBags.TurnipSeed, stars: null, chance: 2)], TestBattles.NoRolls));

        Assert.Contains("有 2 处对不上", error.Message, StringComparison.Ordinal);
        Assert.Contains("物品「no_such_item」不在册", error.Message, StringComparison.Ordinal);
        Assert.Contains("的几率是 2", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 一间 5 × 1 的屋：烬在最左，敌人甲挨着他，掉给的那几样；学生在最右，够不着敌人甲。<paramref name="secondFoe"/> 时敌人乙挨着学生，
    /// 掉的与敌人甲一样。出手照烬、学生、敌人的先后。主角的背包一行 <paramref name="bagSlots"/> 格，学生的一样大；
    /// <paramref name="studentHasBag"/> 是 <c>false</c> 时不给学生背包。
    /// </summary>
    private static (Battle Battle, Dictionary<string, Bag> Bags) Start(
        DropEntry[] drops,
        Func<double> roll,
        bool secondFoe = false,
        bool studentHasBag = true,
        int bagSlots = 4,
        IReadOnlyDictionary<GridCell, StatusApplication[]>? holding = null)
    {
        List<(CharacterDefinition, CombatSide, GridCell)> positions =
        [
            (TestBattles.Character("jin", agility: 9), CombatSide.Ally, JinCell),
            (Foe(drops), CombatSide.Enemy, FoeCell),
            (TestBattles.Character("xuesheng", agility: 5), CombatSide.Ally, StudentCell),
        ];
        if (secondFoe)
        {
            positions.Add((Foe(drops, "diren2"), CombatSide.Enemy, OtherFoeCell));
        }

        var bags = Bags(bagSlots, studentHasBag ? "xuesheng" : null);
        var battle = TestBattles.Start(
            5,
            1,
            [.. positions],
            roll,
            OneHit,
            OneHitAttack,
            holding: holding,
            loot: new BattleLoot(bags, TestBags.Items, Half));
        return (battle, bags);
    }

    private static Dictionary<string, Bag> Bags(int slots, string? student)
    {
        var bags = new Dictionary<string, Bag>(StringComparer.Ordinal) { [CharacterDefinition.ProtagonistId] = TestBags.Empty(slots) };
        if (student is not null)
        {
            bags[student] = TestBags.Empty(slots);
        }

        return bags;
    }

    private static CharacterDefinition Foe(DropEntry[] drops, string id = "diren1") =>
        TestBattles.Character(id, agility: 1) with { Drops = drops };

    private static CharacterDefinition Foe(DropEntry drop) => Foe([drop]);

    private static DropEntry Drop(string itemId, int? stars, double chance = 1, int count = 1) =>
        new() { ItemId = itemId, Stars = stars, Chance = chance, Count = count };

    /// <summary>轮到的那个人用一下就打倒人的普通攻击打站在那一格的人。</summary>
    private static void Strike(Battle battle, GridCell cell)
    {
        var target = battle.Combatants.Single(c => c.Cell == cell && !c.IsDown);
        var use = battle.UseSkill(battle.Current.BasicAttack, target);
        Assert.Null(use.Refusal);
    }

    /// <summary>背包里有什么，照格号的先后：种类、几颗星、几件。</summary>
    private static IReadOnlyList<(string ItemId, int? Stars, int Count)> Contents(Bag bag) =>
        [.. bag.Slots.OfType<ItemStack>().Select(s => (s.ItemId, s.Stars, s.Count))];

    private static Combatant Get(Battle battle, string id) => battle.Combatants.Single(c => c.Character.Id == id);
}
