using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 讨伐里拿到了什么写成哪一句：战斗日志一条一句、放不下的另起一句；讨伐那一屏的即时提示一样东西一行，拿到的在前、放不下的在后，
/// 一次出手打死几个时同一样合成一行；几样东西写成「物品×件数」，同一种、同样几颗星的合成一样。
/// </summary>
/// <remarks>拼法用一份假文本表看；工程里那一份另有一条，核每一句都在、拼出来的中文读得通。记下的那几条直接造。</remarks>
public class LootTextTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        ["character.jin.name"] = "Jin",
        ["character.xuesheng.name"] = "Stu",
        [$"item.{TestBags.Turnip}.name"] = "Turnip",
        [$"item.{TestBags.TurnipSeed}.name"] = "Seed",
        [ItemNames.WithStarsKey] = "{0}({1}*)",
        [LootText.StackKey] = "{0} x{1}",
        [LootText.JoinKey] = " + ",
        [LootText.GainedKey] = "{0} got {1}",
        [LootText.LeftKey] = "{0} full: {1}",
        [BattleLogText.LootKey] = "{0} got {1}.",
        [BattleLogText.LootLeftKey] = " {0} full: {1}.",
        [BattleLogText.ParcelTakeKey] = "{0} took {1}.",
    });

    private static readonly ItemDefinition Turnip = TestBags.Items.Items[TestBags.Turnip];
    private static readonly ItemDefinition Seed = TestBags.Items.Items[TestBags.TurnipSeed];

    [Fact]
    public void 几样写成一串_带品质的写几颗星_同一种同样几颗星的合成一样()
    {
        var line = LootText.ListOf(
            [new(Seed, null, 2), new(Turnip, 3, 1), new(Seed, null, 1), new(Turnip, 1, 1), new(Turnip, 3, 2)], Fake);

        Assert.Equal("Seed x3 + Turnip(3*) x3 + Turnip(1*) x1", line);
    }

    [Fact]
    public void 日志_拿到的一句_放不下的另起一句()
    {
        var (jin, foe, _) = People();

        Assert.Equal("Jin got Seed x2.", LogLine(new BattleEvent.Looted(jin, foe, [new(Seed, null, 2)], [])));
        Assert.Equal(" Jin full: Turnip(1*) x1.", LogLine(new BattleEvent.Looted(jin, foe, [], [new(Turnip, 1, 1)])));
        Assert.Equal(
            "Jin got Seed x2. Jin full: Turnip(1*) x1.",
            LogLine(new BattleEvent.Looted(jin, foe, [new(Seed, null, 2)], [new(Turnip, 1, 1)])));
    }

    [Fact]
    public void 日志_一样都没掉的那一条写不出来()
    {
        var (jin, foe, _) = People();

        Assert.Throws<InvalidOperationException>(() => LogLine(new BattleEvent.Looted(jin, foe, [], [])));
    }

    [Fact]
    public void 即时提示_一样东西一行_拿到的在前_放不下的在后()
    {
        var (jin, foe, _) = People();

        Assert.Equal(["Jin got Seed x2"], Notices(new BattleEvent.Looted(jin, foe, [new(Seed, null, 2)], [])));
        Assert.Equal(["Jin full: Turnip(1*) x1"], Notices(new BattleEvent.Looted(jin, foe, [], [new(Turnip, 1, 1)])));
        Assert.Equal(
            ["Jin got Seed x2", "Jin got Turnip(3*) x1", "Jin full: Turnip(1*) x1"],
            Notices(new BattleEvent.Looted(jin, foe, [new(Seed, null, 2), new(Turnip, 3, 1)], [new(Turnip, 1, 1)])));
    }

    /// <summary>一下打死两个：同一个人拿到的同一样合成一行，件数加起来；一批一起出，新的一批顶掉旧的。别的事不看。</summary>
    [Fact]
    public void 即时提示_一次出手打死几个_同一样合成一行()
    {
        var (jin, foe, _) = People();

        var lines = Notices(
            new BattleEvent.Downed(foe),
            new BattleEvent.Looted(jin, foe, [new(Seed, null, 2)], []),
            new BattleEvent.Downed(foe),
            new BattleEvent.Looted(jin, foe, [new(Seed, null, 1), new(Turnip, 3, 1)], [new(Turnip, 1, 1)]));

        Assert.Equal(["Jin got Seed x3", "Jin got Turnip(3*) x1", "Jin full: Turnip(1*) x1"], lines);
    }

    /// <summary>讨伐里开宝箱：开出来的一样一行，同打死敌人拿到的一个写法；打死敌人的排在前，开宝箱、从包裹里拿的照记下的先后排在后。</summary>
    [Fact]
    public void 即时提示_开宝箱开出来的一样一行()
    {
        var (jin, foe, student) = People();
        var took = new BattleEvent.TookFromParcel(student, foe.Cell, new(Seed, null, 1));

        // 那一种宝箱是什么即时提示不写，随手给一样。
        var lines = Notices(
            new BattleEvent.OpenedChest(jin, Turnip, [new(Turnip, 3, 1), new(Seed, null, 2)]),
            took,
            new BattleEvent.Looted(student, foe, [new(Turnip, 1, 1)], []));

        Assert.Equal(["Stu got Turnip(1*) x1", "Jin got Turnip(3*) x1", "Jin got Seed x2", "Stu got Seed x1"], lines);
    }

    [Fact]
    public void 即时提示_两个人各写各的_没拿到东西的一行都没有()
    {
        var (jin, foe, student) = People();

        Assert.Equal(
            ["Jin got Seed x2", "Stu got Turnip(3*) x1"],
            Notices(
                new BattleEvent.Looted(jin, foe, [new(Seed, null, 2)], []),
                new BattleEvent.Looted(student, foe, [new(Turnip, 3, 1)], [])));
        Assert.Empty(Notices(new BattleEvent.RoundStarted(2), new BattleEvent.Downed(foe)));
    }

    /// <summary>工程里的文本表有每一句；照工程里的物品与人名拼出来，没有漏填的占位，读得通。</summary>
    [Fact]
    public void 工程里的文本表有每一句_照工程数据写出来读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        Assert.Empty(text.MissingKeys([.. LootText.TextKeys, .. BattleLogText.TextKeys]));
        var items = ShippedItems.Load();
        var (jin, foe, student) = People();
        LootStack seeds = new(items.Items["crop_01_seed"], null, 2);
        LootStack mutated = new(items.Items["crop_01_mutated"], 1, 1);
        LootStack gem = new(items.Items["gem_01"], 2, 1);

        Assert.Equal(
            "烬拿到了作物1种子×2、变异作物1（1 星）×1。烬的背包放不下宝石1（2 星）×1，留在原地。",
            BattleLogText.LineOf(new BattleEvent.Looted(jin, foe, [seeds, mutated], [gem]), text));
        Assert.Equal(
            "烬从包裹里拿了宝石1（2 星）×1。",
            BattleLogText.LineOf(new BattleEvent.TookFromParcel(jin, foe.Cell, gem), text));
        Assert.Equal(
            ["烬 获取 作物1种子×2", "烬 获取 变异作物1（1 星）×1", "烬的背包放不下宝石1（2 星）×1，留在原地", "学生 获取 宝石1（2 星）×1"],
            LootText.NoticesOf(
                [new BattleEvent.Looted(jin, foe, [seeds, mutated], [gem]), new BattleEvent.Looted(student, foe, [gem], [])], text));
        Assert.Equal(
            ["学生的背包放不下作物1种子×2，留在原地"],
            LootText.NoticesOf([new BattleEvent.Looted(student, foe, [], [seeds])], text));
        Assert.Equal(["学生 获取 作物1种子×2"], LootText.NoticesOf([new BattleEvent.TookFromParcel(student, foe.Cell, seeds)], text));
        Assert.Equal(
            ["学生 获取 作物1种子×2", "学生 获取 宝石1（2 星）×1"],
            LootText.NoticesOf([new BattleEvent.OpenedChest(student, items.Items["iron_chest"], [seeds, gem])], text));
    }

    /// <summary>包裹那一页：每一句都在工程里的文本表里；这时候拿不了的四种各一句，拿了、放不下的不归这一句。</summary>
    [Fact]
    public void 包裹那一页_拿不了的每一种各一句()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        Assert.Empty(text.MissingKeys(ParcelPage.TextKeys));
        var parcel = ParcelOfJin();

        Assert.Equal(
            [
                "这是烬的包裹，只有他拿得了",
                "离包裹远了，走到它旁边再拿",
                "这一回合已经做过占回合的事了，下一回合再拿",
                "这一场已经结束了，拿不了了",
            ],
            ((ParcelTakeResult[])[ParcelTakeResult.NotYours, ParcelTakeResult.NotBeside, ParcelTakeResult.TurnActionUsed, ParcelTakeResult.BattleOver])
                .Select(r => ParcelPage.RefusalLine(r, parcel, text)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ParcelPage.RefusalLine(ParcelTakeResult.Taken, parcel, text));
        Assert.Equal("烬的背包", ParcelPage.BagLabel(parcel, text));
    }

    [Fact]
    public void 从包裹里拿了一堆_日志与即时提示各一句()
    {
        var (jin, foe, _) = People();
        var took = new BattleEvent.TookFromParcel(jin, foe.Cell, new(Turnip, 3, 2));

        Assert.Equal("Jin took Turnip(3*) x2.", LogLine(took));
        Assert.Equal(["Jin got Turnip(3*) x2"], Notices(new BattleEvent.RoundStarted(2), took));
    }

    private static string LogLine(BattleEvent entry) => BattleLogText.LineOf(entry, Fake);

    /// <summary>烬打死敌人甲、背包放不下，留下的那一个包裹：一间 5 × 1 的屋，烬挨着敌人甲，学生在最右。</summary>
    private static Parcel ParcelOfJin()
    {
        var bag = TestBags.Empty(1);
        Assert.True(bag.TryAdd(TestBags.Turnip, TestBags.OneStar, 20));
        var bags = new Dictionary<string, Bag>
        {
            [CharacterDefinition.ProtagonistId] = bag,
            ["xuesheng"] = TestBags.Empty(1),
        };
        var drop = new DropEntry { ItemId = TestBags.TurnipSeed, Stars = null, Chance = 1, Count = 1 };
        var battle = TestBattles.Start(
            5,
            1,
            [
                (TestBattles.Character("jin", agility: 9), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("diren1", agility: 1) with { Drops = [drop] }, CombatSide.Enemy, new GridCell(1, 0)),
                (TestBattles.Character("xuesheng", agility: 5), CombatSide.Ally, new GridCell(4, 0)),
            ],
            TestBattles.Rolls(0, 0, 0.1),
            TestBattles.Config(panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1)),
            [TestBattles.BasicAttackDealing(1000)],
            loot: new BattleLoot(bags, TestBags.Items, new LootConfig { MutationChance = 0.5 }));
        var jin = battle.Combatants.Single(c => c.Character.Id == CharacterDefinition.ProtagonistId);
        Assert.Null(battle.UseSkill(jin.BasicAttack, battle.Combatants.Single(c => c.Character.Id == "diren1")).Refusal);
        return Assert.Single(battle.Parcels);
    }

    private static IReadOnlyList<string> Notices(params BattleEvent[] events) => LootText.NoticesOf(events, Fake);

    /// <summary>一间 3 × 1 的屋：烬、学生、敌人。只用来拿到这三个人，不打。</summary>
    private static (Combatant Jin, Combatant Foe, Combatant Student) People()
    {
        var battle = TestBattles.Start(
            3,
            1,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(1, 0)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(2, 0)),
            ]);
        Combatant Get(string id) => battle.Combatants.Single(c => c.Character.Id == id);
        return (Get("jin"), Get("diren1"), Get("xuesheng"));
    }
}
