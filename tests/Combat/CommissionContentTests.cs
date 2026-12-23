using System.Text.Json;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>委托模板与委托配置：工程里那一份读得进来；缺一格、指错、对不上都在载入时被拒，问题一次全报。</summary>
/// <remarks>
/// 反证都在内存里改那几份文件的正文，不碰工程里的文件。字段表在设计仓 design/任务系统.md 的「委托有哪几格」一节。
/// </remarks>
public class CommissionContentTests
{
    private const string Relaxed = "commissions/placeholder_clear_relaxed.json";

    /// <summary>把工程里那几份中的一份照给定的改法改一下，交回改过的那一整份字典。</summary>
    private static Dictionary<string, string> Edited(string path, Action<JsonObject> edit)
    {
        var files = ShippedCommissions.Files();
        var json = JsonNode.Parse(files[path], documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!
            .AsObject();
        edit(json);
        files[path] = json.ToJsonString();
        return files;
    }

    private static JsonObject FirstDifficulty(JsonObject config) => config["difficulties"]!.AsArray()[0]!.AsObject();

    private static JsonObject FirstTrait(JsonObject config) => config["traits"]!.AsArray()[0]!.AsObject();

    [Fact]
    public void 工程里那一份读得进来_文字都在文本表里()
    {
        var content = ShippedCommissions.Content();
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Equal(6, content.Config.Difficulties.Count);
        Assert.Equal(8, content.Config.AdventureRanks.Count);
        Assert.Contains(content.Templates.Values, content.IsNoThreshold);
        Assert.Empty(table.MissingKeys(content.TextKeys));
    }

    /// <summary>这一份需求只出清理区域的轻松与简单：两份占位模板各指最低的两档难度。</summary>
    [Fact]
    public void 工程里有清理区域轻松与简单各一份占位模板()
    {
        var content = ShippedCommissions.Content();
        var lowestTwo = content.Config.Difficulties.Take(2).Select(d => d.Id).Order(StringComparer.Ordinal);

        var clear = content.Templates.Values.Where(t => t.Type == CommissionType.ClearArea).ToList();

        Assert.Equal(lowestTwo, clear.Select(t => t.DifficultyId).Order(StringComparer.Ordinal));
        Assert.All(clear, t => Assert.StartsWith("placeholder_", t.Id, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("type")]
    [InlineData("difficultyId")]
    [InlineData("objectiveKey")]
    [InlineData("minParty")]
    [InlineData("maxParty")]
    [InlineData("rewardCopper")]
    [InlineData("battleAreaId")]
    public void 模板缺一格载入被拒并点名哪一份哪一格(string key)
    {
        var files = Edited(Relaxed, json => Assert.True(json.Remove(key)));

        var e = Assert.Throws<InvalidDataException>(() => ShippedCommissions.Content(files));

        Assert.Contains(Relaxed, e.Message);
        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("boardSize")]
    [InlineData("difficulties")]
    [InlineData("adventureRanks")]
    [InlineData("traits")]
    public void 配置缺一格载入被拒并点名那一格(string key)
    {
        var files = Edited(CommissionConfig.ContentPath, json => Assert.True(json.Remove(key)));

        var e = Assert.Throws<JsonException>(() => ShippedCommissions.Content(files));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>画不画在左上角那一块也要写明：缺了就拒，不悄悄当成画或不画。</summary>
    [Theory]
    [InlineData("id")]
    [InlineData("nameKey")]
    [InlineData("shownInBattle")]
    public void 一种特性缺一格载入被拒并点名那一格(string key)
    {
        var files = Edited(CommissionConfig.ContentPath, json => Assert.True(FirstTrait(json).Remove(key)));
        var e = Assert.Throws<JsonException>(() => ShippedCommissions.Content(files));
        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 平常不画在左上角那一块()
    {
        var ordinary = Assert.Single(ShippedCommissions.Content().Config.Traits, t => t.Id == "ordinary");
        Assert.False(ordinary.ShownInBattle);
    }

    [Theory]
    [InlineData("depositCopper")]
    [InlineData("ratingGain")]
    [InlineData("ratingLoss")]
    [InlineData("experience")]
    [InlineData("costs")]
    public void 一档难度缺一格载入被拒并点名那一格(string key)
    {
        var files = Edited(CommissionConfig.ContentPath, json => Assert.True(FirstDifficulty(json).Remove(key)));

        var e = Assert.Throws<JsonException>(() => ShippedCommissions.Content(files));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("minPoints")]
    [InlineData("maxDifficultyId")]
    public void 一档冒险评级缺一格载入被拒并点名那一格(string key)
    {
        var files = Edited(
            CommissionConfig.ContentPath, json => Assert.True(json["adventureRanks"]!.AsArray()[1]!.AsObject().Remove(key)));

        var e = Assert.Throws<JsonException>(() => ShippedCommissions.Content(files));

        Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 一档难度没写某一类委托的时间与精力被拒并点名那一档与那一类()
    {
        var files = Edited(CommissionConfig.ContentPath, json => FirstDifficulty(json)["costs"] = new JsonArray());

        var e = Assert.Throws<InvalidDataException>(() => ShippedCommissions.Content(files));

        Assert.Contains("relaxed", e.Message);
        Assert.Contains(nameof(CommissionType.ClearArea), e.Message);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(3, 2)]
    [InlineData(2, 11)]
    public void 模板支持几人不在二到十人里或最少比最多还多被拒(int min, int max)
    {
        var files = Edited(Relaxed, json =>
        {
            json["minParty"] = min;
            json["maxParty"] = max;
        });

        var e = Assert.Throws<InvalidDataException>(() => ShippedCommissions.Content(files));

        Assert.Contains(Relaxed, e.Message);
    }

    [Fact]
    public void 模板写的目标不是文本表的键被拒()
    {
        var files = Edited(Relaxed, json => json["objectiveKey"] = "清掉仓库里的老鼠");

        var e = Assert.Throws<InvalidDataException>(() => ShippedCommissions.Content(files));

        Assert.Contains(nameof(CommissionTemplate.ObjectiveKey), e.Message);
    }

    /// <summary>几处对不上一次全报：模板指的难度不在册、评级最低一档的线不是 0、评级能接到的难度不在册，三处都在报错里。</summary>
    [Fact]
    public void 几处对不上一次全报()
    {
        var config = TestCommissions.Config with
        {
            AdventureRanks =
            [
                new AdventureRank { Id = "e", NameKey = "commission.rank.e.name", MinPoints = 5, MaxDifficultyId = "nowhere" },
            ],
        };
        var templates = new Dictionary<string, CommissionTemplate>
        {
            [TestCommissions.Free] = TestCommissions.Template(TestCommissions.Free, TestCommissions.Low),
            ["lost"] = TestCommissions.Template("lost", "missing_tier"),
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(templates, config));

        Assert.Contains("missing_tier", e.Message);
        Assert.Contains("要是 0", e.Message);
        Assert.Contains("nowhere", e.Message);
    }

    [Fact]
    public void 一份无门槛的模板都没有被拒()
    {
        var templates = new Dictionary<string, CommissionTemplate>
        {
            [TestCommissions.HardA] = TestCommissions.Template(TestCommissions.HardA, TestCommissions.High),
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(templates, TestCommissions.Config));

        Assert.Contains("无门槛", e.Message);
    }

    [Fact]
    public void 冒险评级的线不是一档比一档高被拒()
    {
        var config = TestCommissions.Config with
        {
            AdventureRanks =
            [
                new AdventureRank { Id = "e", NameKey = "commission.rank.e.name", MinPoints = 0, MaxDifficultyId = TestCommissions.Low },
                new AdventureRank { Id = "d", NameKey = "commission.rank.d.name", MinPoints = 0, MaxDifficultyId = TestCommissions.High },
            ],
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains("「d」", e.Message);
    }

    [Fact]
    public void 高一档的冒险评级能接到的难度比低一档还低被拒()
    {
        var config = TestCommissions.Config with
        {
            AdventureRanks =
            [
                new AdventureRank { Id = "e", NameKey = "commission.rank.e.name", MinPoints = 0, MaxDifficultyId = TestCommissions.High },
                new AdventureRank { Id = "d", NameKey = "commission.rank.d.name", MinPoints = 40, MaxDifficultyId = TestCommissions.Low },
            ],
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains("还低", e.Message);
    }

    /// <summary>最难那一档上了板就要有一档评级接得了它，不然委托板上写不出「要哪一档」。</summary>
    [Fact]
    public void 最高一档冒险评级接不到最难那一档难度被拒()
    {
        var config = TestCommissions.Config with
        {
            AdventureRanks =
            [
                new AdventureRank { Id = "e", NameKey = "commission.rank.e.name", MinPoints = 0, MaxDifficultyId = TestCommissions.Low },
                new AdventureRank { Id = "d", NameKey = "commission.rank.d.name", MinPoints = 40, MaxDifficultyId = TestCommissions.Low },
            ],
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains("谁都接不了", e.Message);
        Assert.Contains($"「{TestCommissions.High}」", e.Message);
    }

    /// <summary>委托越难给的委托经验越多（工作区根 desc/各类公式计算.md 的「经验」）：高那一档不比低那一档多，被拒并点名。</summary>
    [Fact]
    public void 难的那一档委托经验不比易的多被拒()
    {
        var low = TestCommissions.Config.Difficulties[0];
        var high = TestCommissions.Config.Difficulties[1] with { Experience = low.Experience };
        var config = TestCommissions.Config with { Difficulties = [low, high] };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains($"难度「{TestCommissions.High}」给 {low.Experience} 点委托经验", e.Message, StringComparison.Ordinal);
    }

    /// <summary>委托板跟着学生等级那张表：第一档不从 1 级起、线不是一档比一档高、出到的难度不在册或比上一档低、最后一档出不到最难那一档，一次全报。</summary>
    [Fact]
    public void 委托板跟着学生等级那张表写错了一次全报()
    {
        var config = TestCommissions.Config with
        {
            BoardTiers =
            [
                new BoardTier { MinAverageLevel = 2, MaxDifficultyId = TestCommissions.High },
                new BoardTier { MinAverageLevel = 2, MaxDifficultyId = TestCommissions.Low },
                new BoardTier { MinAverageLevel = 5, MaxDifficultyId = "nowhere" },
            ],
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains("第一档的线是 2 级，要是 1", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 2 档的线 2 级不比上一档的 2 级高", e.Message, StringComparison.Ordinal);
        Assert.Contains($"第 2 档出到的「{TestCommissions.Low}」比上一档的「{TestCommissions.High}」还低", e.Message, StringComparison.Ordinal);
        Assert.Contains("第 3 档出到的难度「nowhere」不在册", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 委托板跟着学生等级那张表最后一档出不到最难那一档被拒()
    {
        var config = TestCommissions.Config with { BoardTiers = [new BoardTier { MinAverageLevel = 1, MaxDifficultyId = TestCommissions.Low }] };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains($"最难那一档「{TestCommissions.High}」的委托一条都上不了板", e.Message, StringComparison.Ordinal);
    }

    /// <summary>平均等级落在哪一档就出到那一档写的难度；不到 1 级当场报错。</summary>
    [Theory]
    [InlineData(1.0, TestCommissions.Low)]
    [InlineData(2.99, TestCommissions.Low)]
    [InlineData(3.0, TestCommissions.High)]
    [InlineData(30.0, TestCommissions.High)]
    public void 委托板出到哪一档照学生的平均等级查(double averageLevel, string expected)
    {
        var config = TestCommissions.Config with
        {
            BoardTiers =
            [
                new BoardTier { MinAverageLevel = 1, MaxDifficultyId = TestCommissions.Low },
                new BoardTier { MinAverageLevel = 3, MaxDifficultyId = TestCommissions.High },
            ],
        };

        Assert.Equal(expected, config.MaxDifficultyOnBoard(averageLevel));
        Assert.Throws<ArgumentOutOfRangeException>(() => config.MaxDifficultyOnBoard(0.9));
    }

    [Fact]
    public void 接得到哪一档与最低要哪一档评级都从配置读()
    {
        var config = TestCommissions.Config;

        Assert.True(config.Reaches(config.AdventureRanks[0], TestCommissions.Low));
        Assert.False(config.Reaches(config.AdventureRanks[0], TestCommissions.High));
        Assert.Equal("d", config.RankNeededFor(TestCommissions.High).Id);
        Assert.Equal("e", config.RankNeededFor(TestCommissions.Low).Id);
    }

    [Fact]
    public void 同一档难度写了两次被拒()
    {
        var config = TestCommissions.Config with
        {
            Difficulties = [.. TestCommissions.Config.Difficulties, TestCommissions.Difficulty(TestCommissions.High, 1, 1, 1, 500)],
        };

        var e = Assert.Throws<InvalidDataException>(() => CommissionContent.Build(TestCommissions.Content.Templates, config));

        Assert.Contains($"「{TestCommissions.High}」写了 2 次", e.Message);
    }

    /// <summary>押金按难度查表，无门槛的那一类不收：最低那一档的表里写着押金也一样。</summary>
    [Fact]
    public void 押金按难度查表_无门槛的那一类不收()
    {
        var config = TestCommissions.Config with
        {
            Difficulties =
            [
                TestCommissions.Difficulty(TestCommissions.Low, deposit: 5, hours: 3, energy: 20, experience: 60),
                TestCommissions.Difficulty(TestCommissions.High, deposit: 40, hours: 6, energy: 40, experience: 120),
            ],
        };
        var content = CommissionContent.Build(TestCommissions.Content.Templates, config);

        Assert.Equal(0, content.DepositOf(content.Templates[TestCommissions.Free]));
        Assert.Equal(40, content.DepositOf(content.Templates[TestCommissions.HardA]));
    }

    [Fact]
    public void 时间与精力按类型与难度查表()
    {
        var content = TestCommissions.Content;

        var cheap = content.CostOf(content.Templates[TestCommissions.Free]);
        var dear = content.CostOf(content.Templates[TestCommissions.HardB]);

        Assert.Equal((3, 20), (cheap.Hours, cheap.Energy));
        Assert.Equal((6, 40), (dear.Hours, dear.Energy));
    }
}
