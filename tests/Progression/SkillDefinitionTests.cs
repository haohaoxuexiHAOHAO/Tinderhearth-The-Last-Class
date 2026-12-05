using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>技能定义：一个技能一份，缺一格、几格对不上都在载入时被拒。</summary>
public class SkillDefinitionTests
{
    [Fact]
    public void 读得出造成伤害的技能()
    {
        var skill = SkillDefinition.Parse(Attack().ToJsonString(), "测试");

        Assert.Equal("basic_attack", skill.Id);
        Assert.True(skill.TakesTurn);
        Assert.Equal(SkillTarget.Enemy, skill.Target);
        Assert.Equal(1, skill.Range);
        Assert.Equal(1, skill.Cooldown);
        var damage = Assert.IsType<SkillDamage>(skill.Damage);
        Assert.Equal((DamageKind.Physical, 5.0, 0), (damage.Kind, damage.Base, damage.Penetration));
        var term = Assert.Single(damage.Terms);
        Assert.Equal((AttributeKind.Strength, AttributeOf.Caster, 0.6), (term.Attribute, term.Of, term.Coefficient));
        Assert.Null(skill.SelfStatusId);
        Assert.Equal("sword", skill.WeaponKind);
        Assert.True(skill.IsBasicAttack);
        Assert.Equal(("slash", null), (skill.NatureId, skill.SeriesId));
        Assert.Equal(["skill.basic_attack.name", "skill.basic_attack.description", "skill_nature.slash.name"], skill.TextKeys);
    }

    /// <summary>系与性质都是从数据读的标签：写一种新的不改代码，文本表里多它一行名字就行。</summary>
    [Fact]
    public void 性质与系从数据读_文本表里要有它们的名字()
    {
        var json = Attack();
        json["isBasicAttack"] = false;
        json["natureId"] = "shock";
        json["seriesId"] = "lightning";

        var skill = SkillDefinition.Parse(json.ToJsonString(), "测试");

        Assert.Equal(("shock", "lightning"), (skill.NatureId, skill.SeriesId));
        Assert.Contains("skill_nature.shock.name", skill.TextKeys);
        Assert.Contains("skill_series.lightning.name", skill.TextKeys);
    }

