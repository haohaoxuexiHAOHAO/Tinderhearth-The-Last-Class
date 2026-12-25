using System.Text.Json.Nodes;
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
/// 战利品的端到端：工程里两个占位敌人写的掉落、工程里的物品与宝箱、拿到东西那一份配置与文本表。开新档的世界里主角与学生各打死一个，
/// 拿到的进各自在世界状态里的背包，日志与即时提示那一行照工程里的字写出来；背包满了装成包裹留在原地，腾出地方挨着拿回来，别人拿不了；
/// 讨伐里开宝箱；出一整趟委托完成时学生交一件进家旁边的货物箱，结算那一屏照工程里的字写，没清完撤离不交；掉落写错，启动那一道核报出来。
/// </summary>
/// <remarks>
/// 打的那一半用测试的面板与一下打倒人的普通攻击，人照工程里的掉落：掉落掷几次、掷出什么才是这里要看的，打几下不是。
/// 随机数一律是 0：命中、不暴击，每一条都掉，会变异的都变异（0 小于任何一个大于零的几率）。
/// 出一整趟的那两条照工程里的委托、精力、经济配置与开局名册接一条出发，同出一趟征的端到端（<see cref="FirstExpeditionE2ETests"/>）。
/// </remarks>
public class LootE2ETests
{
    private static readonly CombatConfig OneHit = TestBattles.Config(
        panel: TestBattles.FlatPanel(hp: 100, defense: 0, hitRate: 1, dodgeRate: 0, critChance: 0, critMultiplier: 1));

    private static readonly SkillDefinition[] OneHitAttack = [TestBattles.BasicAttackDealing(1000)];

    private static readonly ItemCatalog Items = ShippedItems.Load();
    private static readonly CombatContent Combat = ShippedCombat.Content();
    private static readonly LootConfig Loot = LootConfig.Parse(ShippedFile(LootConfig.ContentPath));
    private static readonly IReadOnlyDictionary<string, ChestDefinition> Chests = ChestDefinition.LoadAll(ShippedChests.Catalog(ShippedChests.Files()), Items);
    private static readonly CommissionContent Commissions = ShippedCommissions.Content();
    private static readonly EnergyConfig Energy = EnergyConfig.Parse(ShippedFile(EnergyConfig.ContentPath));
    private static readonly EconomyConfig Economy = EconomyConfig.Parse(ShippedFile(EconomyConfig.ContentPath));

    /// <summary>开局名册里的学生。</summary>
    private static IReadOnlyList<CharacterDefinition> Students =>
        [.. RosterConfig.Parse(ShippedFile(RosterConfig.ContentPath)).StartingStudentIds.Select(id => Combat.Characters[id])];

    [Fact]
    public void 主路径_主角与学生各打死一个_拿到的进各自的背包_日志与即时提示照工程里的字写()
    {
        var world = NewGame(gridWidth: 6, gridHeight: 2, carry: 2);
        var battle = Area(world);

        var jinStrike = Strike(battle, "diren1");
        battle.EndTurn();
        Assert.Equal("xuesheng", battle.Current.Character.Id);
        var studentStrike = Strike(battle, "diren2");

        Assert.Equal(
            [("crop_01_seed", (int?)null, 2), ("crop_01_mutated", 1, 1), ("gem_01", 2, 1), ("lost_chest", null, 1), ("lost_chest_key", null, 1)],
            Contents(world.Bag));
        Assert.Equal(
            [("crop_02_seed", (int?)null, 2), ("crop_02_mutated", 2, 1), ("gem_02", 3, 1), ("iron_chest", null, 1), ("iron_chest_key", null, 1)],
            Contents(world.StudentBags["xuesheng"]));

        var text = ProjectText();
        Assert.Equal(
            [
                "烬拿到了作物1种子×2、变异作物1（1 星）×1、宝石1（2 星）×1、遗失宝箱×1、遗失宝箱钥匙×1。",
                "学生拿到了作物2种子×2、变异作物2（2 星）×1、宝石2（3 星）×1、铁质宝箱×1、铁质宝箱钥匙×1。",
            ],
            battle.Log.OfType<BattleEvent.Looted>().Select(l => BattleLogText.LineOf(l, text)));
        Assert.Equal(
            ["烬 获取 作物1种子×2", "烬 获取 变异作物1（1 星）×1", "烬 获取 宝石1（2 星）×1", "烬 获取 遗失宝箱×1", "烬 获取 遗失宝箱钥匙×1"],
            LootText.NoticesOf(jinStrike, text));
        Assert.Equal(
            ["学生 获取 作物2种子×2", "学生 获取 变异作物2（2 星）×1", "学生 获取 宝石2（3 星）×1", "学生 获取 铁质宝箱×1", "学生 获取 铁质宝箱钥匙×1"],
            LootText.NoticesOf(studentStrike, text));
    }

