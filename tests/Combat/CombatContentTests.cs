using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>讨伐要读的那几样内容：角色会的技能要在册、普通攻击恰好一个、人人都会的不写在角色上，工程里那一份读得通。</summary>
public class CombatContentTests
{
    /// <summary>
    /// 六个兵器攻击照工作区根 desc/技能.md 的「基础技能」：性质、距离、冷却、范围与打几下，都不耗 MP。剑打面前三格，匕首连刺三下，
    /// 斧无视一部分物理防御（比例是起步值，这里只核写了一个），别的打一个人一下、不无视防御。
    /// </summary>
    [Theory]
    [InlineData("sword_attack", "slash", 1, SkillArea.Arc, 1, false)]
    [InlineData("axe_chop", "slash", 1, SkillArea.Single, 1, true)]
    [InlineData("spear_thrust", "pierce", 2, SkillArea.Single, 1, false)]
    [InlineData("hammer_strike", "blunt", 1, SkillArea.Single, 1, false)]
    [InlineData("dagger_stab", "pierce", 1, SkillArea.Single, 3, false)]
    [InlineData("bow_shot", "pierce", 4, SkillArea.Single, 1, false)]
    public void 工程里的兵器攻击照desc_都是普通攻击(string id, string nature, int range, SkillArea area, int hits, bool ignoresDefense)
    {
        var skill = ShippedContent().Skills[id];

        Assert.True(skill.IsBasicAttack);
        Assert.Equal((nature, range, 1), (skill.NatureId, skill.Range, skill.Cooldown));
        Assert.Equal((SkillTarget.Enemy, true, null), (skill.Target, skill.TakesTurn, skill.SeriesId));
        Assert.Equal(DamageKind.Physical, skill.Damage!.Kind);
        Assert.Equal((area, hits, 0), (skill.Area, skill.Damage.Hits, skill.Damage.Penetration));
        Assert.Equal(ignoresDefense, skill.Damage.DefenseIgnored > 0);
        Assert.Equal(0, skill.MpCost);
    }

    /// <summary>准备页上能挑的是工程里每一个普通攻击，照 desc 那张表的先后：剑、斧、矛、锤、匕首、弓；防御不在里面。</summary>
    [Fact]
    public void 能挑的兵器攻击是工程里每一个普通攻击_照desc那张表的先后()
    {
        Assert.Equal(
            ["sword_attack", "axe_chop", "spear_thrust", "hammer_strike", "dagger_stab", "bow_shot"],
            ShippedContent().BasicAttacks.Select(s => s.Id));
    }

    /// <summary>新加的兵器写的排第几跟别的一样：照标识排，不用知道别的写了几。</summary>
    [Fact]
    public void 排第几一样的兵器攻击照标识排()
    {
        var files = ShippedFiles();
        files["skills/axe_twin.json"] = files["skills/axe_chop.json"]
            .Replace("\"axe_chop\"", "\"axe_twin\"", StringComparison.Ordinal)
            .Replace("skill.axe_chop.", "skill.axe_twin.", StringComparison.Ordinal);

        var ids = Load(files).BasicAttacks.Select(s => s.Id).ToList();

        Assert.Equal(ids.IndexOf("axe_chop") + 1, ids.IndexOf("axe_twin"));
        Assert.Equal(1, ids.IndexOf("axe_chop"));
    }

    [Fact]
    public void 工程里那一份读得通_每个角色的面板都算得出_防御人人都会()
    {
        var content = ShippedContent();

        Assert.Contains("jin", content.Characters.Keys);
        Assert.Equal(CombatWisdom.Unpredictable, content.Characters["jin"].CombatWisdom);
        Assert.All(content.Characters.Values, c => Assert.True(content.PanelOf(c).HpMax > 0, $"{c.Id} 的 HP 上限不为正"));
        Assert.Equal("defend", content.Defend.Id);
        Assert.False(content.Defend.IsBasicAttack);
        Assert.Equal((1, true, 0), (content.Defend.Cooldown, content.Defend.TakesTurn, content.Defend.MpCost));
    }

