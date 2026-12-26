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
        Assert.Equal(1, skill.BasicAttackOrder);
        Assert.Equal(0, skill.MpCost);
        Assert.Equal(SkillArea.Single, skill.Area);
        Assert.Equal((0.0, 1), (damage.DefenseIgnored, damage.Hits));
        Assert.Equal(("slash", null), (skill.NatureId, skill.SeriesId));
        Assert.Equal(
            ["skill.basic_attack.name", "skill.basic_attack.description", "skill_nature.slash.name", "weapon_kind.sword.name"],
            skill.TextKeys);
    }

    /// <summary>范围、打几下与无视多少防御都从数据读：剑那一种范围、匕首连刺三下、斧无视一部分防御，各写一个数就是。</summary>
    [Fact]
    public void 读得出范围_打几下与无视多少防御()
    {
        var json = Attack();
        json["area"] = "Arc";
        json["damage"]!["hits"] = 3;
        json["damage"]!["defenseIgnored"] = 0.3;

        var skill = SkillDefinition.Parse(json.ToJsonString(), "测试");

        Assert.Equal(SkillArea.Arc, skill.Area);
        Assert.Equal((0.3, 3), (skill.Damage!.DefenseIgnored, skill.Damage.Hits));
    }

    /// <summary>MP 消耗从数据读：不是普通攻击的技能写多少就是多少；普通攻击不耗 MP（工作区根 desc/技能.md 的「基础技能」），写了被拒。</summary>
    [Fact]
    public void MP消耗从数据读_普通攻击写了MP被拒()
    {
        var spell = Attack();
        spell["isBasicAttack"] = false;
        spell["basicAttackOrder"] = null;
        spell["mpCost"] = 5;
        var costly = Attack();
        costly["mpCost"] = 5;

        var skill = SkillDefinition.Parse(spell.ToJsonString(), "测试");
        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(costly.ToJsonString(), "测试"));

        Assert.Equal(5, skill.MpCost);
        Assert.Contains("普通攻击不耗 MP，mpCost 写 0，实际 5", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 读得出给对方挂的状态_几层几回合与每层的数()
    {
        var skill = SkillDefinition.Parse(Marking().ToJsonString(), "测试");

        var applied = Assert.IsType<StatusApplication>(skill.TargetStatus);
        Assert.Equal(("marked", 2, 3, 0.1), (applied.StatusId, applied.Layers, applied.Turns, applied.PerLayer));
        Assert.Null(skill.Damage);
    }

    /// <summary>挂状态那一格缺一格、写得不对：几层、几回合至少 1，每层的数要为正，标识不得为空。</summary>
    [Theory]
    [InlineData("statusId", "\"\"")]
    [InlineData("layers", "0")]
    [InlineData("turns", "0")]
    [InlineData("perLayer", "0")]
    [InlineData("perLayer", "-0.1")]
    public void 挂状态那一格写得不对载入被拒(string key, string value)
    {
        var json = Marking();
        json["targetStatus"]![key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试")));
    }

    [Theory]
    [InlineData("statusId")]
    [InlineData("layers")]
    [InlineData("turns")]
    [InlineData("perLayer")]
    public void 挂状态那一格缺任一格载入被拒并点名那一格(string key)
    {
        var json = Marking();
        json["targetStatus"]!.AsObject().Remove(key);

        var error = Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 挂状态的技能对的是对方、现在不许同时打人；指向对方的技能什么都不做也不行。三种各一句。
    /// </summary>
    [Fact]
    public void 给对方挂状态的技能几格对不上被拒()
    {
        var hurting = Marking();
        hurting["damage"] = Attack()["damage"]!.DeepClone();
        var onSelf = Marking();
        onSelf["target"] = "Self";
        onSelf["range"] = 0;
        var idle = Marking();
        idle["targetStatus"] = null;

        string Error(JsonObject json) =>
            Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试")).Message;

        Assert.Contains("给对方挂状态的技能现在不许同时造成伤害", Error(hurting), StringComparison.Ordinal);
        Assert.Contains("给对方挂状态的技能，对谁放写 Enemy", Error(onSelf), StringComparison.Ordinal);
        Assert.Contains("要么造成伤害，要么给他挂一个状态", Error(idle), StringComparison.Ordinal);
    }

    [Fact]
    public void 兵器攻击没写排第几被拒_不是兵器攻击写了也被拒()
    {
        var unordered = Attack();
        unordered["basicAttackOrder"] = null;
        var ordered = Defend();
        ordered["basicAttackOrder"] = 3;

        var missing = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(unordered.ToJsonString(), "测试"));
        var extra = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(ordered.ToJsonString(), "测试"));

        Assert.Contains("兵器攻击要写 basicAttackOrder", missing.Message, StringComparison.Ordinal);
        Assert.Contains("只有兵器攻击写 basicAttackOrder", extra.Message, StringComparison.Ordinal);
    }

    /// <summary>剑那一种范围只点身边那一圈里的人：施放距离不是 1、对自己放、不造成伤害，都对不上。</summary>
    [Theory]
    [InlineData("range", "2")]
    [InlineData("damage", "null")]
    public void 剑那一种范围要对挨着的对方造成伤害_不然载入被拒(string key, string value)
    {
        var json = Attack();
        json["isBasicAttack"] = false;
        json["basicAttackOrder"] = null;
        json["area"] = "Arc";
        json[key] = JsonNode.Parse(value);

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("范围 Arc 打施放者身边那一圈里的三格", error.Message, StringComparison.Ordinal);
    }

    /// <summary>系与性质都是从数据读的标签：写一种新的不改代码，文本表里多它一行名字就行。</summary>
    [Fact]
    public void 性质与系从数据读_文本表里要有它们的名字()
    {
        var json = Attack();
        json["isBasicAttack"] = false;
        json["basicAttackOrder"] = null;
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
    [InlineData("weaponKind", "null", "兵器攻击要写 weaponKind")]
    public void 普通攻击要打对面的一个人_有性质也有兵器_不然载入被拒(string key, string value, string expected)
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
    [InlineData("weaponKind", "long sword")]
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
    [InlineData("basicAttackOrder")]
    [InlineData("natureId")]
    [InlineData("seriesId")]
    [InlineData("takesTurn")]
    [InlineData("target")]
    [InlineData("range")]
    [InlineData("area")]
    [InlineData("cooldown")]
    [InlineData("mpCost")]
    [InlineData("damage")]
    [InlineData("heal")]
    [InlineData("barrier")]
    [InlineData("selfStatusId")]
    [InlineData("targetStatus")]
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
    [InlineData("defenseIgnored")]
    [InlineData("penetration")]
    [InlineData("hits")]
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
    [InlineData("basicAttackOrder", "0")]
    [InlineData("area", "\"Circle\"")]
    [InlineData("mpCost", "-1")]
    public void 写得不对的一格载入被拒(string key, string value)
    {
        var json = Attack();
        json[key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试")));
    }

    [Theory]
    [InlineData("base", "-1")]
    [InlineData("penetration", "-1")]
    [InlineData("hits", "0")]
    [InlineData("defenseIgnored", "-0.1")]
    [InlineData("defenseIgnored", "1.5")]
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
    public void 不算防御的伤害写了穿透或无视防御被拒(string kind)
    {
        var json = Attack();
        json["damage"]!["kind"] = kind;
        json["damage"]!["penetration"] = 5;
        json["damage"]!["defenseIgnored"] = 0.3;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("穿透写 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("无视防御的比例写 0", error.Message, StringComparison.Ordinal);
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

    [Fact]
    public void 读得出对自己或友方一人放的治疗与屏障()
    {
        var heal = SkillDefinition.Parse(Healing().ToJsonString(), "测试");
        var shield = SkillDefinition.Parse(Shielding().ToJsonString(), "测试");

        Assert.Equal((SkillTarget.Ally, 3), (heal.Target, heal.Range));
        Assert.Equal((0.25, 0.1), (heal.Heal!.HpRatio, heal.Heal.MpRatio));
        Assert.Null(heal.Barrier);
        Assert.Null(shield.Heal);
        var caster = new CharacterAttributes { Strength = 1, Agility = 1, Constitution = 5, Intellect = 1 };
        Assert.Equal(4 + (5 * 9), shield.Barrier!.Amount(caster), precision: 10);
    }

    /// <summary>对自己或友方一人放的技能：施放距离至少 1（只对自己放的写 Self），不打人，要么治疗要么挂屏障。几处一次全报。</summary>
    [Fact]
    public void 对自己或友方一人放的技能距离为0也写了伤害被拒_几处对不上一次全报()
    {
        var json = Healing();
        json["range"] = 0;
        json["damage"] = Attack()["damage"]!.DeepClone();

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("施放距离至少 1：只对自己放的写 Self", error.Message, StringComparison.Ordinal);
        Assert.Contains("对自己或友方一人放的技能不造成伤害", error.Message, StringComparison.Ordinal);
    }

    /// <summary>指挥那种：对友方学生一人放，距离不限写 null，不打人、不治疗、不挂屏障也不挂状态。</summary>
    [Fact]
    public void 读得出对友方学生一人放_距离不限的技能()
    {
        var skill = SkillDefinition.Parse(Commanding().ToJsonString(), "测试");

        Assert.Equal((SkillTarget.Student, (int?)null, false), (skill.Target, skill.Range, skill.TakesTurn));
        Assert.Null(skill.Damage);
        Assert.Null(skill.Heal);
    }

    /// <summary>距离写 null 是不限，只有对自己放的不许：对自己放的写 0。</summary>
    [Fact]
    public void 对自己施放的技能距离写null被拒()
    {
        var json = Defend();
        json["range"] = null;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("施放距离写 0，实际 null", error.Message, StringComparison.Ordinal);
    }

    /// <summary>对友方学生一人放的：距离至少 1 或不限；伤害、治疗、屏障与状态都不写。几处一次全报。</summary>
    [Fact]
    public void 对友方学生一人放的技能距离为0也写了治疗被拒_几处对不上一次全报()
    {
        var json = Commanding();
        json["range"] = 0;
        json["heal"] = Healing()["heal"]!.DeepClone();

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("对友方学生一人放的技能，施放距离至少 1，不限的写 null", error.Message, StringComparison.Ordinal);
        Assert.Contains("对友方学生一人放的技能不造成伤害、不治疗", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 对自己或友方一人放的技能不治疗也不挂屏障被拒()
    {
        var json = Healing();
        json["heal"] = null;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains("要么治疗，要么挂「屏障」", error.Message, StringComparison.Ordinal);
    }

    /// <summary>治疗与屏障给自己或自己人：写在指向对面的技能上被拒；只对自己放的写得上。</summary>
    [Fact]
    public void 治疗与屏障写在指向对面的技能上被拒_对自己放的写得上()
    {
        var onEnemy = Marking();
        onEnemy["heal"] = Healing()["heal"]!.DeepClone();
        var onSelf = Shielding();
        onSelf["target"] = "Self";
        onSelf["range"] = 0;

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(onEnemy.ToJsonString(), "测试"));

        Assert.Contains("治疗与挂「屏障」的技能给自己或自己人", error.Message, StringComparison.Ordinal);
        Assert.Equal(SkillTarget.Self, SkillDefinition.Parse(onSelf.ToJsonString(), "测试").Target);
    }

    [Theory]
    [InlineData("""{ "hpRatio": 0, "mpRatio": 0 }""", null, "治疗的两样都是 0")]
    [InlineData(null, """{ "base": 0, "terms": [] }""", "屏障的式子是空的")]
    [InlineData(null, """{ "base": 0, "terms": [{ "attribute": "Constitution", "of": "Target", "coefficient": 9 }] }""", "屏障的式子只取施放者的属性")]
    public void 治疗两样都是0_屏障的式子是空的或者看目标的属性_载入被拒(string? heal, string? barrier, string expected)
    {
        var json = Healing();
        json["heal"] = heal is null ? null : JsonNode.Parse(heal);
        json["barrier"] = barrier is null ? null : JsonNode.Parse(barrier);

        var error = Assert.Throws<InvalidDataException>(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("heal", "hpRatio")]
    [InlineData("heal", "mpRatio")]
    [InlineData("barrier", "base")]
    [InlineData("barrier", "terms")]
    public void 治疗与屏障那一格缺任一格载入被拒并点名那一格(string field, string key)
    {
        var json = field == "heal" ? Healing() : Shielding();
        json[field]!.AsObject().Remove(key);

        var error = Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试"));

        Assert.NotNull(error);
        Assert.Contains(key, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("heal", "hpRatio", "-0.1")]
    [InlineData("heal", "mpRatio", "-1")]
    [InlineData("barrier", "base", "-1")]
    [InlineData("barrier", "terms", "[null]")]
    public void 治疗与屏障那一格写得不对载入被拒(string field, string key, string value)
    {
        var json = field == "heal" ? Healing() : Shielding();
        json[field]![key] = JsonNode.Parse(value);

        Assert.NotNull(Record.Exception(() => SkillDefinition.Parse(json.ToJsonString(), "测试")));
    }

    private static CharacterAttributes Attributes(int strength) =>
        new() { Strength = strength, Agility = 0, Constitution = 0, Intellect = 0 };

    private static JsonObject Attack() => JsonNode.Parse("""
        {
          "id": "basic_attack",
          "nameKey": "skill.basic_attack.name",
          "descriptionKey": "skill.basic_attack.description",
          "isBasicAttack": true,
          "basicAttackOrder": 1,
          "natureId": "slash",
          "seriesId": null,
          "takesTurn": true,
          "target": "Enemy",
          "range": 1,
          "area": "Single",
          "cooldown": 1,
          "mpCost": 0,
          "damage": {
            "kind": "Physical",
            "base": 5,
            "terms": [{ "attribute": "Strength", "of": "Caster", "coefficient": 0.6 }],
            "defenseIgnored": 0,
            "penetration": 0,
            "hits": 1
          },
          "heal": null,
          "barrier": null,
          "selfStatusId": null,
          "targetStatus": null,
          "weaponKind": "sword"
        }
        """)!.AsObject();

    private static JsonObject Defend() => JsonNode.Parse("""
        {
          "id": "defend",
          "nameKey": "skill.defend.name",
          "descriptionKey": "skill.defend.description",
          "isBasicAttack": false,
          "basicAttackOrder": null,
          "natureId": null,
          "seriesId": null,
          "takesTurn": true,
          "target": "Self",
          "range": 0,
          "area": "Single",
          "cooldown": 1,
          "mpCost": 0,
          "damage": null,
          "heal": null,
          "barrier": null,
          "selfStatusId": "block",
          "targetStatus": null,
          "weaponKind": null
        }
        """)!.AsObject();

    /// <summary>标记目标那种：不打人，给点的那个对方挂 2 层「标记」持续 3 回合，每层 0.1。</summary>
    private static JsonObject Marking()
    {
        var json = Attack();
        json["isBasicAttack"] = false;
        json["basicAttackOrder"] = null;
        json["natureId"] = null;
        json["damage"] = null;
        json["targetStatus"] = JsonNode.Parse("""{ "statusId": "marked", "layers": 2, "turns": 3, "perLayer": 0.1 }""");
        return json;
    }

    /// <summary>紧急治疗那种：对自己或 3 格以内的自己人放，不打人，回他 HP 上限的 25%、MP 上限的 10%。</summary>
    private static JsonObject Healing()
    {
        var json = Defend();
        json["target"] = "Ally";
        json["range"] = 3;
        json["cooldown"] = 3;
        json["mpCost"] = 20;
        json["selfStatusId"] = null;
        json["heal"] = JsonNode.Parse("""{ "hpRatio": 0.25, "mpRatio": 0.1 }""");
        return json;
    }

    /// <summary>凝聚屏障那种：同 <see cref="Healing"/>，换成给他挂能挡「4 + 体质 × 900%」点的屏障。</summary>
    private static JsonObject Shielding()
    {
        var json = Healing();
        json["heal"] = null;
        json["barrier"] = JsonNode.Parse("""{ "base": 4, "terms": [{ "attribute": "Constitution", "of": "Caster", "coefficient": 9 }] }""");
        return json;
    }

    /// <summary>指挥那种：不占回合，对友方学生一人放，距离不限，别的效果一样都没有。</summary>
    private static JsonObject Commanding()
    {
        var json = Defend();
        json["id"] = "command";
        json["nameKey"] = "skill.command.name";
        json["descriptionKey"] = "skill.command.description";
        json["takesTurn"] = false;
        json["target"] = "Student";
        json["range"] = null;
        json["selfStatusId"] = null;
        return json;
    }
}