    /// <summary>
    /// 主角的背包塞满了：掉的一样都放不下，装成一个包裹留在敌人倒下那一格，背包不变；日志与那一行写留在原地。
    /// 下一回合腾出地方，挨着它从包裹那一页上拿回来：页上写的是烬的背包，拿一次用掉那一件，日志与那一行写拿了什么。
    /// </summary>
    [Fact]
    public void 主路径_背包满了_掉的装成包裹留在那一格_腾出地方挨着拿回来()
    {
        var world = NewGame(gridWidth: 2, gridHeight: 1, carry: 0);
        Assert.True(world.Bag.TryAdd("crop_03_seed", null, 1));
        Assert.True(world.Bag.TryAdd("crop_04_seed", null, 1));
        var before = Contents(world.Bag);
        var battle = Area(world);

        Strike(battle, "diren1");

        Assert.Equal(before, Contents(world.Bag));
        var looted = Assert.Single(battle.Log.OfType<BattleEvent.Looted>());
        Assert.Empty(looted.Gained);
        var text = ProjectText();
        Assert.Equal(
            "烬的背包放不下作物1种子×2、变异作物1（1 星）×1、宝石1（2 星）×1、遗失宝箱×1、遗失宝箱钥匙×1，留在原地。",
            BattleLogText.LineOf(looted, text));
        Assert.Equal(
            [
                "烬的背包放不下作物1种子×2，留在原地", "烬的背包放不下变异作物1（1 星）×1，留在原地", "烬的背包放不下宝石1（2 星）×1，留在原地",
                "烬的背包放不下遗失宝箱×1，留在原地", "烬的背包放不下遗失宝箱钥匙×1，留在原地",
            ],
            LootText.NoticesOf([looted], text));
        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal(new GridCell(1, 0), parcel.Cell);
        Assert.Equal(
            [
                new CargoStack("crop_01_seed", null, 2), new CargoStack("crop_01_mutated", 1, 1), new CargoStack("gem_01", 2, 1),
                new CargoStack("lost_chest", null, 1), new CargoStack("lost_chest_key", null, 1),
            ],
            parcel.Stacks);

        // 学生与敌人乙各过一回合，回到烬：他挨着那一格，这一回合还没做过占回合的事。
        battle.EndTurn();
        battle.EndTurn();
        battle.EndTurn();
        Assert.Equal(CharacterDefinition.ProtagonistId, battle.Current.Character.Id);
        Assert.Same(parcel, battle.ParcelAt(parcel.Cell));
        Assert.Null(battle.RefusalToTake(parcel));
        Assert.Equal("烬的背包", ParcelPage.BagLabel(parcel, text));

        Assert.Equal(ParcelTakeResult.Blocked, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.Equal(
            "背包满了，先腾出地方再拿",
            ParcelPage.TakeLine(ParcelTakeResult.Blocked, parcel, world.Bag, parcel.Stacks[0], text));

        Assert.True(world.Bag.TryRemoveAt(0, 1));
        var logged = battle.Log.Count;
        Assert.Equal(ParcelTakeResult.Taken, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));

        Assert.Equal([("crop_01_seed", (int?)null, 2), ("crop_04_seed", null, 1)], Contents(world.Bag));
        Assert.Equal(
            [
                new CargoStack("crop_01_mutated", 1, 1), new CargoStack("gem_01", 2, 1), new CargoStack("lost_chest", null, 1),
                new CargoStack("lost_chest_key", null, 1),
            ],
            Assert.Single(battle.Parcels).Stacks);
        var took = battle.Log.Skip(logged).ToList();
        Assert.Equal(["烬从包裹里拿了作物1种子×2。"], took.Select(e => BattleLogText.LineOf(e, text)));
        Assert.Equal(["烬 获取 作物1种子×2"], LootText.NoticesOf(took, text));
        Assert.Equal(
            "这一回合已经做过占回合的事了，下一回合再拿",
            ParcelPage.RefusalLine(battle.RefusalToTake(parcel)!.Value, parcel, text));
    }