    [Theory]
    [InlineData("damage", "null", "伤害不得为 null")]
    [InlineData("target", "\"Self\"", "对谁放写 Enemy")]
    [InlineData("natureId", "null", "普通攻击要写性质")]
    public void 普通攻击要打对面的一个人而且有性质_不然载入被拒(string key, string value, string expected)
    {
        var json = Attack();
        json[key] = JsonNode.Parse(value);
        if (key == "target")
        {
            json["range"] = 0;
        }

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("natureId", "斩击")]
    [InlineData("seriesId", "fire-1")]
    public void 标签的标识写法不对载入被拒(string key, string value)
    {
        var json = Attack();
        json[key] = value;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains($"「{value}」只许字母、数字与下划线", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 读得出对自己施放的技能_伤害写null()
    {
        var skill = SkillDefinition.Parse(Defend().ToJsonString(), "测试");

        Assert.Equal(SkillTarget.Self, skill.Target);
        Assert.Equal(0, skill.Range);
        Assert.Null(skill.Damage);
        Assert.Equal("block", skill.SelfStatusId);
        Assert.Null(skill.WeaponKind);
    }

    /// <summary>施放者力量 8、被命中的人力量 3，式子「5 + 力量 × 60%」照三种取法各代一次。</summary>
    [Theory]
    [InlineData("Caster", 9.8)]               // 5 + 8 × 60%
    [InlineData("Target", 6.8)]               // 5 + 3 × 60%
    [InlineData("CasterMinusTarget", 8.0)]    // 5 + (8 − 3) × 60%
    public void 式子代得进施放者与被命中的人的属性(string of, double expected)
    {
        var json = Attack();
        json["damage"]!["terms"]![0]!["of"] = of;
        var skill = SkillDefinition.Parse(json.ToJsonString(), "测试");

        var amount = skill.Damage!.Amount(Attributes(strength: 8), Attributes(strength: 3));

        Assert.Equal(expected, amount, precision: 10);
    }

    /// <summary>写 null 是合法值的那几格也一样：没写这个键与写了 null 是两回事。</summary>
    [Theory]
    [InlineData("id")]
    [InlineData("nameKey")]
    [InlineData("descriptionKey")]
    [InlineData("isBasicAttack")]
    [InlineData("natureId")]
    [InlineData("seriesId")]
    [InlineData("takesTurn")]
    [InlineData("target")]
    [InlineData("range")]
    [InlineData("cooldown")]
    [InlineData("damage")]
    [InlineData("selfStatusId")]
    [InlineData("weaponKind")]
    public void 缺任一格载入被拒并点名那一格(string key)
    {
        var json = Defend();
        json.Remove(key);

        var error = Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("kind")]
    [InlineData("base")]
    [InlineData("terms")]
    [InlineData("penetration")]
    public void 伤害那一格缺任一格载入被拒并点名那一格(string key)
    {
        var json = Attack();
        json["damage"]!.AsObject().Remove(key);

        var error = Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("attribute")]
    [InlineData("of")]
    [InlineData("coefficient")]
    public void 式子那一项缺任一格载入被拒并点名那一格(string key)
    {
        var json = Attack();
        json["damage"]!["terms"]![0]!.AsObject().Remove(key);

        var error = Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("cooldown", "0")]
    [InlineData("range", "-1")]
    [InlineData("nameKey", "\"普通攻击\"")]
    [InlineData("weaponKind", "\"\"")]
    [InlineData("target", "\"Ally\"")]
    public void 写得不对的一格载入被拒(string key, string value)
    {
        var json = Attack();
        json[key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试")));
    }

    [Theory]
    [InlineData("base", "-1")]
    [InlineData("penetration", "-1")]
    [InlineData("kind", "\"Fire\"")]
    [InlineData("terms", "null")]
    [InlineData("terms", "[null]")]
    public void 伤害那一格写得不对载入被拒(string key, string value)
    {
        var json = Attack();
        json["damage"]![key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试")));
    }

    /// <summary>从内容目录读的时候，报错里写着是哪一份文件，以及那一份里的哪一项。</summary>
    [Theory]
    [InlineData("attribute", "Power", "terms[0].attribute")]
    [InlineData("of", "Everyone", "terms[0].of")]
    public void 式子里认不出的属性或取法载入被拒_报错点名那个技能与那一项(string key, string value, string where)
    {
        var json = Attack();
        json["damage"]!["terms"]![0]![key] = value;
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", new() { ["skills/sword_attack.json"] = json.ToJsonString() }));

        var error = Assert.Throws<InvalidDataException>(() => catalog.ResolveById(
            SkillDefinition.ContentDirectory, e => SkillDefinition.Parse(e.Text, e.RelativePath), s => s.Id));

        Assert.Contains("skills/sword_attack.json", error.Message, StringComparison.Ordinal);
        Assert.Contains(where, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 伤害的式子是空的被拒()
    {
        var json = Attack();
        json["damage"]!["base"] = 0;
        json["damage"]!["terms"] = new JsonArray();

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("伤害的式子是空的", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PhysicalPenetrating")]
    [InlineData("MagicPenetrating")]
    [InlineData("True")]
    public void 不算防御的伤害写了穿透被拒(string kind)
    {
        var json = Attack();
        json["damage"]!["kind"] = kind;
        json["damage"]!["penetration"] = 5;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("穿透写 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 对自己施放的技能距离不是0也写了伤害被拒_几处对不上一次全报()
    {
        var json = Defend();
        json["range"] = 2;
        json["damage"] = Attack()["damage"]!.DeepClone();

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("施放距离写 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("对自己施放的技能不造成伤害", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 指向对面的技能施放距离为0被拒()
    {
        var json = Attack();
        json["range"] = 0;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("施放距离至少 1", error.Message, StringComparison.Ordinal);
    }

    private static CharacterAttributes Attributes(int strength) =>
        new() { Strength = strength, Agility = 0, Constitution = 0, Intellect = 0 };

    private static JsonObject Attack() => JsonNode.Parse("""
        {
          "id": "basic_attack",
          "nameKey": "skill.basic_attack.name",
          "descriptionKey": "skill.basic_attack.description",
          "isBasicAttack": true,
          "natureId": "slash",
          "seriesId": null,
          "takesTurn": true,
          "target": "Enemy",
          "range": 1,
          "cooldown": 1,
          "damage": {
            "kind": "Physical",
            "base": 5,
            "terms": [{ "attribute": "Strength", "of": "Caster", "coefficient": 0.6 }],
            "penetration": 0
          },
          "selfStatusId": null,
          "weaponKind": "sword"
        }
        """)!.AsObject();

    private static JsonObject Defend() => JsonNode.Parse("""
        {
          "id": "defend",
          "nameKey": "skill.defend.name",
          "descriptionKey": "skill.defend.description",
          "isBasicAttack": false,
          "natureId": null,
          "seriesId": null,
          "takesTurn": true,
          "target": "Self",
          "range": 0,
          "cooldown": 1,
          "damage": null,
          "selfStatusId": "block",
          "weaponKind": null
        }
        """)!.AsObject();
}
