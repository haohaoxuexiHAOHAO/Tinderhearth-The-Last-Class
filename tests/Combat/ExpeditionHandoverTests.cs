using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 委托完成时学生交东西：从他这一趟拿到的、还在他背包里的东西里交 1 件最差的（先比稀有度，再比星数，再比价），
/// 送进家旁边的货物箱；主角不交，撤出关卡与失败不交。结算那一屏一人一块写这一趟拿到了什么，学生那一块再写交了什么。
/// </summary>
public class ExpeditionHandoverTests
{
    private static readonly ItemCatalog Items = ShippedItems.Load();
    private static readonly GameDate Day = new(1, Season.Spring, 3);
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
    private static readonly CharacterDefinition A = TestCharacters.Definition("a", constitution: 5);
    private static readonly CharacterDefinition B = TestCharacters.Definition("b", constitution: 5);

    [Fact]
    public void 先比稀有度_再比星数_再比价_都在背包里才挑得上()
    {
        var bag = new Bag(12, 6, Items);
        Assert.True(bag.TryAddAll([("gem_04", 1, 1), ("gem_02", 9, 1), ("gem_02", 2, 1), ("crop_04_seed", null, 1), ("crop_01_seed", null, 1)]));

        Assert.Equal([Stack("gem_02", 9, 1)], ExpeditionHandover.Pick([Stack("gem_04", 1, 1), Stack("gem_02", 9, 1)], bag, Items));
        Assert.Equal([Stack("gem_02", 2, 1)], ExpeditionHandover.Pick([Stack("gem_02", 9, 1), Stack("gem_02", 2, 1)], bag, Items));
        Assert.Equal([Stack("crop_01_seed", null, 1)], ExpeditionHandover.Pick([Stack("crop_04_seed", null, 1), Stack("crop_01_seed", null, 1)], bag, Items));
        Assert.Equal([Stack("gem_04", 1, 1)], ExpeditionHandover.Pick([Stack("gem_01", 1, 1), Stack("gem_04", 1, 1)], bag, Items));
        Assert.Empty(ExpeditionHandover.Pick([Stack("gem_01", 1, 1)], bag, Items));
    }

    [Fact]
    public void 委托完成时学生交一件进货物箱_主角不交_账上写每个人拿到了什么()
    {
        var world = SetOff();
        Assert.True(world.StudentBags["a"].TryAddAll([("gem_04", 3, 1), ("crop_01_seed", null, 2)]));
        var gains = Gains(("jin", Stack("gem_01", 1, 1)), ("a", Stack("gem_04", 3, 1)), ("a", Stack("crop_01_seed", null, 2)));

        var ledger = Settle(world, BattleOutcome.Completed, gains);

        Assert.Equal([new CargoStack("crop_01_seed", null, 1)], world.Cargo.Stacks);
        Assert.Equal(1, world.StudentBags["a"].Slots.OfType<ItemStack>().Single(s => s.ItemId == "crop_01_seed").Count);
        Assert.Equal(["jin", "a"], ledger.Loot.Select(l => l.CharacterId));
        Assert.Equal([Stack("gem_01", 1, 1)], ledger.Loot[0].Gained);
        Assert.Empty(ledger.Loot[0].Delivered);
        Assert.Equal([Stack("gem_04", 3, 1), Stack("crop_01_seed", null, 2)], ledger.Loot[1].Gained);
        Assert.Equal([Stack("crop_01_seed", null, 1)], ledger.Loot[1].Delivered);
    }

    [Theory]
    [InlineData(BattleOutcome.Retreated)]
    [InlineData(BattleOutcome.Defeat)]
    public void 撤出关卡与失败不交_拿到的照旧留着(BattleOutcome outcome)
    {
        var world = SetOff();
        Assert.True(world.StudentBags["a"].TryAdd("crop_01_seed", null, 2));

        var ledger = Settle(world, outcome, Gains(("a", Stack("crop_01_seed", null, 2))));

        Assert.True(world.Cargo.IsEmpty);
        Assert.Equal(2, world.StudentBags["a"].Slots.OfType<ItemStack>().Single().Count);
        Assert.Empty(ledger.Loot[1].Delivered);
    }

