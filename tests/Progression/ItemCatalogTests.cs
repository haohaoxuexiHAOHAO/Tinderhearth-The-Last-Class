using System.Globalization;
using System.Text.Json;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.UI;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>
/// 物品定义、类别与两条轴的档位：缺一格被拒、名字写成中文串被拒、指不到在册的被拒、显示色不在色板里或撞色带被拒，
/// 多放一份档位文件不改代码照样读得进来。
/// </summary>
/// <remarks>
/// 规则在设计仓 design/物品系统.md 的「物品定义」与「档位」两节。玩法数值这里一个都不测 —— 基础价与系数还没有值，堆上限是占位。
/// </remarks>
public class ItemCatalogTests
{
    /// <summary>一份完整且合法的物品 JSON。各测试从它出发删或改一处。</summary>
    private const string FullItemJson = """
        {
          "id": "turnip_seed",
          "nameKey": "item.turnip_seed.name",
          "descriptionKey": "item.turnip_seed.description",
          "categoryId": "seed",
          "footprint": { "width": 1, "height": 1 },
          "rarityId": "low",
          "hasQuality": false,
          "stackLimit": 20,
          "basePriceCopper": null,
          "discardable": true,
          "sellable": true,
          "useEffectId": null,
          "confirmBeforeUse": false,
          "mutatesIntoId": null
        }
        """;

    /// <summary>一份完整且合法的稀有度 JSON。</summary>
    private const string FullRarityJson = """
        {
          "id": "low",
          "nameKey": "item_rarity.low.name",
          "sortOrder": 1,
          "basePriceFactor": null,
          "displayColor": "copper 3"
        }
        """;

    /// <summary>一份完整且合法的品质 JSON。</summary>
    private const string FullQualityJson = """
        {
          "id": "common",
          "nameKey": "item_quality.common.name",
          "sortOrder": 2,
          "basePriceFactor": null,
          "displayColor": "ash 6"
        }
        """;

    /// <summary>测试用的一小份色板：几条色带各一两档，与仓库里那份无关，色板改了这里不跟着动。</summary>
    private static readonly Palette TestPalette = Palette.Parse(
        [
            "GIMP Palette",
            "#",
            "  1   1   1\tash 6",
            "  2   2   2\tember 4",
            "  3   3   3\tember 5",
            "  4   4   4\tspirit 3",
            "  5   5   5\tcopper 3",
            "  6   6   6\tice 4",
            "  7   7   7\tgold 5",
        ],
        "测试色板");

    // ── 物品定义 ──────────────────────────────────────────────────────

    /// <summary>先证明那份 JSON 本身是好的，否则下面每一条「删一个键就失败」都可能是假绿。</summary>
    [Fact]
    public void 完整的物品定义解析得出来()
    {
        var item = ItemDefinition.Parse(FullItemJson, "turnip_seed.json");

        Assert.Equal("turnip_seed", item.Id);
        Assert.Equal("seed", item.CategoryId);
        Assert.Equal(new ItemFootprint { Width = 1, Height = 1 }, item.Footprint);
        Assert.False(item.HasQuality);
        Assert.Equal(20, item.StackLimit);
        Assert.Null(item.BasePriceCopper);
        Assert.Null(item.UseEffectId);
        Assert.Equal(["item.turnip_seed.name", "item.turnip_seed.description"], item.TextKeys);
    }

