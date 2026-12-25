using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>
/// 宝箱定义：工程里那十种照工作区根 desc/物品.md 的「宝箱与钥匙」——小型七种、大型三种，一种宝箱配一把钥匙、一一对应，
/// 开出几件与几颗星照那张表按稀有度与大小抄；写错的载入时一次全报。
/// </summary>
public class ChestDefinitionTests
{
    /// <summary>desc 那张表：稀有度 → 小型开出几件、大型开出几件、开出来的几颗星。没有那一种的写 null。</summary>
    private static readonly Dictionary<string, ((int, int)? Small, (int, int)? Large, (int, int) Stars)> Table = new()
    {
        ["common"] = ((1, 2), null, (1, 3)),
        ["uncommon"] = ((2, 3), null, (1, 4)),
        ["rare"] = ((2, 3), (4, 5), (2, 5)),
        ["epic"] = ((3, 4), (5, 6), (3, 7)),
        ["legendary"] = (null, (6, 8), (5, 10)),
    };

    private static readonly string[] Large = ["lost_chest", "spirit_chest", "royal_chest"];

    [Fact]
    public void 工程里十种宝箱_小型七种大型三种_各配一把钥匙()
    {
        var chests = ShippedChests.Load();
        var items = ShippedChests.Items;

        Assert.Equal(10, chests.Count);
        Assert.Equal(
            Large.Order(StringComparer.Ordinal),
            chests.Keys.Where(id => items.Items[id].Footprint.Width == 2).Order(StringComparer.Ordinal));
        Assert.All(chests.Values, chest =>
        {
            var box = items.Items[chest.Id];
            var key = items.Items[chest.KeyId];
            var size = Large.Contains(chest.Id) ? 2 : 1;
            Assert.Equal((size, size), (box.Footprint.Width, box.Footprint.Height));
            Assert.Equal((1, 1), (key.Footprint.Width, key.Footprint.Height));
            Assert.Equal(box.RarityId, key.RarityId);
            Assert.All(new[] { box, key }, part =>
            {
                Assert.False(part.HasQuality);
                Assert.Null(part.MutatesIntoId);
                Assert.Equal(10, part.StackLimit);
                Assert.True(part.Sellable);
                Assert.NotNull(part.BasePriceCopper);
            });
        });
        Assert.Equal(chests.Count, chests.Values.Select(c => c.KeyId).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void 开出几件与几颗星照desc那张表按稀有度与大小抄()
    {
        var items = ShippedChests.Items;

        Assert.All(ShippedChests.Load().Values, chest =>
        {
            var row = Table[items.Items[chest.Id].RarityId];
            var pieces = (Large.Contains(chest.Id) ? row.Large : row.Small)
                ?? throw new InvalidOperationException($"{chest.Id} 那一档 desc 里没有这么大的");
            Assert.Equal(pieces, (chest.Pieces.Min, chest.Pieces.Max));
            Assert.Equal(row.Stars, (chest.Stars.Min, chest.Stars.Max));
        });
    }

    [Fact]
    public void 钥匙叫宝箱的名字加钥匙_说明是打开那一种宝箱的钥匙()
    {
        var items = ShippedChests.Items;
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.All(ShippedChests.Load().Values, chest =>
        {
            var name = text[items.Items[chest.Id].NameKey];
            Assert.Equal($"{name}钥匙", text[items.Items[chest.KeyId].NameKey]);
            Assert.Equal($"打开{name}的钥匙", text[items.Items[chest.KeyId].DescriptionKey]);
        });
    }

    [Fact]
    public void 失败路径_一把钥匙配两种宝箱_类别不对_不在册_一次全报()
    {
        var items = ShippedChests.Items;
        ChestDefinition[] chests =
        [
            Chest("iron_chest", "iron_chest_key"),
            Chest("jungle_chest", "iron_chest_key"),
            Chest("deep_sea_chest", "jungle_chest"),
            Chest("no_such_chest", "deep_sea_chest_key"),
        ];

        var problems = ChestDefinition.Problems(chests, items);

        Assert.Contains("宝箱「iron_chest」「jungle_chest」配的是同一把钥匙「iron_chest_key」 —— 一把钥匙只配一种宝箱", problems);
        Assert.Contains("宝箱定义「deep_sea_chest」：钥匙「jungle_chest」的类别是「chest」，要是「key」", problems);
        Assert.Contains("宝箱定义「no_such_chest」：宝箱「no_such_chest」不在册", problems);
        Assert.Contains(problems, p => p.StartsWith("物品「royal_chest」是宝箱，却没有宝箱定义", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("物品「royal_chest_key」是钥匙，却没有哪一种宝箱配它", StringComparison.Ordinal));
    }

    [Fact]
    public void 失败路径_物品表空的或指不到_范围倒过来_星数出界()
    {
        var items = ShippedChests.Items;
        var all = ShippedChests.Load().Values.ToList();
        all[all.FindIndex(c => c.Id == "iron_chest")] = Chest("iron_chest", "iron_chest_key") with { Opens = [] };
        all[all.FindIndex(c => c.Id == "jungle_chest")] = Chest("jungle_chest", "jungle_chest_key") with { Opens = ["crop_01_sead"] };
        all[all.FindIndex(c => c.Id == "jade_chest")] = Chest("jade_chest", "jade_chest_key") with
        {
            Pieces = new ChestRange { Min = 3, Max = 2 },
            Stars = new ChestRange { Min = 1, Max = 11 },
        };

        var problems = ChestDefinition.Problems(all, items);

        Assert.Equal(
            [
                "宝箱定义「iron_chest」：开出什么那张表（opens）是空的，至少写一样",
                "宝箱定义「jade_chest」：开出几件写的是 3–2，最少比最多还多",
                "宝箱定义「jade_chest」：几颗星写的是 1–11，星数要在 1–10 里",
                "宝箱定义「jungle_chest」：开出什么的第 1 样「crop_01_sead」不在册",
            ],
            problems);
    }

    [Fact]
    public void 失败路径_工程里那一份写错_载入时报出是哪一份()
    {
        var files = ShippedChests.Files();
        files["chests/iron_chest.json"] = files["chests/iron_chest.json"].Replace("\"iron_chest_key\"", "\"iron_chest_kye\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => ChestDefinition.LoadAll(ShippedChests.Catalog(files), ShippedChests.Items));

        Assert.Contains("宝箱定义「iron_chest」：钥匙「iron_chest_kye」不在册", error.Message, StringComparison.Ordinal);
        Assert.Contains("物品「iron_chest_key」是钥匙，却没有哪一种宝箱配它", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 失败路径_少写一格或者范围从0起_读的时候就被拒()
    {
        const string noPieces = """{ "id": "iron_chest", "keyId": "iron_chest_key", "opens": ["crop_01_harvest"], "stars": { "min": 1, "max": 3 } }""";
        const string zero = """{ "id": "iron_chest", "keyId": "iron_chest_key", "opens": ["crop_01_harvest"], "pieces": { "min": 0, "max": 2 }, "stars": { "min": 1, "max": 3 } }""";

        Assert.ThrowsAny<Exception>(() => ChestDefinition.Parse(noPieces, "chests/iron_chest.json"));
        Assert.ThrowsAny<Exception>(() => ChestDefinition.Parse(zero, "chests/iron_chest.json"));
    }

    /// <summary>一份宝箱定义：开出作物1，一件、一颗星。</summary>
    private static ChestDefinition Chest(string id, string keyId) => new()
    {
        Id = id,
        KeyId = keyId,
        Opens = ["crop_01_harvest"],
        Pieces = new ChestRange { Min = 1, Max = 1 },
        Stars = new ChestRange { Min = 1, Max = 1 },
    };
}