    [Fact]
    public void 什么都没拿到的不交_拿到的都不在了也不交()
    {
        var world = SetOff();

        var ledger = Settle(world, BattleOutcome.Completed, Gains(("a", Stack("gem_02", 1, 1))));

        Assert.True(world.Cargo.IsEmpty);
        Assert.Empty(ledger.Loot[1].Delivered);
        Assert.Empty(ledger.Loot[0].Gained);
    }

    [Fact]
    public void 失败路径_拿到东西的人不在这一趟里_结算被拒世界不动()
    {
        var world = SetOff();
        var before = world.Time;

        Assert.Throws<ArgumentException>(() => Settle(world, BattleOutcome.Completed, Gains(("b", Stack("gem_02", 1, 1)))));
        Assert.Equal(before, world.Time);
        Assert.NotNull(world.Expedition);
    }

    [Fact]
    public void 结算那一屏_一人一块写拿到了什么_学生下面写交了什么_写不下折行()
    {
        var world = SetOff();
        Assert.True(world.StudentBags["a"].TryAdd("crop_01_seed", null, 2));
        var ledger = Settle(world, BattleOutcome.Completed, Gains(("a", Stack("crop_01_seed", null, 2))));
        var characters = new Dictionary<string, CharacterDefinition> { ["jin"] = Jin, ["a"] = A };
        var text = new TextCatalog(new Dictionary<string, string>
        {
            [ExpeditionResultPage.LootKey] = "{0}：{1}",
            [ExpeditionResultPage.NoLootKey] = "{0}：没拿到东西",
            [ExpeditionResultPage.DeliveredKey] = "交到货物箱 {0}",
            [LootText.StackKey] = "{0}×{1}",
            [LootText.JoinKey] = "、",
            [ItemNames.WithStarsKey] = "{0}（{1} 星）",
            [Jin.DisplayNameKey] = "烬",
            [A.DisplayNameKey] = "学生",
            ["item.crop_01_seed.name"] = "作物1种子",
        });

        Assert.Equal(
            ["烬：没拿到东西", "学生：作物1种子×2", "交到货物箱 作物1种子×1"],
            ExpeditionResultPage.LootLines(ledger, characters, text, ExpeditionResultLayout.LootCharsPerLine));
        Assert.Equal(["学生：作物", "1种子×2"], ExpeditionResultPage.LootLines(ledger, characters, text, 5).Skip(2).Take(2));
    }

    private static LootStack Stack(string itemId, int? stars, int count) => new(Items.Items[itemId], stars, count);

    private static IReadOnlyDictionary<string, IReadOnlyList<LootStack>> Gains(params (string Id, LootStack Stack)[] gained) =>
        gained.GroupBy(g => g.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<LootStack>)[.. g.Select(x => x.Stack)]);

    private static ExpeditionLedger Settle(WorldState world, BattleOutcome outcome, IReadOnlyDictionary<string, IReadOnlyList<LootStack>> gains) =>
        ExpeditionSettlement.Settle(world, outcome, [], TestCommissions.Content, TestCommissions.Combat, [A, B], TestEnergy.Config, gains);

    /// <summary>主角带 a 去了无门槛那一条；背包装的是工程里的物品，学生各有一个空背包。</summary>
    private static WorldState SetOff()
    {
        var free = new PostedCommission(TestCommissions.Free, Day, "plain");
        var world = new WorldState(
            Day,
            PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
            new Bag(6, 2, 2, Items),
            CommissionBoard.Restore([free]),
            new AdventureRating(40),
            TestCommissions.Seed,
            TestEconomy.NewWallet(),
            TestEconomy.NewDebt(),
            studentBags: new Dictionary<string, Bag> { ["a"] = new Bag(6, 2, Items), ["b"] = new Bag(6, 2, Items) });
        var prep = new ExpeditionPrep(free, world, TestCommissions.Content, TestCommissions.Combat, Jin, [A, B], TestEnergy.Config);
        Assert.True(prep.Toggle(prep.Members.Single(m => m.Id == "a")));
        prep.Depart();
        return world;
    }
}