    /// <summary>字段表里每一格都要写，缺一格解析时就报错。</summary>
    /// <remarks>
    /// 「有无品质」与「用掉前要不要一道确认」两格也在里面：它们的 <c>false</c> 是合法值，给默认值会让新加的一类静默落到
    /// 其中一边。「还没给值的价」与「没有使用效果」写显式的 <c>null</c>，不写这个键同样被拒。
    /// </remarks>
    [Theory]
    [InlineData("id")]
    [InlineData("nameKey")]
    [InlineData("descriptionKey")]
    [InlineData("categoryId")]
    [InlineData("footprint")]
    [InlineData("rarityId")]
    [InlineData("hasQuality")]
    [InlineData("stackLimit")]
    [InlineData("basePriceCopper")]
    [InlineData("discardable")]
    [InlineData("sellable")]
    [InlineData("useEffectId")]
    [InlineData("confirmBeforeUse")]
    [InlineData("mutatesIntoId")]
    public void 物品定义缺任一格都在解析时报错(string keyToDrop)
    {
        var broken = WithoutKey(FullItemJson, keyToDrop);

        var error = Assert.Throws<JsonException>(() => ItemDefinition.Parse(broken, "broken.json"));

        Assert.Contains(keyToDrop, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>名称与描述写成中文串、或者不是键的写法，载入被拒，报错里点名是哪一份、哪一格。</summary>
    [Theory]
    [InlineData("nameKey", "萝卜种子")]
    [InlineData("nameKey", "turnip")]
    [InlineData("nameKey", "item.萝卜.name")]
    [InlineData("descriptionKey", "一种根菜的种子")]
    [InlineData("descriptionKey", "item.turnip seed.description")]
    public void 名称或描述不是文本键就被拒(string key, string value)
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed.json", WithValue(FullItemJson, key, $"\"{value}\""))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("items/turnip_seed.json", error.Message);
        Assert.Contains(key, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>键的写法：几段字母、数字与下划线用点连起来。文本表里现有的几种写法都算。</summary>
    [Theory]
    [InlineData("item.crop_01_seed.name", true)]
    [InlineData("boot.contentReady", true)]
    [InlineData("ui.game_menu.page.codex_crop", true)]
    [InlineData("name", false)]
    [InlineData("item..name", false)]
    [InlineData("1item.name", false)]
    [InlineData("作物.name", false)]
    [InlineData("", false)]
    public void 文本键的写法(string key, bool expected)
    {
        Assert.Equal(expected, TextKey.IsWellFormed(key));
    }

    /// <summary>堆上限必须为正；基础价要么还没给值、要么为正。</summary>
    [Theory]
    [InlineData("stackLimit", "0")]
    [InlineData("stackLimit", "-1")]
    [InlineData("basePriceCopper", "0")]
    [InlineData("basePriceCopper", "-5")]
    public void 堆上限与基础价填了不合理的数就被拒(string key, string value)
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed.json", WithValue(FullItemJson, key, value))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains(key, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>占地的宽与高都要写，缺一格解析时就报错、点名缺的是哪一格。</summary>
    [Theory]
    [InlineData("{ \"height\": 1 }", "width")]
    [InlineData("{ \"width\": 1 }", "height")]
    public void 占地缺宽或高都在解析时报错(string footprintJson, string missing)
    {
        var broken = WithValue(FullItemJson, "footprint", footprintJson);

        var error = Assert.Throws<JsonException>(() => ItemDefinition.Parse(broken, "broken.json"));

        Assert.Contains(missing, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>占地的宽与高各是至少 1 的整数格；写成 0、负数、小数、字符串或干脆写 null，载入被拒并点名是哪一份、哪一格。</summary>
    [Theory]
    [InlineData("{ \"width\": 0, \"height\": 1 }", "width")]
    [InlineData("{ \"width\": 1, \"height\": -2 }", "height")]
    [InlineData("{ \"width\": 1.5, \"height\": 1 }", "width")]
    [InlineData("{ \"width\": \"2\", \"height\": 1 }", "width")]
    [InlineData("null", "footprint")]
    public void 占地的宽高不是正整数就被拒(string footprintJson, string field)
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed.json", WithValue(FullItemJson, "footprint", footprintJson))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("items/turnip_seed.json", error.Message);
        Assert.Contains(field, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>占地不止 1×1 也读得进来，宽与高各是各的。</summary>
    [Fact]
    public void 大东西的占地读得进来()
    {
        var item = ItemDefinition.Parse(WithValue(FullItemJson, "footprint", "{ \"width\": 2, \"height\": 3 }"), "big.json");

        Assert.Equal(2, item.Footprint.Width);
        Assert.Equal(3, item.Footprint.Height);
        Assert.Equal("2×3", item.Footprint.ToString());
    }

    /// <summary>使用效果现在只许不填：效果那一侧还没有数据表，填了的引用解析不到。</summary>
    /// <remarks>放过它的话，「能用」的物品用下去什么都不发生，而那不报错。</remarks>
    [Fact]
    public void 使用效果现在只许是空的()
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed.json", WithValue(FullItemJson, "useEffectId", "\"heal_small\""))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("heal_small", error.Message);
    }

    // ── 类别与引用 ────────────────────────────────────────────────────

    /// <summary>类别带层级：父类别接得上就读得进来，物品只存自己那一个类别。</summary>
    [Fact]
    public void 类别是一张带层级的表()
    {
        var items = ItemCatalog.Load(Catalog(ShippedLikeTables()), TestPalette.BandOf);

        Assert.Equal("material", items.Categories["herb"].ParentId);
        Assert.Null(items.Categories["material"].ParentId);
        Assert.Equal("seed", items.Items["turnip_seed"].CategoryId);
    }

    /// <summary>物品填的类别或稀有度不在册，载入被拒，点名是哪种物品的哪一格；两处一起错就一次报两句。</summary>
    [Fact]
    public void 类别或稀有度不在册就被拒并点名()
    {
        var broken = WithValue(WithValue(FullItemJson, "categoryId", "\"tool\""), "rarityId", "\"legendary\"");

        var error = Assert.Throws<InvalidDataException>(
            () => ItemCatalog.Load(Catalog(ShippedLikeTables(("items/turnip_seed.json", broken))), TestPalette.BandOf));

        Assert.Contains("物品「turnip_seed」的类别「tool」不在册", error.Message);
        Assert.Contains("物品「turnip_seed」的稀有度「legendary」不在册", error.Message);
    }

    /// <summary>父类别指不到、或者层级绕成一个圈，载入被拒。</summary>
    [Theory]
    [InlineData("\"tool\"", "上一层「tool」不在册")]
    [InlineData("\"herb\"", "绕回了")]
    public void 类别的层级接不上就被拒(string materialParent, string expected)
    {
        var catalog = Catalog(ShippedLikeTables(("item_categories/material.json", CategoryJson("material", materialParent))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains(expected, error.Message);
    }

    /// <summary>两份文件用了同一个标识当场报错 —— 读法与作物定义同一套，后读到的那份不许静默顶掉前一份。</summary>
    [Fact]
    public void 两份物品用同一个标识就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed_copy.json", FullItemJson)));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("items/turnip_seed.json", error.Message);
        Assert.Contains("items/turnip_seed_copy.json", error.Message);
    }

    // ── 档位 ──────────────────────────────────────────────────────────

    /// <summary>两条轴的档位每一项都要写，缺一项解析时就报错。还没给值的系数写显式的 null，不写这个键同样被拒。</summary>
    [Theory]
    [InlineData("Rarity", "id")]
    [InlineData("Rarity", "nameKey")]
    [InlineData("Rarity", "sortOrder")]
    [InlineData("Rarity", "basePriceFactor")]
    [InlineData("Rarity", "displayColor")]
    [InlineData("Quality", "id")]
    [InlineData("Quality", "nameKey")]
    [InlineData("Quality", "sortOrder")]
    [InlineData("Quality", "basePriceFactor")]
    [InlineData("Quality", "displayColor")]
    public void 档位缺任一声明项都在解析时报错(string axisName, string keyToDrop)
    {
        var axis = Enum.Parse<ItemTierAxis>(axisName);
        var full = axis == ItemTierAxis.Rarity ? FullRarityJson : FullQualityJson;

        var error = Assert.Throws<JsonException>(() => ItemTier.Parse(WithoutKey(full, keyToDrop), "broken.json"));

        Assert.Contains(keyToDrop, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>显示色不是色板里的一档，载入被拒，点名是哪一轴的哪一档。</summary>
    [Fact]
    public void 显示色不在色板里就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(
            ("item_rarities/low.json", WithValue(FullRarityJson, "displayColor", "\"copper 9\"")),
            ("item_qualities/common.json", WithValue(FullQualityJson, "displayColor", "\"sky 5\""))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("稀有度「low」的显示色「copper 9」不在色板里", error.Message);
        Assert.Contains("品质「common」的显示色「sky 5」不在色板里", error.Message);
    }

    /// <summary>品质顶上那一级的两个值落在同一条色带上，载入被拒 —— 它们只靠星色分。</summary>
    [Fact]
    public void 品质顶上那一级同一条色带就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(("item_qualities/mutated.json", QualityJson("mutated", 5, "ember 4"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("色带「ember」", error.Message);
        Assert.Contains("legendary", error.Message);
        Assert.Contains("mutated", error.Message);
    }

    /// <summary>其余各档与顶上那一级同一条色带，同样被拒。</summary>
    [Fact]
    public void 其余各档与顶上那一级同色带也被拒()
    {
        var catalog = Catalog(ShippedLikeTables(("item_qualities/common.json", QualityJson("common", 2, "spirit 3"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("品质「common」的显示色与顶上那一级的「mutated」同在色带「spirit」上", error.Message);
    }

    /// <summary>反证：顶上那一级各占一条色带、其余各档共用一条别的，读得进来。缺了它就分不出判的是撞色带还是凡是同色都拒。</summary>
    [Fact]
    public void 各占一条色带的品质表读得进来()
    {
        var items = ItemCatalog.Load(Catalog(ShippedLikeTables()), TestPalette.BandOf);

        Assert.Equal(["poor", "common", "fine", "superb", "legendary", "mutated"], items.Qualities.Select(q => q.Id));
    }

    /// <summary>排序位允许重复：同一级的两个值都在册，按排序位排、同一级里按标识排。</summary>
    [Fact]
    public void 排序位允许重复()
    {
        var items = ItemCatalog.Load(Catalog(ShippedLikeTables()), TestPalette.BandOf);

        var top = items.Qualities.Where(q => q.SortOrder == 5).Select(q => q.Id).ToList();
        Assert.Equal(["legendary", "mutated"], top);
        Assert.Equal(top, items.Qualities.TakeLast(2).Select(q => q.Id));
    }

    /// <summary>同一级的几档共用一个基础价系数：同一级里一个给了值、一个没给，载入被拒。</summary>
    [Fact]
    public void 同一级的系数不一样就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(
            ("item_qualities/legendary.json", WithValue(QualityJson("legendary", 5, "ember 5"), "basePriceFactor", "2.5"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("排序位 5 那一级", error.Message);
    }

    /// <summary>
    /// 多放一份品质档位文件、不改代码，载入成功，而且它照自己的排序位排进去
    /// （设计仓 decisions/ADR-0025-取值集的家由加一个的代价决定.md 的内容型反证）。
    /// </summary>
    /// <remarks>
    /// 读工程里那几份档位，再多放一份；代码里没有哪一处写着「品质有几档」或按序号取某一档。
    /// 新的那一档与工程里的 fine 同一级，同一级共用一个基础价系数，所以系数照那一份填。
    /// </remarks>
    [Fact]
    public void 多放一份品质档位文件不改代码就读得进来()
    {
        var files = ShippedTableFiles();
        var fine = ItemTier.Parse(files["item_qualities/fine.json"], "item_qualities/fine.json");
        var factor = fine.BasePriceFactor?.ToString(CultureInfo.InvariantCulture) ?? "null";
        files["item_qualities/heirloom.json"] =
            WithValue(QualityJson("heirloom", fine.SortOrder, "ash 6"), "basePriceFactor", factor);

        var items = ItemCatalog.Load(Catalog(files), PaletteFile.ReadPalette().BandOf);

        Assert.Equal(["poor", "common", "fine", "heirloom", "superb", "legendary", "mutated"], items.Qualities.Select(q => q.Id));
    }

    /// <summary>一条轴一档都没读到就被拒：目录名拼错或者没进发行包，不会有哪一份文件替它报错。</summary>
    [Fact]
    public void 一条轴一档都没有就被拒()
    {
        var files = ShippedLikeTables();
        foreach (var path in files.Keys.Where(p => p.StartsWith("item_qualities/", StringComparison.Ordinal)).ToList())
        {
            files.Remove(path);
        }

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(Catalog(files), TestPalette.BandOf));

        Assert.Contains("品质那一轴一档都没有", error.Message);
        Assert.Contains("item_qualities/", error.Message);
    }

    /// <summary>稀有度那一轴同一条反证：多放一份档位文件、不改代码，载入成功，排在它的排序位上。</summary>
    /// <remarks>新的那一档与工程里的 epic 同一级，同一级共用一个基础价系数，所以系数照那一份填。</remarks>
    [Fact]
    public void 多放一份稀有度档位文件不改代码就读得进来()
    {
        var files = ShippedTableFiles();
        var epic = ItemTier.Parse(files["item_rarities/epic.json"], "item_rarities/epic.json");
        var factor = epic.BasePriceFactor?.ToString(CultureInfo.InvariantCulture) ?? "null";
        files["item_rarities/relic.json"] = WithValue(RarityJson("relic", epic.SortOrder, "ice 4"), "basePriceFactor", factor);

        var items = ItemCatalog.Load(Catalog(files), PaletteFile.ReadPalette().BandOf);

        Assert.Equal(["common", "uncommon", "rare", "epic", "relic", "legendary", "mutated"], items.Rarities.Select(r => r.Id));
    }

    /// <summary>稀有度顶上那一档的两个名字落在同一条色带上，载入被拒 —— 不带品质的东西变没变异只靠框认。</summary>
    [Fact]
    public void 稀有度顶上那一档同一条色带就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(("item_rarities/relic.json", RarityJson("relic", 3, "gold 5"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("稀有度顶上那一档的「high」「relic」都在色带「gold」上", error.Message);
    }

    /// <summary>反证：顶上那一档的两个名字各占一条色带，读得进来，两个都排在最上面。</summary>
    [Fact]
    public void 稀有度顶上那一档各占一条色带就读得进来()
    {
        var items = ItemCatalog.Load(
            Catalog(ShippedLikeTables(("item_rarities/relic.json", RarityJson("relic", 3, "spirit 3")))), TestPalette.BandOf);

        Assert.Equal(["high", "relic"], items.Rarities.TakeLast(2).Select(r => r.Id));
    }

    /// <summary>稀有度同一档的两个名字共用一个基础价系数：一个给了值、一个没给，载入被拒，点名是稀有度。</summary>
    [Fact]
    public void 稀有度同一档的系数不一样就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(
            ("item_rarities/relic.json", WithValue(RarityJson("relic", 3, "spirit 3"), "basePriceFactor", "2"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("稀有度排序位 3 那一级", error.Message);
    }

    /// <summary>工程里的稀有度照 desc 五档，顶上那一档有传奇与变异两个名字。</summary>
    [Fact]
    public void 工程里的稀有度是五档加变异()
    {
        var items = ItemCatalog.Load(Catalog(ShippedTableFiles()), PaletteFile.ReadPalette().BandOf);

        Assert.Equal(["common", "uncommon", "rare", "epic", "legendary", "mutated"], items.Rarities.Select(r => r.Id));
        Assert.Equal(2, items.Rarities.Count(r => r.SortOrder == items.Rarities.Max(t => t.SortOrder)));
        Assert.Equal(["mutated"], items.Rarities.Where(r => r.MarksMutation).Select(r => r.Id));
    }

    // ── 变异 ──────────────────────────────────────────────────────────

    /// <summary>会变异的指到落在标了变异那一档的另一种，读得进来；那一种与没写会变异的都是 null。</summary>
    [Fact]
    public void 变异出来的那一种落在标了变异的那一档就读得进来()
    {
        var items = ItemCatalog.Load(Catalog(WithMutation()), TestPalette.BandOf);

        Assert.Equal("turnip_mutated", items.Items["turnip"].MutatesIntoId);
        Assert.Null(items.Items["turnip_mutated"].MutatesIntoId);
        Assert.Null(items.Items["turnip_seed"].MutatesIntoId);
    }

    /// <summary>
    /// 变异了是哪一种指错了：指到不在册的、指到的那一种档不对、有无品质对不上、两种指到同一种、变异出来的又写了会变，一次全报。
    /// </summary>
    [Fact]
    public void 变异了是哪一种指错了_一次全报()
    {
        var catalog = Catalog(WithMutation(
            ("items/radish.json", ItemJson("radish", "low", hasQuality: true, mutatesInto: "radish_gone")),
            ("items/leek.json", ItemJson("leek", "low", hasQuality: true, mutatesInto: "turnip_seed")),
            ("items/bean.json", ItemJson("bean", "low", hasQuality: false, mutatesInto: "bean_mutated")),
            ("items/bean_mutated.json", ItemJson("bean_mutated", "mutated", hasQuality: true, mutatesInto: null)),
            ("items/beet.json", ItemJson("beet", "low", hasQuality: true, mutatesInto: "turnip_mutated")),
            ("items/kale_mutated.json", ItemJson("kale_mutated", "mutated", hasQuality: true, mutatesInto: "turnip"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("物品「radish」的 MutatesIntoId「radish_gone」不在册", error.Message);
        Assert.Contains("物品「leek」变异出来的「turnip_seed」稀有度是「low」", error.Message);
        Assert.Contains("物品「bean」声明了无品质，变异出来的「bean_mutated」却有品质", error.Message);
        Assert.Contains("物品「beet」「turnip」变异了都是「turnip_mutated」", error.Message);
        Assert.Contains("物品「kale_mutated」落在变异那一档，又写了变异了是「turnip」", error.Message);
    }

    /// <summary>有物品会变异，稀有度那一轴却一档都没标变异：变异出来的那一种该落在哪一档答不出来，载入被拒。</summary>
    [Fact]
    public void 有物品会变异_稀有度却一档都没标变异就被拒()
    {
        var files = WithMutation();
        files["item_rarities/mutated.json"] = RarityJson("mutated", 3, "spirit 3");

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(Catalog(files), TestPalette.BandOf));

        Assert.Contains("物品「turnip」写了变异了是哪一种，稀有度那一轴却没有一档标 MarksMutation", error.Message);
    }

    /// <summary>标变异的档不对：两档都标、标在不是顶上的那一级、标在品质那一轴，各报一句，一次全报。</summary>
    [Fact]
    public void 标变异的档不对就被拒_一次全报()
    {
        var catalog = Catalog(WithMutation(
            ("item_rarities/mid.json", WithValue(RarityJson("mid", 2, "ice 4"), "marksMutation", "true")),
            ("item_qualities/fine.json", WithValue(QualityJson("fine", 3, "ash 6"), "marksMutation", "true"))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("稀有度「mid」「mutated」都标了 MarksMutation", error.Message);
        Assert.Contains("稀有度「mid」标了 MarksMutation，排序位却是 2、不在顶上那一级 3", error.Message);
        Assert.Contains("品质「fine」标了 MarksMutation", error.Message);
    }

    /// <summary>变异了是哪一种写成空串，载入被拒：不会变异要写 null，空串分不清是漏填还是不会。</summary>
    [Fact]
    public void 变异了是哪一种写成空串就被拒()
    {
        var catalog = Catalog(ShippedLikeTables(("items/turnip_seed.json", WithValue(FullItemJson, "mutatesIntoId", "\"\""))));

        var error = Assert.Throws<InvalidDataException>(() => ItemCatalog.Load(catalog, TestPalette.BandOf));

        Assert.Contains("items/turnip_seed.json", error.Message);
        Assert.Contains("mutatesIntoId", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ── 工程里那一份 ──────────────────────────────────────────────────

    /// <summary>工程里那几份类别与档位，按仓库里的色板读得进来；它们要的文字文本表里都有。</summary>
    [Fact]
    public void 工程里的物品数据读得进来而且文字都在()
    {
        var items = ItemCatalog.Load(Catalog(ShippedTableFiles()), PaletteFile.ReadPalette().BandOf);
        var textPath = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(textPath), textPath));

        Assert.NotEmpty(items.Rarities);
        Assert.NotEmpty(items.Qualities);
        Assert.Empty(text.MissingKeys(items.TextKeys));
    }

    // ── 工具 ──────────────────────────────────────────────────────────

    /// <summary>
    /// 一份齐全的小表：三个类别、三档稀有度、六档品质（顶上那一级两个值各占一条色带），加一种物品。
    /// 传进来的那几份按路径顶掉或补上。
    /// </summary>
    private static Dictionary<string, string> ShippedLikeTables(params (string Path, string Json)[] overrides)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["item_categories/material.json"] = CategoryJson("material", "null"),
            ["item_categories/herb.json"] = CategoryJson("herb", "\"material\""),
            ["item_categories/seed.json"] = CategoryJson("seed", "null"),
            ["item_rarities/low.json"] = RarityJson("low", 1, "copper 3"),
            ["item_rarities/mid.json"] = RarityJson("mid", 2, "ice 4"),
            ["item_rarities/high.json"] = RarityJson("high", 3, "gold 5"),
            ["item_qualities/poor.json"] = QualityJson("poor", 1, "ash 6"),
            ["item_qualities/common.json"] = QualityJson("common", 2, "ash 6"),
            ["item_qualities/fine.json"] = QualityJson("fine", 3, "ash 6"),
            ["item_qualities/superb.json"] = QualityJson("superb", 4, "ash 6"),
            ["item_qualities/legendary.json"] = QualityJson("legendary", 5, "ember 5"),
            ["item_qualities/mutated.json"] = QualityJson("mutated", 5, "spirit 3"),
            ["items/turnip_seed.json"] = FullItemJson,
        };
        foreach (var (path, json) in overrides)
        {
            files[path] = json;
        }

        return files;
    }

    /// <summary>
    /// 那份小表加上标了变异的那一档（与 high 同一级、另一条色带），一种会变异的芜菁与它变异出来的那一种。
    /// 传进来的那几份按路径顶掉或补上。
    /// </summary>
    private static Dictionary<string, string> WithMutation(params (string Path, string Json)[] overrides) =>
        ShippedLikeTables(
        [
            ("item_rarities/mutated.json", WithValue(RarityJson("mutated", 3, "spirit 3"), "marksMutation", "true")),
            ("items/turnip.json", ItemJson("turnip", "low", hasQuality: true, mutatesInto: "turnip_mutated")),
            ("items/turnip_mutated.json", ItemJson("turnip_mutated", "mutated", hasQuality: true, mutatesInto: null)),
            .. overrides,
        ]);

    /// <summary>一种药材：标识、稀有度、有无品质与变异了是哪一种照给的填，其余照 <see cref="FullItemJson"/>。</summary>
    private static string ItemJson(string id, string rarity, bool hasQuality, string? mutatesInto)
    {
        (string Key, string Value)[] values =
        [
            ("id", $"\"{id}\""),
            ("nameKey", $"\"item.{id}.name\""),
            ("descriptionKey", $"\"item.{id}.description\""),
            ("categoryId", "\"herb\""),
            ("rarityId", $"\"{rarity}\""),
            ("hasQuality", hasQuality ? "true" : "false"),
            ("mutatesIntoId", mutatesInto is null ? "null" : $"\"{mutatesInto}\""),
        ];
        var json = FullItemJson;
        foreach (var (key, value) in values)
        {
            json = WithValue(json, key, value);
        }

        return json;
    }

    /// <summary>工程里那几个内容目录（类别、两条轴、物品）的全部文件，见 <see cref="ShippedItems"/>。</summary>
    private static Dictionary<string, string> ShippedTableFiles() => ShippedItems.Files();

    private static string CategoryJson(string id, string parentJson) =>
        $$"""{ "id": "{{id}}", "nameKey": "item_category.{{id}}.name", "parentId": {{parentJson}} }""";

    private static string RarityJson(string id, int sortOrder, string color) =>
        $$"""
        { "id": "{{id}}", "nameKey": "item_rarity.{{id}}.name", "sortOrder": {{sortOrder}},
          "basePriceFactor": null, "displayColor": "{{color}}" }
        """;

    private static string QualityJson(string id, int sortOrder, string color) =>
        $$"""
        { "id": "{{id}}", "nameKey": "item_quality.{{id}}.name", "sortOrder": {{sortOrder}},
          "basePriceFactor": null, "displayColor": "{{color}}" }
        """;

    private static ContentCatalog Catalog(Dictionary<string, string> files)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files));
        return catalog;
    }

    /// <summary>从一份 JSON 里去掉一个顶层键，用来造「缺字段」的输入。</summary>
    private static string WithoutKey(string json, string key) =>
        Rewrite(json, key, replacement: null);

    /// <summary>把一份 JSON 里一个顶层键的值换成给定的那一段 JSON；没有这个键就补上。</summary>
    private static string WithValue(string json, string key, string valueJson) =>
        Rewrite(json, key, valueJson);

    private static string Rewrite(string json, string key, string? replacement)
    {
        using var document = JsonDocument.Parse(json);
        var kept = document.RootElement
            .EnumerateObject()
            .Where(property => property.Name != key)
            .Select(property => $"\"{property.Name}\":{property.Value.GetRawText()}")
            .ToList();
        if (replacement is not null)
        {
            kept.Add($"\"{key}\":{replacement}");
        }

        return $"{{{string.Join(",", kept)}}}";
    }
}