    /// <summary>
    /// 讨伐里开宝箱：开的是轮到的那个人自己背包里的，开成了用掉这一回合那一件占回合的事、移动重置退不回去，日志写开出了什么；
    /// 那一件用掉了就开不了。丢东西不占回合：丢过之后那一件还在。
    /// </summary>
    [Fact]
    public void 主路径_讨伐里开宝箱用掉那一件_日志写开出了什么_丢东西不占回合()
    {
        var world = NewGame(gridWidth: 6, gridHeight: 2, carry: 2);
        Assert.True(world.Bag.TryAdd("iron_chest", null, 2));
        Assert.True(world.Bag.TryAdd("iron_chest_key", null, 2));
        Assert.True(world.Bag.TryAdd("crop_03_seed", null, 1));
        var battle = Area(world);
        var text = ProjectText();

        Assert.Equal(BagDiscardResult.Discarded, world.Bag.TryDiscardAt(BagPlace.Grid(0)));
        Assert.False(battle.TurnActionUsed);
        Assert.True(battle.CanOpenChest);

        var result = battle.OpenChest(BagPlace.Carry(0));

        Assert.True(result.Opened);
        Assert.True(battle.TurnActionUsed);
        Assert.False(battle.CanResetMove);
        Assert.False(battle.CanOpenChest);
        Assert.Equal(1, world.ChestsOpened);
        Assert.Equal(CharacterDefinition.ProtagonistId, battle.Current.Character.Id);
        var opened = battle.Log.OfType<BattleEvent.OpenedChest>().Single();
        Assert.Equal(
            $"烬打开了铁质宝箱，拿到了{LootText.ListOf(opened.Gained, text)}。",
            BattleLogText.LineOf(opened, text));
        Assert.Equal(opened.Gained.Select(s => $"烬 获取 {LootText.ListOf([s], text)}"), LootText.NoticesOf([opened], text));
        Assert.Throws<InvalidOperationException>(() => battle.OpenChest(BagPlace.Carry(0)));
    }

