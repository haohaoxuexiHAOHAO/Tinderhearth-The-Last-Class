using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>能走动的那几张图与出口表：工程里那一份读得进来，基地到酒馆区来回都通；指错、缺格、对不上都在载入时被拒，并点名哪一张、哪一条。</summary>
/// <remarks>
/// 规则在工作区根 desc/经营规则.md 的「在城区里走动」，几片城区谁挨着谁在 desc/特殊建筑.md 的「城区各片」。
/// 反证都在内存里改那几份文件的正文，不碰工程里的文件。
/// </remarks>
public class MapAtlasTests
{
    private const string Base = "maps/base.json";
    private const string OldTown = "maps/old_town.json";
    private const string TavernDistrict = "maps/tavern_district.json";

    /// <summary>工程里那几份图，键是内容目录里的相对路径（例如 <c>maps/base.json</c>），值是正文。</summary>
    private static Dictionary<string, string> ShippedFiles()
    {
        var dir = Path.Combine(RepoFiles.Root(), "data", MapDefinition.ContentDirectory);
        return Directory.GetFiles(dir, "*.json")
            .Order(StringComparer.Ordinal)
            .ToDictionary(p => $"{MapDefinition.ContentDirectory}/{Path.GetFileName(p)}", File.ReadAllText, StringComparer.Ordinal);
    }

