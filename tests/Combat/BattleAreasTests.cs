using Tinderhearth.Rules.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>战斗区域那张表：工程里那一份与委托模板对得上；模板指了不在册的区域、两块区域同一个场景、场景写法不对都被拒。</summary>
public class BattleAreasTests
{
    private static BattleAreaDefinition Area(string id, string scene) => new() { Id = id, Scene = scene };

    // 写的都是工程里真有的场景：代码仓 tools/check_names.py 把每一处 res:// 字面量都与磁盘上的文件比，测试里的也比。
    private static Dictionary<string, BattleAreaDefinition> ForTestTemplates() => new()
    {
        ["area_free"] = Area("area_free", "res://scenes/base/base.tscn"),
        ["area_hard_a"] = Area("area_hard_a", "res://scenes/battle/battle.tscn"),
        ["area_hard_b"] = Area("area_hard_b", "res://scenes/city/old_town.tscn"),
    };

    [Fact]
    public void 工程里那一份读得进来_每一份委托模板指的区域都在册()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", BattleAreaDefinition.ContentDirectory, "placeholder_area.json");
        var area = BattleAreaDefinition.Parse(File.ReadAllText(path), path);

        var areas = BattleAreas.Build(new Dictionary<string, BattleAreaDefinition> { [area.Id] = area }, ShippedCommissions.Content());

        Assert.All(ShippedCommissions.Content().Templates.Values, t => Assert.Same(area, areas.AreaOf(t.BattleAreaId)));
    }

    [Fact]
    public void 模板指的区域不在册被拒并点名()
    {
        var areas = ForTestTemplates();
        areas.Remove("area_hard_b");

        var e = Assert.Throws<InvalidDataException>(() => BattleAreas.Build(areas, TestCommissions.Content));

        Assert.Contains("「area_hard_b」", e.Message);
    }

    [Fact]
    public void 两块区域用同一个场景被拒()
    {
        var areas = ForTestTemplates();
        areas["area_hard_b"] = Area("area_hard_b", "res://scenes/base/base.tscn");

        var e = Assert.Throws<InvalidDataException>(() => BattleAreas.Build(areas, TestCommissions.Content));

        Assert.Contains("同一个场景", e.Message);
    }

    /// <summary>不带 res:// 的，与不是场景文件的（拿工程里真有的一份配置当反例）。</summary>
    [Theory]
    [InlineData("scenes/battle/battle.tscn")]
    [InlineData("res://data/config/maps.json")]
    public void 场景写法不对被拒(string scene)
    {
        Assert.Throws<ArgumentException>(() => Area("x", scene));
    }

    [Fact]
    public void 不在册的区域取不到()
    {
        var areas = BattleAreas.Build(ForTestTemplates(), TestCommissions.Content);

        Assert.Throws<InvalidOperationException>(() => areas.AreaOf("nowhere"));
    }
}