    /// <summary>
    /// 这一趟拿到了什么记在一处：打死敌人进背包的、从包裹里拿的、开宝箱开出来的都算，各记在拿到的那个人名下，
    /// 委托完成时学生交的那一件从这里挑。
    /// </summary>
    [Fact]
    public void 主路径_打死敌人_从包裹里拿_开宝箱_都记进这一趟拿到的()
    {
        var world = NewGame(gridWidth: 2, gridHeight: 1, carry: 0);
        Assert.True(world.Bag.TryAdd("crop_03_seed", null, 1));
        Assert.True(world.Bag.TryAdd("crop_04_seed", null, 1));
        var loot = BattleLoot.For(world, Loot, Chests);
        var battle = Area(world, loot);

        Strike(battle, "diren1");
        Assert.Empty(loot.Gains);

        battle.EndTurn();
        battle.EndTurn();
        battle.EndTurn();
        Assert.True(world.Bag.TryRemoveAt(0, 1));
        var parcel = Assert.Single(battle.Parcels);
        Assert.Equal(ParcelTakeResult.Taken, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.Equal([new LootStack(Items.Items["crop_01_seed"], null, 2)], loot.Gains[CharacterDefinition.ProtagonistId]);

        battle.EndTurn();
        var studentBag = world.StudentBags["xuesheng"];
        Assert.True(studentBag.TryAdd("iron_chest", null, 1));
        Assert.True(studentBag.TryAdd("iron_chest_key", null, 1));
        var opened = battle.OpenChest(BagPlace.Grid(0));

        Assert.True(opened.Opened);
        Assert.Equal(
            opened.Gained.Select(s => (s.ItemId, s.Stars, s.Count)),
            loot.Gains["xuesheng"].Select(s => (s.Item.Id, s.Stars, s.Count)));
    }

    /// <summary>接管了学生：轮到他时开的是他自己背包里的宝箱，开出来的进他的背包，主角的一件不变。</summary>
    [Fact]
    public void 主路径_轮到学生时开的是他自己背包里的宝箱()
    {
        var world = NewGame(gridWidth: 6, gridHeight: 2, carry: 2);
        var studentBag = world.StudentBags["xuesheng"];
        Assert.True(studentBag.TryAdd("lost_chest", null, 1));
        Assert.True(studentBag.TryAdd("lost_chest_key", null, 1));
        var battle = Area(world);
        battle.EndTurn();
        Assert.Equal("xuesheng", battle.Current.Character.Id);

        var result = battle.OpenChest(BagPlace.Grid(0));

        Assert.True(result.Opened);
        Assert.True(world.Bag.IsEmpty);
        Assert.All(result.Gained, s => Assert.Contains(studentBag.Slots, slot => slot?.ItemId == s.ItemId));
        Assert.Equal("xuesheng", Assert.Single(battle.Log.OfType<BattleEvent.OpenedChest>()).Who.Character.Id);
    }

    /// <summary>
    /// 出一整趟：接无门槛那一条带学生出发，主角与学生各打死一个，主角在讨伐里开了打到的那个宝箱，清完目标走回入口撤离，判委托完成。
    /// 结算时学生从他这一趟拿到的里交最差的那一件进家旁边的货物箱，主角不交；结算那一屏一人一块照工程里的字写，开过几个宝箱进存档。
    /// </summary>
    [Fact]
    public void 主路径_出一整趟_打死敌人开宝箱_委托完成学生交一件进货物箱_结算那一屏照工程里的字写()
    {
        var world = SetOff();
        var loot = BattleLoot.For(world, Loot, Chests);
        var battle = Area(world, loot, trip: true);

        Strike(battle, "diren1");
        battle.EndTurn();
        Strike(battle, "diren2");
        battle.EndTurn();

        // 两个敌人都倒了，轮回烬：开他打到的遗失宝箱（占 2 × 2，在网格里），用掉这一回合那一件占回合的事；下一回合再撤离。
        Assert.True(battle.Current.IsProtagonist);
        Assert.True(battle.OpenChest(BagPlace.Grid(world.Bag.Slots.ToList().FindIndex(s => s?.ItemId == "lost_chest"))).Opened);
        battle.EndTurn();
        Assert.Equal("xuesheng", battle.Current.Character.Id);
        battle.EndTurn();
        Assert.True(battle.Current.IsProtagonist);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Completed, battle.Outcome);
        var jinBag = Contents(world.Bag);

        var ledger = ExpeditionSettlement.Settle(
            world, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy, loot.Gains);

        // 学生拿到的五样里普通稀有度的是种子、宝箱与钥匙，都没有星，钥匙最便宜。
        Assert.True(ledger.CommissionCompleted);
        Assert.Equal([new CargoStack("iron_chest_key", null, 1)], world.Cargo.Stacks);
        Assert.Equal(
            [("crop_02_seed", (int?)null, 2), ("crop_02_mutated", 2, 1), ("gem_02", 3, 1), ("iron_chest", null, 1)],
            Contents(world.StudentBags["xuesheng"]));
        Assert.Equal(jinBag, Contents(world.Bag));
        Assert.Equal([CharacterDefinition.ProtagonistId, "xuesheng"], ledger.Loot.Select(l => l.CharacterId));
        Assert.Empty(ledger.Loot[0].Delivered);
        Assert.Equal([new LootStack(Items.Items["iron_chest_key"], null, 1)], ledger.Loot[1].Delivered);

        // 不折行：一行几个字、折在哪由结算那一屏的排版定，在 ExpeditionHandoverTests 里看。
        var text = ProjectText();
        var chest = LootText.ListOf(battle.Log.OfType<BattleEvent.OpenedChest>().Single().Gained, text);
        Assert.Equal(
            [
                $"烬：作物1种子×2、变异作物1（1 星）×1、宝石1（2 星）×1、遗失宝箱×1、遗失宝箱钥匙×1、{chest}",
                "学生：作物2种子×2、变异作物2（2 星）×1、宝石2（3 星）×1、铁质宝箱×1、铁质宝箱钥匙×1",
                "交到货物箱 铁质宝箱钥匙×1",
            ],
            ExpeditionResultPage.LootLines(ledger, Combat.Characters, text, int.MaxValue));
        Assert.Equal(1, WorldShards.ReadChests(WorldShards.Write(world)[WorldShards.ChestsId]));
    }

