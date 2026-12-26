using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>讨伐要读的那几样内容：角色会的技能要在册、普通攻击恰好一个、我方必备的那几个在册，工程里那一份读得通。</summary>
public class CombatContentTests
{
    /// <summary>
    /// 六个兵器攻击照工作区根 desc/技能.md 的「基础技能」：性质、范围与打几下。剑打面前三格，匕首连刺三下，
    /// 斧无视一部分物理防御（比例是起步值，这里只核写了一个），别的打一个人一下、不无视防御。
    /// 消耗、冷却与距离是 desc 那张表里的三列，由设计仓 tools/check_docs.py 拿那三列逐个核数据，这里不再抄一遍。
    /// </summary>
    [Theory]
    [InlineData("sword_attack", "slash", SkillArea.Arc, 1, false)]
    [InlineData("axe_chop", "slash", SkillArea.Single, 1, true)]
    [InlineData("spear_thrust", "pierce", SkillArea.Single, 1, false)]
    [InlineData("hammer_strike", "blunt", SkillArea.Single, 1, false)]
    [InlineData("dagger_stab", "pierce", SkillArea.Single, 3, false)]
    [InlineData("bow_shot", "pierce", SkillArea.Single, 1, false)]
    public void 工程里的兵器攻击照desc_都是普通攻击(string id, string nature, SkillArea area, int hits, bool ignoresDefense)
    {
        var skill = ShippedContent().Skills[id];

        Assert.True(skill.IsBasicAttack);
        Assert.Equal(nature, skill.NatureId);
        Assert.Equal((SkillTarget.Enemy, true, null), (skill.Target, skill.TakesTurn, skill.SeriesId));
        Assert.Equal(DamageKind.Physical, skill.Damage!.Kind);
        Assert.Equal((area, hits, 0), (skill.Area, skill.Damage.Hits, skill.Damage.Penetration));
        Assert.Equal(ignoresDefense, skill.Damage.DefenseIgnored > 0);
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
    public void 工程里那一份读得通_每个角色的面板都算得出_我方必备防御()
    {
        var content = ShippedContent();

        Assert.Contains("jin", content.Characters.Keys);
        Assert.Equal(CombatWisdom.Unpredictable, content.Characters["jin"].CombatWisdom);
        Assert.All(content.Characters.Values, c => Assert.True(content.PanelOf(c).HpMax > 0, $"{c.Id} 的 HP 上限不为正"));
        Assert.Equal("defend", content.Defend.Id);
        Assert.False(content.Defend.IsBasicAttack);
        Assert.True(content.Defend.TakesTurn);
    }

    /// <summary>
    /// 标记目标照工作区根 desc/技能.md 的「基础技能」：我方必备，对方一人，不打人，给他挂「标记」。消耗、冷却与距离由设计仓
    /// tools/check_docs.py 拿 desc 那张表核数据；几层、几回合、每层降多少是起步值，这里只核写了。
    /// </summary>
    [Fact]
    public void 工程里的标记目标照desc_我方必备()
    {
        var content = ShippedContent();
        var mark = content.MarkTarget;

        Assert.Equal("mark_target", mark.Id);
        Assert.Equal((SkillTarget.Enemy, SkillArea.Single, true, false), (mark.Target, mark.Area, mark.TakesTurn, mark.IsBasicAttack));
        Assert.Null(mark.Damage);
        var applied = Assert.IsType<StatusApplication>(mark.TargetStatus);
        Assert.Equal(CombatStatusIds.Marked, applied.StatusId);
        Assert.True(applied is { Layers: >= 1, Turns: >= 1, PerLayer: > 0 });
    }

    /// <summary>
    /// 我方必备的照工作区根 desc/技能.md 的「基础技能」：防御、标记目标、凝聚屏障、紧急治疗，照这个先后排在技能栏上。
    /// 凝聚屏障与紧急治疗对自己或友方一人放，不打人，一个挂屏障、一个治疗；占回合（同一份的「写法」：主动技能都占回合）。
    /// 消耗、冷却与距离由设计仓 tools/check_docs.py 核；治疗的比例与屏障的系数是起步值，这里只核写了。
    /// </summary>
    [Fact]
    public void 工程里我方必备的四个照desc_凝聚屏障挂屏障_紧急治疗回HP与MP()
    {
        var content = ShippedContent();

        Assert.Equal(
            ["defend", "mark_target", "condense_barrier", "emergency_treatment"], content.AllySkills.Select(s => s.Id));
        var (barrier, heal) = (content.Skills["condense_barrier"], content.Skills["emergency_treatment"]);
        Assert.All([barrier, heal], skill =>
        {
            Assert.Equal((SkillTarget.Ally, SkillArea.Single, true, false), (skill.Target, skill.Area, skill.TakesTurn, skill.IsBasicAttack));
            Assert.Null(skill.Damage);
        });
        Assert.Null(barrier.Heal);
        Assert.True(barrier.Barrier!.Amount(content.Characters["jin"].Attributes) > 0);
        Assert.Contains(barrier.Barrier.Terms, t => t is { Attribute: AttributeKind.Constitution, Of: AttributeOf.Caster });
        Assert.Null(heal.Barrier);
        Assert.True(heal.Heal is { HpRatio: > 0, MpRatio: > 0 });
    }

    /// <summary>
    /// 主角另外必备的只有指挥，照工作区根 desc/技能.md 的「基础技能」：不占回合、不耗 MP、冷却 1、距离不限、对友方学生一人放。
    /// 烬站到我方时排在必备的那四个后面；学生站到我方、敌人站到敌方都没有它。
    /// </summary>
    [Fact]
    public void 工程里主角必备的指挥照desc_只有烬带着_排在必备的四个后面()
    {
        var content = ShippedContent();
        var command = content.Command;

        Assert.Equal(["command"], content.ProtagonistSkills.Select(s => s.Id));
        Assert.Equal(
            (SkillTarget.Student, (int?)null, false, 0, 1, false),
            (command.Target, command.Range, command.TakesTurn, command.MpCost, command.Cooldown, command.IsBasicAttack));
        Assert.Equal(
            ["defend", "mark_target", "condense_barrier", "emergency_treatment", "command"],
            content.OtherSkillsOf(content.Characters["jin"], CombatSide.Ally).Select(s => s.Id));
        Assert.DoesNotContain(command, content.OtherSkillsOf(content.Characters["xuesheng"], CombatSide.Ally));
        Assert.DoesNotContain(command, content.OtherSkillsOf(content.Characters["diren1"], CombatSide.Enemy));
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

        Assert.Contains(
            "技能 mark_target 给对方挂的状态「block」讨伐时认不得，现在只认 bleed、burn、marked、paralysis、poison",
            error.Message,
            StringComparison.Ordinal);
        Assert.Contains("技能 defend 给自己挂的状态「marked」讨伐时认不得，现在只认 block", error.Message, StringComparison.Ordinal);
    }

    /// <summary>按层数算的状态每个都要写最多叠几层，写了认不得的也被拒：两处一次全报。</summary>
    [Fact]
    public void 最多叠几层没写全或者写了认不得的_载入被拒()
    {
        var files = ShippedFiles();
        files[CombatConfig.ContentPath] = files[CombatConfig.ContentPath]
            .Replace("\"maxLayers\": { \"marked\": 999,", "\"maxLayers\": { \"chill\": 10,", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("statuses.maxLayers 没写「marked」最多叠几层", error.Message, StringComparison.Ordinal);
        Assert.Contains("statuses.maxLayers 写了讨伐认不得的「chill」", error.Message, StringComparison.Ordinal);
    }

    /// <summary>防御不耗 MP（工作区根 desc/技能.md 的「基础技能」）：哪一个是防御只有战斗配置知道，所以由载入讨伐那份内容时判。</summary>
    [Fact]
    public void 我方必备的防御写了MP消耗_载入被拒()
    {
        var files = ShippedFiles();
        files["skills/defend.json"] = files["skills/defend.json"].Replace("\"mpCost\": 0", "\"mpCost\": 3", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("我方必备的防御「defend」写了 3 点 MP", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 占位的那几个人各写一个兵器攻击：烬剑、学生弓、两名敌人一锤一匕首。烬与学生别的都不写，站到我方带着必备的那四个，烬另带指挥；
    /// 两名占位敌人写上防御与标记目标，站到敌方只会写的那几个。
    /// </summary>
    [Theory]
    [InlineData("jin", "sword_attack", "")]
    [InlineData("xuesheng", "bow_shot", "")]
    [InlineData("diren1", "hammer_strike", "defend,mark_target")]
    [InlineData("diren2", "dagger_stab", "defend,mark_target")]
    public void 工程里的占位角色各写一个兵器攻击_敌人另写防御与标记目标(string character, string weapon, string others)
    {
        var content = ShippedContent();
        var definition = content.Characters[character];
        var written = others.Split(',', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(weapon, content.BasicAttackOf(definition).Id);
        Assert.Equal([weapon, .. written], definition.SkillIds);
        Assert.Equal(written, content.OtherSkillsOf(definition, CombatSide.Enemy).Select(s => s.Id));
    }

    /// <summary>
    /// 同一份角色站到哪一边，除了兵器攻击会的就跟着变：我方先是必备的那四个，再是他另外写的，写了必备的也不再排一遍；
    /// 敌方只有他写的，照写的先后。
    /// </summary>
    [Fact]
    public void 站到我方先带必备的四个_写了的不再排一遍_站到敌方只会写的()
    {
        var files = ShippedFiles();
        files["skills/focus.json"] = files["skills/defend.json"]
            .Replace("\"id\": \"defend\"", "\"id\": \"focus\"", StringComparison.Ordinal)
            .Replace("skill.defend.", "skill.focus.", StringComparison.Ordinal);
        files["characters/a.json"] = Character("aaa", "\"sword_attack\", \"focus\", \"defend\"");

        var content = Load(files);
        var aaa = content.Characters["aaa"];

        Assert.Equal(
            ["defend", "mark_target", "condense_barrier", "emergency_treatment", "focus"],
            content.OtherSkillsOf(aaa, CombatSide.Ally).Select(s => s.Id));
        Assert.Equal(["focus", "defend"], content.OtherSkillsOf(aaa, CombatSide.Enemy).Select(s => s.Id));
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
    public void 角色定义写了两遍被拒()
    {
        var files = ShippedFiles();
        files["characters/b.json"] = Character("bbb", "\"sword_attack\", \"sword_attack\"");

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 bbb 会的技能里「sword_attack」写了 2 遍", error.Message, StringComparison.Ordinal);
    }

    /// <summary>角色定义上写的等级比升级那一节的最高一级还高：载入被拒，点名是谁、最高几级。</summary>
    [Fact]
    public void 角色写的等级超过最高一级_载入被拒()
    {
        var files = ShippedFiles();
        files["characters/a.json"] = Character("aaa", "\"sword_attack\"").Replace("\"level\": 1", "\"level\": 31", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 写的是 31 级", error.Message, StringComparison.Ordinal);
        Assert.Contains("最高只有 30 级", error.Message, StringComparison.Ordinal);
    }

    /// <summary>角色定义上开局写的属性已经超过每项上限：载入被拒，点名是谁、哪几项。</summary>
    [Fact]
    public void 角色开局写的属性超过每项上限_载入被拒()
    {
        var files = ShippedFiles();
        files["characters/a.json"] = Character("aaa", "\"sword_attack\"")
            .Replace("\"strength\": 5", "\"strength\": 1000", StringComparison.Ordinal)
            .Replace("\"intellect\": 5", "\"intellect\": 1000", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("角色 aaa 的Strength、Intellect超过每项最多 999 点", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"defend\": \"defend\"", "\"defend\": \"no_such_defend\"", "我方必备的技能「no_such_defend」不在 skills/ 里")]
    [InlineData("\"defend\": \"defend\"", "\"defend\": \"sword_attack\"", "我方必备的技能「sword_attack」是普通攻击")]
    [InlineData(
        "\"condenseBarrier\": \"condense_barrier\"",
        "\"condenseBarrier\": \"emergency_treatment\"",
        "allySkills 里「emergency_treatment」写了 2 遍")]
    [InlineData("\"command\": \"command\"", "\"command\": \"no_such_command\"", "主角必备的技能「no_such_command」不在 skills/ 里")]
    [InlineData("\"command\": \"command\"", "\"command\": \"sword_attack\"", "主角必备的技能「sword_attack」是普通攻击")]
    public void 必备的技能不在册_是普通攻击或者写了两遍_载入被拒(string from, string to, string expected)
    {
        var files = ShippedFiles();
        files[CombatConfig.ContentPath] = files[CombatConfig.ContentPath].Replace(from, to, StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 指挥那一格指着防御：防御对自己放、占回合、给自己挂格挡，对不上指挥做的事；它又已经是我方必备的那一格；
    /// 工程里的指挥还对友方学生一人放，却不再是指挥，放了什么都不会发生。几处一次全报。
    /// </summary>
    [Fact]
    public void 指挥那一格指着防御_对不上指挥做的事_两边都写了_载入被拒()
    {
        var files = ShippedFiles();
        files[CombatConfig.ContentPath] = files[CombatConfig.ContentPath]
            .Replace("\"command\": \"command\"", "\"command\": \"defend\"", StringComparison.Ordinal);

        var error = Assert.Throws<InvalidDataException>(() => Load(files));

        Assert.Contains("指挥「defend」要对友方学生一人放，对谁放写 Student，实际 Self", error.Message, StringComparison.Ordinal);
        Assert.Contains("指挥「defend」不占回合，takesTurn 写 false", error.Message, StringComparison.Ordinal);
        Assert.Contains("指挥「defend」做的只有接管：伤害、治疗、屏障与状态都写 null", error.Message, StringComparison.Ordinal);
        Assert.Contains("「defend」在 allySkills 与 protagonistSkills 里都写了", error.Message, StringComparison.Ordinal);
        Assert.Contains("技能 command 对友方学生一人放，可对友方学生一人放的现在只有指挥", error.Message, StringComparison.Ordinal);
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