    /// <summary>照这一份文件读出全部的图；不给就读工程里那一份。别的用例要读工程里的图表也从这里拿。</summary>
    internal static MapAtlas Load(Dictionary<string, string>? files = null)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files ?? ShippedFiles()));
        return MapAtlas.Load(catalog);
    }

    /// <summary>把工程里那几份中的一份照给定的改法改一下，交回改过的那一整份字典。</summary>
    private static Dictionary<string, string> Edited(string path, Action<JsonObject> edit)
    {
        var files = ShippedFiles();
        var json = JsonNode.Parse(files[path])!.AsObject();
        edit(json);
        files[path] = json.ToJsonString();
        return files;
    }

    private static JsonObject ExitOf(JsonObject map, string id) =>
        map["exits"]!.AsArray().Select(e => e!.AsObject()).Single(e => (string?)e["id"] == id);

    private static JsonObject DoorOf(JsonObject map, string id) =>
        map["doors"]!.AsArray().Select(d => d!.AsObject()).Single(d => (string?)d["id"] == id);

    /// <summary>从这张图的这条出口走出去，到哪张图的哪条出口。</summary>
    private static (string Map, string Exit) Through(MapAtlas atlas, string map, string exit)
    {
        var link = atlas.MapOf(map).ExitOf(exit) ?? throw new InvalidOperationException($"图「{map}」没有出口「{exit}」");
        return (link.ToMap, link.ToExit);
    }

    /// <summary>从这张图的这扇门进出，到哪张图的哪扇门。</summary>
    private static (string Map, string Door) ThroughDoor(MapAtlas atlas, string map, string door)
    {
        var link = atlas.MapOf(map).DoorOf(door) ?? throw new InvalidOperationException($"图「{map}」没有门「{door}」");
        return (link.ToMap, link.ToDoor);
    }

    [Fact]
    public void 工程里那一份读得进来_基地正好一张_名字都在文本表里()
    {
        var atlas = Load();
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Equal("base", atlas.Home.Id);
        Assert.Single(atlas.Maps.Values, m => m.Home);
        Assert.Empty(table.MissingKeys(atlas.TextKeys));
    }

    [Fact]
    public void 基地往北是废弃旧城区_再往北是酒馆区_两条都走得回去()
    {
        var atlas = Load();

        Assert.Equal(("old_town", "South"), Through(atlas, "base", "North"));
        Assert.Equal(("base", "North"), Through(atlas, "old_town", "South"));
        Assert.Equal(("tavern_district", "South"), Through(atlas, "old_town", "North"));
        Assert.Equal(("old_town", "North"), Through(atlas, "tavern_district", "South"));
    }

    [Fact]
    public void 酒馆区的门通到锈月酒馆里面_里面那扇门通回来()
    {
        var atlas = Load();

        Assert.Equal(("rust_moon_tavern", "Door"), ThroughDoor(atlas, "tavern_district", "RustMoonDoor"));
        Assert.Equal(("tavern_district", "RustMoonDoor"), ThroughDoor(atlas, "rust_moon_tavern", "Door"));
        Assert.Empty(atlas.MapOf("rust_moon_tavern").Exits);
    }

    /// <summary>锈月酒馆是一栋建筑，别的几张是区域：门的按键提示照这个写进入还是离开（desc/特殊建筑.md 的「城区各片」与「锈月酒馆」）。</summary>
    [Fact]
    public void 锈月酒馆是建筑_基地与城区那几片是区域()
    {
        var atlas = Load();

        Assert.Equal(MapKind.Building, atlas.MapOf("rust_moon_tavern").Kind);
        Assert.All(
            atlas.Maps.Values.Where(m => m.Id != "rust_moon_tavern"),
            m => Assert.Equal(MapKind.Area, m.Kind));
    }

    [Fact]
    public void 一扇门连着两栋建筑被拒_写进入还是离开还没定()
    {
        var files = Edited(TavernDistrict, json => json["kind"] = nameof(MapKind.Building));

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「tavern_district」的门「RustMoonDoor」通向的图「rust_moon_tavern」也是一栋建筑", e.Message);
        Assert.Contains("图「rust_moon_tavern」的门「Door」通向的图「tavern_district」也是一栋建筑", e.Message);
    }

    [Theory]
    [InlineData("\"Tower\"")]
    [InlineData("7")]
    public void 图是哪一种认不出被拒_点名哪一份(string kind)
    {
        var files = Edited(OldTown, json => json["kind"] = JsonNode.Parse(kind));

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(OldTown, e.Message);
    }

    [Fact]
    public void 工程里每一条出口与每一扇门走过去再原路走回来_都回到出发的那一个()
    {
        var atlas = Load();

        foreach (var map in atlas.Maps.Values)
        {
            foreach (var exit in map.Exits)
            {
                Assert.Equal((map.Id, exit.Id), Through(atlas, exit.ToMap, exit.ToExit));
            }

            foreach (var door in map.Doors)
            {
                Assert.Equal((map.Id, door.Id), ThroughDoor(atlas, door.ToMap, door.ToDoor));
            }
        }
    }

    [Fact]
    public void 门通向不在册的图被拒_点名哪张图哪扇门()
    {
        var files = Edited(TavernDistrict, json => DoorOf(json, "RustMoonDoor")["toMap"] = "nowhere");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「tavern_district」的门「RustMoonDoor」", e.Message);
        Assert.Contains("「nowhere」不在册", e.Message);
    }

    [Fact]
    public void 门通向那张图上没有的门被拒_写出那张图有哪几扇()
    {
        var files = Edited(TavernDistrict, json => DoorOf(json, "RustMoonDoor")["toDoor"] = "BackDoor");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「rust_moon_tavern」的门「BackDoor」，那张图没有这扇门（它有：Door）", e.Message);
    }

    [Fact]
    public void 门指向那边的出口不算_门只通门()
    {
        var files = Edited(TavernDistrict, json =>
        {
            var door = DoorOf(json, "RustMoonDoor");
            door["toMap"] = "old_town";
            door["toDoor"] = "North";
        });

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「old_town」的门「North」，那张图没有这扇门（它一扇门都没有）", e.Message);
    }

    [Fact]
    public void 一张图上出口与门重名被拒()
    {
        var files = Edited(TavernDistrict, json => DoorOf(json, "RustMoonDoor")["id"] = "South");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「tavern_district」的出口与门里「South」写了 2 次", e.Message);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("toMap")]
    [InlineData("toDoor")]
    public void 一扇门缺一格载入被拒并点名哪一份哪一格(string key)
    {
        var files = Edited(TavernDistrict, json => Assert.True(DoorOf(json, "RustMoonDoor").Remove(key)));

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(TavernDistrict, e.Message);
        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 出口通向不在册的图被拒_点名哪张图哪条出口与指的那张()
    {
        var files = Edited(Base, json => ExitOf(json, "North")["toMap"] = "nowhere");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「base」的出口「North」", e.Message);
        Assert.Contains("「nowhere」不在册", e.Message);
    }

    [Fact]
    public void 出口通向那张图上没有的出口被拒_写出那张图有哪几条()
    {
        var files = Edited(Base, json => ExitOf(json, "North")["toExit"] = "East");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「base」的出口「North」", e.Message);
        Assert.Contains("图「old_town」的出口「East」", e.Message);
        Assert.Contains("North、South", e.Message);
    }

    [Fact]
    public void 出口通向它自己那张图被拒()
    {
        var files = Edited(OldTown, json => ExitOf(json, "North")["toMap"] = "old_town");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「old_town」的出口「North」通向它自己那张图", e.Message);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("nameKey")]
    [InlineData("scene")]
    [InlineData("kind")]
    [InlineData("home")]
    [InlineData("exits")]
    [InlineData("doors")]
    public void 一张图缺一格载入被拒并点名哪一份哪一格(string key)
    {
        var files = Edited(OldTown, json => Assert.True(json.Remove(key)));

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(OldTown, e.Message);
        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("toMap")]
    [InlineData("toExit")]
    public void 一条出口缺一格载入被拒并点名哪一份哪一格(string key)
    {
        var files = Edited(OldTown, json => Assert.True(ExitOf(json, "North").Remove(key)));

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(OldTown, e.Message);
        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 一条出口一扇门都没有的图被拒()
    {
        var files = Edited(OldTown, json => json["exits"] = new JsonArray());

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「old_town」一条出口、一扇门都没有", e.Message);
    }

    [Theory]
    [InlineData("scenes/city/old_town.tscn")]
    [InlineData("res://data/maps/old_town.json")]
    [InlineData("")]
    public void 场景不是一个res路径的场景被拒(string scene)
    {
        var files = Edited(OldTown, json => json["scene"] = scene);

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(OldTown, e.Message);
        Assert.Contains("res://", e.Message);
    }

    [Fact]
    public void 一张图上两条出口同名被拒()
    {
        var files = Edited(OldTown, json => ExitOf(json, "South")["id"] = "North");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「old_town」的出口与门里「North」写了 2 次", e.Message);
    }

    [Fact]
    public void 没有一张图是基地被拒()
    {
        var files = Edited(Base, json => json["home"] = false);

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("没有一张图的 home 是 true", e.Message);
    }

    [Fact]
    public void 两张图都写成基地被拒_点名是哪两张()
    {
        var files = Edited(OldTown, json => json["home"] = true);

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("home 是 true 的图有 2 张（base、old_town）", e.Message);
    }

    [Fact]
    public void 两张图用同一个场景被拒()
    {
        var files = Edited(OldTown, json => json["scene"] = "res://scenes/base/base.tscn");

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("图「base」「old_town」用的是同一个场景", e.Message);
    }

    [Fact]
    public void 几处对不上一次全报()
    {
        var files = Edited(Base, json => ExitOf(json, "North")["toMap"] = "nowhere");
        var oldTown = JsonNode.Parse(files[OldTown])!.AsObject();
        ExitOf(oldTown, "South")["id"] = "North";
        files[OldTown] = oldTown.ToJsonString();

        var e = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("2 处对不上", e.Message);
        Assert.Contains("「nowhere」不在册", e.Message);
        Assert.Contains("「North」写了 2 次", e.Message);
    }

    [Fact]
    public void 按标识找一张不在册的图_写出在册的有哪几张()
    {
        var e = Assert.Throws<KeyNotFoundException>(() => Load().MapOf("nowhere"));

        Assert.Contains("base、old_town、rust_moon_tavern、tavern_district", e.Message);
    }

    [Fact]
    public void 场景里的出口与门与表对得上就没有问题()
    {
        var atlas = Load();

        Assert.Empty(MapSceneCheck.Problems(atlas.MapOf("old_town"), ["South", "North"], []));
        Assert.Empty(MapSceneCheck.Problems(atlas.MapOf("tavern_district"), ["South"], ["RustMoonDoor"]));
    }

    [Fact]
    public void 场景里少了一条又多了一条_一次全报并点名()
    {
        var oldTown = Load().MapOf("old_town");

        var problems = MapSceneCheck.Problems(oldTown, ["North", "Gate"], []);

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("少了出口「South」", StringComparison.Ordinal) && p.Contains("「base」", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("多了出口「Gate」", StringComparison.Ordinal));
    }

    [Fact]
    public void 表里是门_场景里摆成了出口也算对不上()
    {
        var tavernDistrict = Load().MapOf("tavern_district");

        var problems = MapSceneCheck.Problems(tavernDistrict, ["South", "RustMoonDoor"], []);

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("少了门「RustMoonDoor」", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("多了出口「RustMoonDoor」", StringComparison.Ordinal));
    }
}