    /// <summary>只给了背包、没给世界的那一场（讨伐那一间屋那一类）开不了宝箱：掷的那一串没处定，开出来的也记不进存档。</summary>
    [Fact]
    public void 失败路径_没给世界的那一场开不了宝箱()
    {
        var world = NewGame(gridWidth: 6, gridHeight: 2, carry: 2);
        var bags = new Dictionary<string, Bag>(world.StudentBags) { [CharacterDefinition.ProtagonistId] = world.Bag };
        CharacterDefinition As(string id, int agility) => TestBattles.Character(id, agility) with { Drops = Combat.Characters[id].Drops };
        var battle = TestBattles.Start(
            3,
            1,
            [
                (As(CharacterDefinition.ProtagonistId, 9), CombatSide.Ally, new GridCell(0, 0)),
                (As("diren1", 2), CombatSide.Enemy, new GridCell(1, 0)),
                (As("xuesheng", 5), CombatSide.Ally, new GridCell(2, 0)),
            ],
            static () => 0.0,
            OneHit,
            OneHitAttack,
            loot: new BattleLoot(bags, Items, Loot));

        Assert.False(battle.CanOpenChest);
        Assert.Throws<InvalidOperationException>(() => battle.OpenChest(BagPlace.Carry(0)));
    }

    /// <summary>别人的包裹：轮到学生时点烬的那一个，屏上那一行写那是谁的，只有他拿得了。</summary>
    [Fact]
    public void 失败路径_学生拿不了烬的包裹()
    {
        var world = NewGame(gridWidth: 1, gridHeight: 1, carry: 0);
        Assert.True(world.Bag.TryAdd("crop_03_seed", null, 1));
        var battle = Area(world);
        Strike(battle, "diren1");
        var parcel = Assert.Single(battle.Parcels);

        battle.EndTurn();

        Assert.Equal("xuesheng", battle.Current.Character.Id);
        Assert.Equal(ParcelTakeResult.NotYours, battle.TakeFromParcel(parcel, 0, BagPlace.Grid(0)));
        Assert.Equal("这是烬的包裹，只有他拿得了", ParcelPage.RefusalLine(ParcelTakeResult.NotYours, parcel, ProjectText()));
        Assert.Equal(5, Assert.Single(battle.Parcels).Stacks.Count);
    }

    /// <summary>出一整趟，目标还在就撤离：撤出关卡，学生不交，拿到的照旧留在他的背包里；结算那一屏照写拿到了什么，没有交到货物箱那一句。</summary>
    [Fact]
    public void 失败路径_出一整趟没清完就撤离_学生不交_拿到的照旧留着()
    {
        var world = SetOff();
        var loot = BattleLoot.For(world, Loot, Chests);
        var battle = Area(world, loot, trip: true);

        battle.EndTurn();
        Strike(battle, "diren2");
        battle.EndTurn();
        battle.EndTurn();
        Assert.True(battle.Current.IsProtagonist);
        Assert.Null(battle.Withdraw());
        Assert.Equal(BattleOutcome.Retreated, battle.Outcome);
        var studentBag = Contents(world.StudentBags["xuesheng"]);

        var ledger = ExpeditionSettlement.Settle(
            world, battle.Outcome!.Value, battle.Kills, Commissions, Combat, Students, Energy, loot.Gains);

        Assert.True(world.Cargo.IsEmpty);
        Assert.Equal(studentBag, Contents(world.StudentBags["xuesheng"]));
        Assert.Equal(
            ["烬：没拿到东西", "学生：作物2种子×2、变异作物2（2 星）×1、宝石2（3 星）×1、铁质宝箱×1、铁质宝箱钥匙×1"],
            ExpeditionResultPage.LootLines(ledger, Combat.Characters, ProjectText(), int.MaxValue));
    }

    /// <summary>工程里那一份掉落写错：启动时那一道核（与开打时同一处）报出是哪个角色、第几条、错在哪。</summary>
    [Fact]
    public void 失败路径_工程里的掉落写错_启动那一道核报出来()
    {
        var files = ShippedCombat.Files();
        var json = JsonNode.Parse(files["characters/diren1.json"])!.AsObject();
        json["drops"]![0]!["itemId"] = "crop_01_sead";
        json["drops"]![1]!["stars"] = null;
        files["characters/diren1.json"] = json.ToJsonString();
        var characters = ShippedCombat.Content(files).Characters.Values;

        var error = Assert.Throws<InvalidDataException>(() => DropEntry.RequireValid(characters, Items));

        Assert.Contains("有 2 处对不上", error.Message, StringComparison.Ordinal);
        Assert.Contains("角色 diren1 的掉落第 1 条：物品「crop_01_sead」不在册", error.Message, StringComparison.Ordinal);
        Assert.Contains("角色 diren1 的掉落第 2 条：「crop_01_harvest」带品质，没写几颗星", error.Message, StringComparison.Ordinal);
    }

