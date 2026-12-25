using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 开宝箱：背包里有它那一把钥匙才开得了；开时宝箱与钥匙各少一件，开出来的进同一个背包，几件、几颗星照那一份宝箱定义掷，
/// 会变异的拿到手时再掷一次；放不下就不让开、什么都不改，腾出地方再开，开出来的跟那一次一样。开成了几个宝箱进存档。
/// </summary>
public class ChestOpeningTests
{
    private static readonly ItemCatalog Items = ShippedChests.Items;
    private static readonly IReadOnlyDictionary<string, ChestDefinition> Chests = ShippedChests.Load();
    private static readonly LootConfig Loot = new() { MutationChance = 0.1 };

    [Fact]
    public void 开宝箱_宝箱与钥匙各少一件_开出来的进背包_开过的多一个()
    {
        var world = NewGame(width: 6, height: 2, carry: 2);
        Assert.True(world.Bag.TryAdd("lost_chest", null, 2));
        Assert.True(world.Bag.TryAdd("lost_chest_key", null, 1));
        var chest = Chests["lost_chest"];
        var expected = ChestOpening.Roll(chest, Items, Loot, world.Seed, 0);

        var result = ChestOpening.Open(world, world.Bag, BagPlace.Grid(0), Chests, Loot);

        Assert.True(result.Opened);
        Assert.Same(chest, result.Chest);
        Assert.Equal(expected, result.Gained);
        Assert.Equal(1, world.ChestsOpened);
        Assert.Equal(1, Count(world.Bag, "lost_chest"));
        Assert.Equal(0, Count(world.Bag, "lost_chest_key"));
        Assert.All(expected, s => Assert.Equal(s.Count, Count(world.Bag, s.ItemId)));
    }

    [Fact]
    public void 点到一堆占地里的哪一格都是那一个宝箱()
    {
        var world = NewGame(width: 6, height: 2, carry: 2);
        Assert.True(world.Bag.TryAdd("lost_chest", null, 1));
        Assert.True(world.Bag.TryAdd("lost_chest_key", null, 1));

        Assert.Same(Chests["lost_chest"], ChestOpening.ChestAt(world.Bag, BagPlace.Grid(7), Chests));
        Assert.True(ChestOpening.Open(world, world.Bag, BagPlace.Grid(7), Chests, Loot).Opened);
    }

    [Fact]
    public void 同一个种子同一个序号开出来的一样_几件与几颗星都在写的范围里()
    {
        foreach (var chest in Chests.Values)
        {
            for (var opened = 0; opened < 50; opened++)
            {
                var first = ChestOpening.Roll(chest, Items, Loot, worldSeed: 7, opened);
                Assert.Equal(first, ChestOpening.Roll(chest, Items, Loot, worldSeed: 7, opened));

                var pieces = first.Sum(s => s.Count);
                Assert.InRange(pieces, chest.Pieces.Min, chest.Pieces.Max);
                Assert.All(first, stack =>
                {
                    var item = Items.Items[stack.ItemId];
                    Assert.Contains(chest.Opens, id => id == stack.ItemId || Items.Items[id].MutatesIntoId == stack.ItemId);
                    if (item.HasQuality)
                    {
                        Assert.InRange(stack.Stars!.Value, chest.Stars.Min, chest.Stars.Max);
                    }
                    else
                    {
                        Assert.Null(stack.Stars);
                    }
                });
            }
        }
    }

    [Fact]
    public void 会变异的拿到手时掷变异()
    {
        var chest = OneGem() with { Opens = ["crop_01_harvest"] };

        Assert.Equal("crop_01_mutated", Assert.Single(ChestOpening.Roll(chest, Items, new LootConfig { MutationChance = 0.999999 }, 3, 0)).ItemId);
        Assert.Equal("crop_01_harvest", Assert.Single(ChestOpening.Roll(chest, Items, new LootConfig { MutationChance = 0.000001 }, 3, 0)).ItemId);
    }

    [Fact]
    public void 放不下就不让开_什么都不改_腾出地方再开开出来的跟那一次一样()
    {
        // 一种只开一颗宝石的宝箱：宝石占 2×2，网格里压着一样东西就放不下；几颗星从 1 到 10 掷，看得出是不是同一次。
        var chests = new Dictionary<string, ChestDefinition>(Chests) { ["iron_chest"] = OneGem() with { Stars = new() { Min = 1, Max = 10 } } };
        var world = NewGame(width: 2, height: 2, carry: 2);
        Assert.True(world.Bag.TryAdd("iron_chest", null, 1));
        Assert.True(world.Bag.TryAdd("iron_chest_key", null, 1));
        Assert.True(world.Bag.TryAdd("crop_03_seed", null, 1));
        var expected = ChestOpening.Roll(chests["iron_chest"], Items, Loot, world.Seed, 0);
        var before = world.Bag.Clone();

        var refused = ChestOpening.Open(world, world.Bag, BagPlace.Carry(0), chests, Loot);

        Assert.Equal(ChestOpenRefusal.NoRoom, refused.Refusal);
        Assert.Empty(refused.Gained);
        Assert.Equal(0, world.ChestsOpened);
        Assert.Equal(before.Carry, world.Bag.Carry);
        Assert.Equal(before.Slots, world.Bag.Slots);

        Assert.True(world.Bag.TryRemoveAt(0, 1));
        var opened = ChestOpening.Open(world, world.Bag, BagPlace.Carry(0), chests, Loot);

        Assert.True(opened.Opened);
        Assert.Equal(expected, opened.Gained);
        Assert.Equal(1, world.ChestsOpened);
    }

