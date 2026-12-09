using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>门的按键提示与出口旁那一行写哪一句：进建筑写进入那一栋，出建筑写离开那一栋，去别的区域写前往那一片。</summary>
/// <remarks>
/// 用词规矩在设计仓 design/界面系统.md 的「按键提示」一节。文本表里那几句的字不抄进用例：
/// 前面几条用一份内存里的表，只判挑的是哪一句、填的是谁的名字；最后一条读工程里那一份。
/// </remarks>
public class PassageWordsTests
{
    private static readonly TextCatalog Text = new(new Dictionary<string, string>
    {
        [PassageWords.EnterKey] = "进 {0}",
        [PassageWords.LeaveKey] = "出 {0}",
        [PassageWords.GoToKey] = "去 {0}",
        ["map.street"] = "街",
        ["map.shop"] = "铺子",
        ["map.square"] = "广场",
    });

    private static readonly MapDefinition Street = Map("street", MapKind.Area);
    private static readonly MapDefinition Shop = Map("shop", MapKind.Building);
    private static readonly MapDefinition Square = Map("square", MapKind.Area);

    private static MapDefinition Map(string id, MapKind kind) => new()
    {
        Id = id,
        NameKey = $"map.{id}",
        Scene = $"res://scenes/{id}.tscn",
        Kind = kind,
        Home = false,
        Exits = [],
        Doors = [],
    };

    [Fact]
    public void 从区域进一栋建筑_写进入那一栋()
    {
        Assert.Equal("进 铺子", PassageWords.DoorWords(Text, Street, Shop));
    }

    /// <summary>玩家要读出的是走出这栋楼，所以填脚下这一栋，不填门外那一片。</summary>
    [Fact]
    public void 从建筑里出去_写离开脚下这一栋()
    {
        Assert.Equal("出 铺子", PassageWords.DoorWords(Text, Shop, Street));
    }

    [Fact]
    public void 区域到区域的门与出口_都写前往那一片()
    {
        Assert.Equal("去 广场", PassageWords.DoorWords(Text, Street, Square));
        Assert.Equal("去 广场", PassageWords.ExitWords(Text, Square));
    }

    /// <summary>两栋建筑之间的门写什么还没定，出口表载入时就拒（MapAtlasTests），走到这里就是没核过。</summary>
    [Fact]
    public void 两栋建筑之间的门_这里不挑()
    {
        Assert.Throws<InvalidOperationException>(() => PassageWords.DoorWords(Text, Shop, Map("cellar", MapKind.Building)));
    }

    [Fact]
    public void 那一句的占位写错了_报出是哪一条()
    {
        var broken = new TextCatalog(new Dictionary<string, string> { [PassageWords.LeaveKey] = "出 {1}", ["map.shop"] = "铺子" });

        var e = Assert.Throws<InvalidDataException>(() => PassageWords.DoorWords(broken, Shop, Street));

        Assert.Contains(PassageWords.LeaveKey, e.Message);
    }

    /// <summary>
    /// 工程里的文本表与出口表：那三句都在。锈月酒馆的两扇门，进去那一扇与出来那一扇写的都是酒馆的名字，
    /// 用的是两句不同的话；出来那一扇不写门外那一区。填出来没有缺文本的占位。
    /// </summary>
    [Fact]
    public void 工程里锈月酒馆的两扇门_进出都写酒馆的名字_用的是两句()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var atlas = MapAtlasTests.Load();
        var district = atlas.MapOf("tavern_district");
        var tavern = atlas.MapOf("rust_moon_tavern");

        Assert.Empty(table.MissingKeys(PassageWords.TextKeys));
        var enter = PassageWords.DoorWords(table, district, tavern);
        var leave = PassageWords.DoorWords(table, tavern, district);
        var goTo = PassageWords.ExitWords(table, district);

        Assert.Contains(table[tavern.NameKey], enter);
        Assert.Contains(table[tavern.NameKey], leave);
        Assert.DoesNotContain(table[district.NameKey], leave);
        Assert.Contains(table[district.NameKey], goTo);
        Assert.Equal(3, new HashSet<string>([enter, leave, goTo]).Count);
        Assert.All((string[])[enter, leave, goTo], words => Assert.DoesNotContain("◆", words));
    }
}