    /// <summary>开新档：主角的背包 <paramref name="gridWidth"/> × <paramref name="gridHeight"/> 加随身栏那一排，学生照开局名册，背包与主角的网格一样大。</summary>
    private static WorldState NewGame(int gridWidth, int gridHeight, int carry) =>
        WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), new Bag(gridWidth, gridHeight, carry, Items),
            TestCommissions.Content, TestEconomy.Config, TestCommissions.Seed, Students);

    /// <summary>
    /// 开新的一局出一趟征：工程里的委托与经济配置、开局名册，主角的背包 6 × 2 加随身栏两格；接下板上无门槛的那一条，
    /// 带上名册里的学生出发。
    /// </summary>
    private static WorldState SetOff()
    {
        var world = WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), new Bag(6, 2, 2, Items),
            Commissions, Economy, TestCommissions.Seed, Students);
        var posted = world.Commissions.Posted.First(p => Commissions.IsNoThreshold(CommissionBoard.TemplateOf(p, Commissions)));
        var prep = new ExpeditionPrep(
            posted, world, Commissions, Combat, Combat.Characters[CharacterDefinition.ProtagonistId], Students, Energy);
        Assert.True(prep.Toggle(prep.Members.Single(m => m.Id == "xuesheng")));
        prep.Depart();
        return world;
    }

    /// <summary>
    /// 一行的那一块：烬、敌人甲、敌人乙、学生，烬挨着敌人甲、学生挨着敌人乙。人用测试的面板，掉落照工程里写的；
    /// 打死敌人掉的进世界里各人的背包。
    /// </summary>
    /// <param name="trip">出征进的那一块：烬站的那一格是入口，敌人甲是要清的目标，清完了走回入口撤离。不给就没有入口与目标。</param>
    private static Battle Area(WorldState world, BattleLoot? loot = null, bool trip = false)
    {
        CharacterDefinition As(string id, int agility) => TestBattles.Character(id, agility) with { Drops = Combat.Characters[id].Drops };
        return TestBattles.Start(
            4,
            1,
            [
                (As(CharacterDefinition.ProtagonistId, 9), CombatSide.Ally, new GridCell(0, 0)),
                (As("diren1", 2), CombatSide.Enemy, new GridCell(1, 0)),
                (As("diren2", 1), CombatSide.Enemy, new GridCell(2, 0)),
                (As("xuesheng", 5), CombatSide.Ally, new GridCell(3, 0)),
            ],
            static () => 0.0,
            OneHit,
            OneHitAttack,
            entrance: trip ? new GridCell(0, 0) : null,
            targets: trip ? [new GridCell(1, 0)] : null,
            loot: loot ?? BattleLoot.For(world, Loot, Chests));
    }

    /// <summary>
    /// 轮到的那个人用一下就打倒人的普通攻击打这个敌人，交回这一次出手记下的那几条：讨伐那一屏播完这一下追日志时，
    /// 即时提示那一行照的就是这几条。
    /// </summary>
    private static IReadOnlyList<BattleEvent> Strike(Battle battle, string foeId)
    {
        var target = battle.Combatants.Single(c => c.Character.Id == foeId);
        var before = battle.Log.Count;
        Assert.Null(battle.UseSkill(battle.Current.BasicAttack, target).Refusal);
        Assert.True(target.IsDown);
        return [.. battle.Log.Skip(before)];
    }

    /// <summary>背包里有什么：先随身栏那一排、再网格，照格的先后。</summary>
    private static IReadOnlyList<(string ItemId, int? Stars, int Count)> Contents(Bag bag) =>
        [.. bag.Carry.Concat(bag.Slots).OfType<ItemStack>().Select(s => (s.ItemId, s.Stars, s.Count))];

    private static TextCatalog ProjectText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    private static string ShippedFile(string contentPath) => File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", contentPath));
}