    [Fact]
    public void 失败路径_没有钥匙开不了_不是宝箱开不了_都什么都不改()
    {
        var world = NewGame(width: 6, height: 2, carry: 2);
        Assert.True(world.Bag.TryAdd("iron_chest", null, 1));
        Assert.True(world.Bag.TryAdd("jungle_chest_key", null, 1));
        Assert.True(world.Bag.TryAdd("crop_01_seed", null, 1));

        Assert.False(ChestOpening.HasKey(world.Bag, Chests["iron_chest"]));
        Assert.Equal(ChestOpenRefusal.NoKey, ChestOpening.Open(world, world.Bag, BagPlace.Carry(0), Chests, Loot).Refusal);
        Assert.Null(ChestOpening.ChestAt(world.Bag, BagPlace.Grid(0), Chests));
        Assert.Equal(ChestOpenRefusal.NotAChest, ChestOpening.Open(world, world.Bag, BagPlace.Grid(0), Chests, Loot).Refusal);
        Assert.Equal(ChestOpenRefusal.NotAChest, ChestOpening.Open(world, world.Bag, BagPlace.Grid(5), Chests, Loot).Refusal);
        Assert.Equal(0, world.ChestsOpened);
        Assert.Equal(1, Count(world.Bag, "iron_chest"));
        Assert.Equal(1, Count(world.Bag, "jungle_chest_key"));
    }

    [Fact]
    public void 失败路径_背包不是这一局里的_当场抛()
    {
        var world = NewGame(width: 6, height: 2, carry: 2);
        var stranger = new Bag(6, 2, 2, Items);
        Assert.True(stranger.TryAdd("iron_chest", null, 1));
        Assert.True(stranger.TryAdd("iron_chest_key", null, 1));

        Assert.Throws<ArgumentException>(() => ChestOpening.Open(world, stranger, BagPlace.Carry(0), Chests, Loot));
    }

    [Fact]
    public void 开成了几个宝箱进存档_读回来接着往下掷_复制的那一份也带着()
    {
        var world = NewGame(width: 6, height: 2, carry: 2);
        world.RecordChestOpened();
        world.RecordChestOpened();

        var shard = WorldShards.Write(world)[WorldShards.ChestsId];

        Assert.Equal(2, WorldShards.ReadChests(shard));
        Assert.Equal(2, world.Clone().ChestsOpened);
        Assert.Equal(0, WorldShards.ReadChests(WorldShards.WriteChests(0)));
        var error = Assert.Throws<InvalidDataException>(() => WorldShards.ReadChests(WorldShards.WriteChests(-1)));
        Assert.Contains("开成了几个宝箱不会少于 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 屏上那一行_开成了写开出了什么_放不下写怎么办()
    {
        var text = ProjectText();
        var opened = new ChestOpenResult(Chests["iron_chest"], null, [new CargoStack("crop_01_seed", null, 2), new CargoStack("crop_01_harvest", 3, 1)]);

        Assert.Empty(text.MissingKeys(ChestMenu.TextKeys));
        Assert.Equal("打开", text[ChestMenu.OpenKey]);
        Assert.Equal("打开了铁质宝箱：作物1种子×2、作物1（3 星）×1", ChestMenu.LineOf(opened, Items, text));
        Assert.Equal(
            "背包放不下开出来的东西，腾出地方再开",
            ChestMenu.LineOf(new ChestOpenResult(Chests["iron_chest"], ChestOpenRefusal.NoRoom, []), Items, text));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ChestMenu.LineOf(new ChestOpenResult(Chests["iron_chest"], ChestOpenRefusal.NoKey, []), Items, text));
    }

    [Fact]
    public void 宝箱与钥匙都卖得了_价照desc的基础价()
    {
        Assert.Equal(1000, Prices.DealOf("iron_chest", null, Items));
        Assert.Equal(30, Prices.DealOf("iron_chest_key", null, Items));
        Assert.Equal(1505050, Prices.DealOf("royal_chest", null, Items));
        Assert.Equal(208000, Prices.DealOf("royal_chest_key", null, Items));
    }

    /// <summary>一种只开一颗一星宝石1的宝箱，配铁质宝箱的钥匙。</summary>
    private static ChestDefinition OneGem() => new()
    {
        Id = "iron_chest",
        KeyId = "iron_chest_key",
        Opens = ["gem_01"],
        Pieces = new ChestRange { Min = 1, Max = 1 },
        Stars = new ChestRange { Min = 1, Max = 1 },
    };

    /// <summary>开新档：主角的背包这么大，名册里没有学生。</summary>
    private static WorldState NewGame(int width, int height, int carry) =>
        WorldState.NewGame(
            PlotGrid.Rectangle(new GridCell(0, 0), 2, 2, PlotState.Tilled), new Bag(width, height, carry, Items),
            TestCommissions.Content, TestEconomy.Config, TestCommissions.Seed, []);

    /// <summary>背包里这一样一共几件。</summary>
    private static int Count(Bag bag, string itemId) =>
        bag.Carry.Concat(bag.Slots).OfType<ItemStack>().Where(s => s.ItemId == itemId).Sum(s => s.Count);

    private static TextCatalog ProjectText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }
}