    /// <summary>
    /// 标记目标照工作区根 desc/技能.md 的「基础技能」：人人都会，花 5 MP、冷却 3、距离 5 格、对方一人，不打人，给他挂「标记」。
    /// 几层、几回合、每层降多少是起步值，这里只核写了。
    /// </summary>
    [Fact]
    public void 工程里的标记目标照desc_人人都会()
    {
        var content = ShippedContent();
        var mark = content.MarkTarget;

        Assert.Equal("mark_target", mark.Id);
        Assert.Equal((5, 3, 5), (mark.MpCost, mark.Cooldown, mark.Range));
        Assert.Equal((SkillTarget.Enemy, SkillArea.Single, true, false), (mark.Target, mark.Area, mark.TakesTurn, mark.IsBasicAttack));
        Assert.Null(mark.Damage);
        var applied = Assert.IsType<StatusApplication>(mark.TargetStatus);
        Assert.Equal(CombatStatusIds.Marked, applied.StatusId);
        Assert.True(applied is { Layers: >= 1, Turns: >= 1, PerLayer: > 0 });
        Assert.Equal(["defend", "mark_target"], content.Config.CommonSkills.All);
    }

    [Fact]
    public void 给对方挂的状态认不得_或者给自己挂的是按层数算的_载入被拒()
    {
        var files = ShippedFiles();
        files["skills/mark_target.json"] = files["skills/mark_target.json"]
            .Replace("\"statusId\": \"marked\"", "\"statusId\": \"block\"", StringComparison.Ordinal);
        files["skills/defend.json"] = files["skills/defend.json"]
            .Replace("\"selfStatusId\": \"block\"", "\"selfStatusId\": \"marked\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("技能 mark_target 给对方挂的状态「block」讨伐时认不得，现在只认 marked", error.Message, StringComparison.Ordinal);
        Assert.Contains("技能 defend 给自己挂的状态「marked」讨伐时认不得，现在只认 block", error.Message, StringComparison.Ordinal);
    }

    /// <summary>按层数算的状态每个都要写最多叠几层，写了认不得的也被拒：两处一次全报。</summary>
    [Fact]
    public void 最多叠几层没写全或者写了认不得的_载入被拒()
    {
        var files = ShippedFiles();
        files[CombatConfig.ContentPath] = files[CombatConfig.ContentPath]
            .Replace("\"maxLayers\": { \"marked\": 999 }", "\"maxLayers\": { \"chill\": 10 }", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("statuses.maxLayers 没写「marked」最多叠几层", error.Message, StringComparison.Ordinal);
        Assert.Contains("statuses.maxLayers 写了讨伐认不得的「chill」", error.Message, StringComparison.Ordinal);
    }

    /// <summary>防御不耗 MP（工作区根 desc/技能.md 的「基础技能」）：哪一个是防御只有战斗配置知道，所以由载入讨伐那份内容时判。</summary>
    [Fact]
    public void 人人都会的防御写了MP消耗_载入被拒()
    {
        var files = ShippedFiles();
        files["skills/defend.json"] = files["skills/defend.json"].Replace("\"mpCost\": 0", "\"mpCost\": 3", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("人人都会的防御「defend」写了 3 点 MP", error.Message, StringComparison.Ordinal);
    }

    /// <summary>占位的那几个人各写一个兵器攻击（需求文档「技术考虑」）：烬剑、学生弓、两名敌人一锤一匕首。</summary>
    [Theory]
    [InlineData("jin", "sword_attack")]
    [InlineData("xuesheng", "bow_shot")]
    [InlineData("diren1", "hammer_strike")]
    [InlineData("diren2", "dagger_stab")]
    public void 工程里的占位角色各写一个兵器攻击(string character, string weapon)
    {
        var content = ShippedContent();

        Assert.Equal(weapon, content.BasicAttackOf(content.Characters[character]).Id);
        Assert.Empty(content.OtherSkillsOf(content.Characters[character]));
    }

    [Fact]
    public void 工程里讨伐要的字文本表里都有()
    {
        var textPath = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(textPath), textPath));

        Assert.Empty(text.MissingKeys(ShippedContent().TextKeys));
    }

    [Fact]
    public void 新写一份兵器攻击数据载入成功_不改代码()
    {
        var files = ShippedFiles();
        files["skills/whip_lash.json"] = files["skills/sword_attack.json"]
            .Replace("\"sword_attack\"", "\"whip_lash\"", StringComparison.Ordinal)
            .Replace("skill.sword_attack.", "skill.whip_lash.", StringComparison.Ordinal)
            .Replace("\"sword\"", "\"whip\"", StringComparison.Ordinal);
        files["characters/c.json"] = Character("ccc", "\"whip_lash\"");

        var content = Load(files);

        Assert.Equal("whip_lash", content.BasicAttackOf(content.Characters["ccc"]).Id);
        Assert.Equal("whip", content.Skills["whip_lash"].WeaponKind);
    }

    [Fact]
    public void 角色会的技能不在册被拒_几处一次全报()
    {
        var files = ShippedFiles();
        files["characters/a.json"] = Character("aaa", "\"no_such_attack\"");
        files["characters/b.json"] = Character("bbb", "\"sword_attack\", \"no_such_skill\"");

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 会的技能「no_such_attack」不在 skills/ 里", error.Message, StringComparison.Ordinal);
        Assert.Contains("角色 bbb 会的技能「no_such_skill」不在 skills/ 里", error.Message, StringComparison.Ordinal);
    }

    /// <summary>角色定义上那一格本该是兵器攻击，写成了一个不是普通攻击的技能：一个普通攻击都没有，载入被拒。</summary>
    [Fact]
    public void 角色定义写的兵器攻击不是普通攻击_载入被拒()
    {
        var files = ShippedFiles();
        files["skills/focus.json"] = files["skills/defend.json"].Replace("\"id\": \"defend\"", "\"id\": \"focus\"", StringComparison.Ordinal);
        files["characters/a.json"] = Character("aaa", "\"focus\"");

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 会的技能里没有普通攻击", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 写了两个普通攻击被拒()
    {
        var files = ShippedFiles();
        files["characters/a.json"] = Character("aaa", "\"sword_attack\", \"bow_shot\"");

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 会的技能里有 2 个普通攻击（sword_attack、bow_shot）", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 角色定义写了人人都会的或者写了两遍被拒()
    {
        var files = ShippedFiles();
        files["characters/a.json"] = Character("aaa", "\"sword_attack\", \"defend\"");
        files["characters/b.json"] = Character("bbb", "\"sword_attack\", \"sword_attack\"");

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 写了人人都会的「defend」", error.Message, StringComparison.Ordinal);
        Assert.Contains("角色 bbb 会的技能里「sword_attack」写了 2 遍", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("no_such_defend", "人人都会的技能「no_such_defend」不在 skills/ 里")]
    [InlineData("sword_attack", "人人都会的技能「sword_attack」是普通攻击")]
    public void 人人都会的技能不在册或者是普通攻击_载入被拒(string defend, string expected)
    {
        var files = ShippedFiles();
        files[CombatConfig.ContentPath] = files[CombatConfig.ContentPath]
            .Replace("\"defend\": \"defend\"", $"\"defend\": \"{defend}\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 技能给自己挂的状态讨伐时认不得_载入被拒并点名()
    {
        var files = ShippedFiles();
        files["skills/rage.json"] = files["skills/defend.json"]
            .Replace("\"id\": \"defend\"", "\"id\": \"rage\"", StringComparison.Ordinal)
            .Replace("\"block\"", "\"fury\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("技能 rage 给自己挂的状态「fury」讨伐时认不得", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 读不出来的那一份在报错里点名()
    {
        var files = ShippedFiles();
        files["characters/broken.json"] = TestCharacters.Json("broken", "character.broken.name")
            .Replace("\"actionPoints\": 5, ", "", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("characters/broken.json", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 缺战斗那一份配置当场报错()
    {
        var files = ShippedFiles();
        files.Remove(CombatConfig.ContentPath);

        var error = Assert.Throws<FileNotFoundException>(() => Load(files));

        Assert.Contains(CombatConfig.ContentPath, error.Message, StringComparison.Ordinal);
    }

    /// <summary>一份写全了的角色定义，会的技能照给的那几项（已经是 JSON 里的写法，带引号）。</summary>
    private static string Character(string id, string skillIdsJson) =>
        TestCharacters.Json(id, $"character.{id}.name")
            .Replace("\"skillIds\": [\"basic_attack\"]", $"\"skillIds\": [{skillIdsJson}]", StringComparison.Ordinal);

    private static CombatContent Load(Dictionary<string, string> files)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files));
        return CombatContent.Load(catalog);
    }

    private static CombatContent ShippedContent() => ShippedCombat.Content();

    private static Dictionary<string, string> ShippedFiles() => ShippedCombat.Files();
}
