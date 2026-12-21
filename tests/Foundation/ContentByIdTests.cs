using System.Text.Json;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>「一个文件一个实体」的内容按标识建表：一个标识只许对应一份定义，角色的标识只许一种写法。</summary>
/// <remarks>
/// 角色的标识取名字的拼音，同音的名字会撞上。不拦的话，撞上之后后读到的那份顶掉前一份、或者进不了
/// 名册，而这不报错 —— 表现只是某个角色不见了。
/// </remarks>
public class ContentByIdTests
{
    [Fact]
    public void 按标识建表_键是标识不是文件路径()
    {
        var catalog = Catalog(Source("base",
            ("characters/jin.json", Character("jin")),
            ("characters/someone.json", Character("tiejun"))));

        var byId = Characters(catalog);

        Assert.Equal(["jin", "tiejun"], byId.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("character.tiejun.name", byId["tiejun"].DisplayNameKey);
    }

    [Fact]
    public void 两份文件用了同一个标识当场报错并点名两份()
    {
        // 反证：云漪和另一个同音的人都按拼音取成 yunyi。
        var catalog = Catalog(Source("base",
            ("characters/yunyi.json", Character("yunyi")),
            ("characters/yunyi_new.json", Character("yunyi"))));

        var error = Assert.Throws<InvalidDataException>(() => Characters(catalog));

        Assert.Contains("「yunyi」", error.Message);
        Assert.Contains("characters/yunyi.json", error.Message);
        Assert.Contains("characters/yunyi_new.json", error.Message);
    }

    [Fact]
    public void mod的另一份文件撞了基础内容的标识也报_并说出各自来自哪里()
    {
        var catalog = Catalog(
            Source("base", ("characters/jin.json", Character("jin"))),
            Source("mod:example", ("characters/jin_gold.json", Character("jin"))));

        var error = Assert.Throws<InvalidDataException>(() => Characters(catalog));

        Assert.Contains("（来自 base）", error.Message);
        Assert.Contains("（来自 mod:example）", error.Message);
    }

    [Fact]
    public void 同一路径是mod有意整份替换_不算撞()
    {
        var catalog = Catalog(
            Source("base", ("characters/jin.json", Character("jin"))),
            Source("mod:example", ("characters/jin.json", TestCharacters.Json("jin", "mod.jin.name"))));

        var byId = Characters(catalog);

        Assert.Single(byId);
        Assert.Equal("mod.jin.name", byId["jin"].DisplayNameKey);
    }

    [Fact]
    public void 读不出来的那一份在报错里点名_原来那条留作内层()
    {
        // 序列化器的报错不知道读的是哪一份；一个目录里有许多份时，不点名就只能一份份去试。
        var catalog = Catalog(
            Source("base", ("characters/jin.json", Character("jin"))),
            Source("mod:example", ("characters/broken.json", """{ "id": "tiejun", "traitIds": [ }""")));

        var error = Assert.Throws<InvalidDataException>(() => Characters(catalog));

        Assert.Contains("characters/broken.json（来自 mod:example）", error.Message);
        Assert.IsType<JsonException>(error.InnerException, exactMatch: false);
    }

    [Fact]
    public void 撞上的几组一次全报()
    {
        // 一次只报一组的话，改完一组重跑才看得见下一组。
        var catalog = Catalog(Source("base",
            ("characters/a.json", Character("yunyi")),
            ("characters/b.json", Character("yunyi")),
            ("characters/c.json", Character("jin")),
            ("characters/d.json", Character("jin"))));

        var error = Assert.Throws<InvalidDataException>(() => Characters(catalog));

        Assert.Contains("「yunyi」", error.Message);
        Assert.Contains("「jin」", error.Message);
    }

    /// <summary>desc 人物开头那一段的几种写法：没有姓的连写，姓与名之间一条下划线，称呼单独算一段；同音撞了的在末尾接数字。</summary>
    [Theory]
    [InlineData("jin")]
    [InlineData("denghuo")]
    [InlineData("cui_ren")]
    [InlineData("bai_wenjin")]
    [InlineData("lao_miao")]
    [InlineData("a_wang")]
    [InlineData("yunyi2")]
    [InlineData("cui_ren2")]
    public void 角色标识是一段段小写字母_段间一条下划线_末尾可接数字(string id)
    {
        Assert.Equal(id, CharacterDefinition.Parse(Character(id), "测试").Id);
    }

    /// <summary>这几种写法各自都和一种合规的写法同音或只差一个符号，放过它们，撞名检查就拦不住那一对。</summary>
    [Theory]
    [InlineData("Jin")]       // 大写：与 jin 只差大小写
    [InlineData("tie-jun")]   // 连字符：与 tie_jun 同音
    [InlineData("jìn")]       // 声调
    [InlineData("_jin")]      // 下划线只许夹在两段中间
    [InlineData("jin_")]
    [InlineData("cui__ren")]
    [InlineData("jin_2")]     // 数字接在最后一段上，不另起一段
    [InlineData("yun2yi")]    // 数字只许在末尾
    [InlineData("2jin")]
    [InlineData("")]
    public void 写法不对的角色标识载入被拒并指出取法在哪(string id)
    {
        var error = Assert.Throws<InvalidDataException>(() => CharacterDefinition.Parse(Character(id), "测试"));

        Assert.Contains("desc/人物.md", error.Message);
    }

    [Fact]
    public void 没写标识的角色定义载入被拒()
    {
        Assert.Throws<InvalidDataException>(() => CharacterDefinition.Parse(
            TestCharacters.Json(id: null, "character.x.name"), "测试"));
    }

    private static ContentCatalog Catalog(params InMemoryContentSource[] sources)
    {
        var catalog = new ContentCatalog();
        foreach (var source in sources)
        {
            catalog.AddSource(source);
        }

        return catalog;
    }

    private static InMemoryContentSource Source(string name, params (string Path, string Json)[] files) =>
        new(name, files.ToDictionary(f => f.Path, f => f.Json));

    private static string Character(string id) => TestCharacters.Json(id, $"character.{id}.name");

    private static IReadOnlyDictionary<string, CharacterDefinition> Characters(ContentCatalog catalog) =>
        catalog.ResolveById(CharacterDefinition.ContentDirectory,
            e => CharacterDefinition.Parse(e.Text, e.RelativePath), c => c.Id);
}
