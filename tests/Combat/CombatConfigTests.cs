using System.Text.Json.Nodes;
using Tinderhearth.Rules.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 战斗配置里命中、伤害、我方必备的技能、AI 的线、状态怎么叠与升级那几节：工程里那一份读得通，desc 定了的几个数照 desc；
/// 缺一格、写错一格载入被拒。
/// </summary>
/// <remarks>反证都在工程里那一份的副本上改，不改那份文件。</remarks>
public class CombatConfigTests
{
    /// <summary>
    /// 命中几率的上下限与挨着时的距离倍率照工作区根 desc/各类公式计算.md 的「命中」，「标记」最多叠 999 层照 desc/状态.md 那一行。
    /// 叠加的折算比例是起步值、以后照测试调，这里不核它是几：在 0 到 1 之间由载入时核（见下面被拒的那几条）。
    /// </summary>
    [Fact]
    public void 工程里那一份读得通_desc定了的几个数照desc()
    {
        var config = CombatConfig.Parse(Shipped().ToJsonString());

        Assert.Equal(0.05, config.Hit.MinChance);
        Assert.Equal(0.95, config.Hit.MaxChance);
        Assert.Equal(0.5, config.Hit.DodgeMultiplierAt(1));
        Assert.True(config.Damage.DefenseK > 0);
        Assert.Equal(999, config.Statuses.MaxLayers[CombatStatusIds.Marked]);
    }

    /// <summary>
    /// 升级那一节照工作区根 desc/角色面板.md 的「等级与点数」与「四项属性」：最高 30 级、每升 1 级 2 点属性点、每升 5 级 1 点战斗天赋点、
    /// 每项属性最多 999。每一级要攒多少经验是起步值，这里不核是几：写全了没有由载入时核（见下面被拒的那几条）。
    /// </summary>
    [Fact]
    public void 工程里的升级那一节照desc()
    {
        var growth = CombatConfig.Parse(Shipped().ToJsonString()).Growth;

        Assert.Equal(
            (30, 2, 5, 999),
            (growth.MaxLevel, growth.AttributePointsPerLevel, growth.CombatTalentPointEveryLevels, growth.AttributeMax));
    }

    [Theory]
    [InlineData("hit")]
    [InlineData("damage")]
    [InlineData("allySkills")]
    [InlineData("protagonistSkills")]
    [InlineData("ai")]
    [InlineData("statuses")]
    [InlineData("growth")]
    public void 缺命中伤害我方必备的技能或AI的线那一节载入被拒并点名(string section)
    {
        var json = Shipped();
        json.Remove(section);

        var error = Record.Exception(() => CombatConfig.Parse(json.ToJsonString()));

        Assert.NotNull(error);
        Assert.Contains(section, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("hit", "minChance")]
    [InlineData("hit", "maxChance")]
    [InlineData("hit", "dodgeByDistance")]
    [InlineData("damage", "defenseK")]
    [InlineData("damage", "blockReduction")]
    [InlineData("allySkills", "defend")]
    [InlineData("allySkills", "markTarget")]
    [InlineData("allySkills", "condenseBarrier")]
    [InlineData("allySkills", "emergencyTreatment")]
    [InlineData("protagonistSkills", "command")]
    [InlineData("ai", "lowHpRatio")]
    [InlineData("statuses", "stackRatio")]
    [InlineData("statuses", "maxLayers")]
    [InlineData("statuses", "paralysisChance")]
    [InlineData("growth", "maxLevel")]
    [InlineData("growth", "experienceToNext")]
    [InlineData("growth", "attributePointsPerLevel")]
    [InlineData("growth", "combatTalentPointEveryLevels")]
    [InlineData("growth", "attributeMax")]
    [InlineData("growth", "killExperienceByLevelsAbove")]
    [InlineData("growth", "stayHomeShare")]
    public void 缺任一格载入被拒并点名那一格(string section, string key)
    {
        var json = Shipped();
        json[section]!.AsObject().Remove(key);

        var error = Record.Exception(() => CombatConfig.Parse(json.ToJsonString()));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("hit", "minChance", "1.2")]
    [InlineData("hit", "maxChance", "-0.1")]
    [InlineData("hit", "minChance", "0.96")]   // 比最高的还高
    [InlineData("hit", "dodgeByDistance", "[]")]
    [InlineData("hit", "dodgeByDistance", "[-0.5]")]
    [InlineData("damage", "defenseK", "0")]
    [InlineData("damage", "blockReduction", "1.5")]
    [InlineData("damage", "blockReduction", "-0.1")]
    [InlineData("allySkills", "defend", "\" \"")]
    [InlineData("allySkills", "markTarget", "\"\"")]
    [InlineData("allySkills", "condenseBarrier", "\"\"")]
    [InlineData("allySkills", "emergencyTreatment", "\" \"")]
    [InlineData("protagonistSkills", "command", "\"\"")]
    [InlineData("ai", "lowHpRatio", "-0.1")]
    [InlineData("ai", "lowHpRatio", "1.5")]
    [InlineData("statuses", "stackRatio", "0")]
    [InlineData("statuses", "stackRatio", "1.1")]
    [InlineData("statuses", "maxLayers", "{ \"marked\": 0 }")]
    [InlineData("statuses", "paralysisChance", "-0.1")]
    [InlineData("statuses", "paralysisChance", "1.5")]
    [InlineData("growth", "maxLevel", "1")]
    [InlineData("growth", "maxLevel", "29")]   // 经验表还是 29 个数，对不上
    [InlineData("growth", "experienceToNext", "[100, 150]")]
    [InlineData("growth", "experienceToNext", "null")]
    [InlineData("growth", "attributePointsPerLevel", "-1")]
    [InlineData("growth", "combatTalentPointEveryLevels", "0")]
    [InlineData("growth", "attributeMax", "0")]
    [InlineData("growth", "killExperienceByLevelsAbove", "[]")]
    [InlineData("growth", "killExperienceByLevelsAbove", "[1, 1.2]")]
    [InlineData("growth", "killExperienceByLevelsAbove", "[0.5, 0.8]")]   // 高得越多反而拿得越多
    [InlineData("growth", "stayHomeShare", "-0.1")]
    [InlineData("growth", "stayHomeShare", "1.5")]
    public void 写得不对的一格载入被拒(string section, string key, string value)
    {
        var json = Shipped();
        json[section]![key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => CombatConfig.Parse(json.ToJsonString())));
    }

    [Fact]
    public void 闪避的距离倍率随距离降了载入被拒_报错写明哪一格()
    {
        var json = Shipped();
        json["hit"]!["dodgeByDistance"] = JsonNode.Parse("[0.5, 0.8, 0.7]");

        var error = Record.Exception(() => CombatConfig.Parse(json.ToJsonString()));

        Assert.NotNull(error);
        Assert.Contains("只升不降，隔 3 格的 0.7 比隔 2 格的 0.8 小", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 0.5)]
    [InlineData(2, 0.75)]
    [InlineData(3, 1.0)]
    [InlineData(40, 1.0)]
    public void 闪避的距离倍率按隔几格取_比那一串还远的取最后一个(int distance, double expected)
    {
        Assert.Equal(expected, TestBattles.Hit.DodgeMultiplierAt(distance));
    }

    [Fact]
    public void 隔0格取闪避的距离倍率当场报错()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestBattles.Hit.DodgeMultiplierAt(0));
    }

    /// <summary>工程里那一份战斗配置。只读不写。</summary>
    private static JsonObject Shipped() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "combat.json")))!.AsObject();
}
