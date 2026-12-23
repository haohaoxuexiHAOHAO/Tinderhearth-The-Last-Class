using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.Progression;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 属性子页写什么：几级、经验条露出几成与指着它弹的那一句（到顶了条是满的、那一句另写）、还没分的点数、四项属性（加了还没确认的写在后面）、
/// 面板上的数（照加了之后的属性算），加点那一问与加完那一句；只在基地里加得了点。
/// </summary>
/// <remarks>
/// 用一份假文本表看拼法，每一句写成看得出填了什么的样子；工程里那一份另有一条，核每一句都在、照工程数据拼出来读得通。
/// 升级那一份配置用讨伐测试那一份（<see cref="TestBattles.Growth"/>）：最高 5 级、每一级 100 经验。
/// </remarks>
public class AttributesPageTests
{
    private static readonly CharacterDefinition Student = TestCharacters.Definition("a", constitution: 5);

    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        [Student.DisplayNameKey] = "Ann",
        ["attribute.strength.name"] = "STR",
        ["attribute.agility.name"] = "AGI",
        ["attribute.constitution.name"] = "CON",
        ["attribute.intellect.name"] = "INT",
        [AttributesPage.TitleKey] = "{0} Lv{1}",
        [AttributesPage.ExperienceKey] = "xp {0}/{1}",
        [AttributesPage.ExperienceTopKey] = "xp top",
        [AttributesPage.PointsKey] = "pts {0} talents {1}",
        [AttributesPage.AttributeKey] = "{0}={1}",
        [AttributesPage.PendingKey] = "{0}={1}+{2}",
        [AttributesPage.VitalsMaxKey] = "max {0}/{1}",
        [AttributesPage.AskKey] = "give {0} {1}?",
        [AttributesPage.PartKey] = "{0}+{1}",
        [AttributesPage.PartJoinKey] = ",",
        [AttributesPage.AllocatedKey] = "{0} got {1}",
    });

    private static CharacterGrowth Grown(int experience) => CharacterGrowth.Start(Student).Gain(experience, TestBattles.Growth).After;

    [Fact]
    public void 头一行写名字与几级_经验条上那一句写这一级攒了多少与要多少_点数写还剩几点()
    {
        var growth = Grown(230);

        Assert.Equal("Ann Lv3", AttributesPage.TitleLine(Student, growth, Fake));
        Assert.Equal("xp 30/100", AttributesPage.ExperienceTip(growth, TestBattles.Growth, Fake));
        Assert.Equal("pts 4 talents 1", AttributesPage.PointsLine(growth, Fake));
    }

    [Fact]
    public void 最高一级的经验条上那一句写到顶了()
    {
        Assert.Equal("xp top", AttributesPage.ExperienceTip(Grown(10_000), TestBattles.Growth, Fake));
    }

    /// <summary>每一级 100 经验：刚开局是空的，攒了 30 露出三成，差 1 点也不满；到最高一级是满的。</summary>
    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(230, 0.3)]
    [InlineData(399, 0.99)]
    [InlineData(10_000, 1.0)]
    public void 经验条露出这一级攒了多少占要多少的几成_最高一级是满的(int experience, double expected)
    {
        Assert.Equal(expected, AttributesPage.ExperienceRatio(Grown(experience), TestBattles.Growth), precision: 9);
    }

    /// <summary>体质 5 加了 2 点还没确认：那一项后面写加了几点，别的照写；面板照加了之后的属性算。</summary>
    [Fact]
    public void 加了还没确认的写在那一项后面_面板照加了之后的算()
    {
        var growth = Grown(100);
        var draft = new AllocationDraft();
        draft.TryAdd(AttributeKind.Constitution, growth, Student, TestBattles.Growth);
        draft.TryAdd(AttributeKind.Constitution, growth, Student, TestBattles.Growth);
        var now = growth.AttributesOn(Student);

        Assert.Equal("CON=5+2", AttributesPage.AttributeLine(AttributeKind.Constitution, now, draft, Fake));
        Assert.Equal("STR=1", AttributesPage.AttributeLine(AttributeKind.Strength, now, draft, Fake));
        Assert.Equal(7, AttributesPage.Preview(now, draft).Constitution);
        Assert.Equal(now.Strength, AttributesPage.Preview(now, draft).Strength);
    }

    [Fact]
    public void 那一问与加完那一句写给谁加了哪几项各几点()
    {
        var growth = Grown(200);
        var draft = new AllocationDraft();
        draft.TryAdd(AttributeKind.Intellect, growth, Student, TestBattles.Growth);
        draft.TryAdd(AttributeKind.Strength, growth, Student, TestBattles.Growth);
        draft.TryAdd(AttributeKind.Strength, growth, Student, TestBattles.Growth);

        Assert.Equal("give Ann STR+2,INT+1?", AttributesPage.AskLine(Student, draft, Fake));
        Assert.Equal("Ann got STR+2,INT+1", AttributesPage.AllocatedLine(Student, draft, Fake));
    }

    [Theory]
    [InlineData(UIContext.Base, true)]
    [InlineData(UIContext.Level, false)]
    public void 只在基地里加得了点_关卡里只看(UIContext context, bool expected)
    {
        Assert.Equal(expected, AttributesPage.CanAllocateIn(context));
    }

    /// <summary>
    /// 工程里的文本表与角色：这一页要的每一句都在；拿每一个在册的人拼一遍，加了点的与到顶了的都拼，没有缺文本的占位、没填的花括号。
    /// 面板头一行写 HP 与 MP 上限，下面与角色信息面板那几行一样，体质加了点之后 HP 上限更大。
    /// </summary>
    [Fact]
    public void 工程里的文本表有这一页的每一句_照工程数据拼出来读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var combat = ShippedCombat.Content();
        var config = combat.Config.Growth;
        Assert.Empty(text.MissingKeys(AttributesPage.TextKeys));

        var lines = new List<string>();
        foreach (var who in combat.Characters.Values)
        {
            var growth = CharacterGrowth.Start(who).Gain(config.ExperienceToNext[0], config).After;
            var draft = new AllocationDraft();
            Assert.True(draft.TryAdd(AttributeKind.Constitution, growth, who, config));
            var now = growth.AttributesOn(who);
            var before = AttributesPage.PanelLines(who, now, combat, text);
            var after = AttributesPage.PanelLines(who, AttributesPage.Preview(now, draft), combat, text);
            lines.AddRange(
            [
                AttributesPage.TitleLine(who, growth, text),
                AttributesPage.ExperienceTip(growth, config, text),
                AttributesPage.ExperienceTip(CharacterGrowth.Start(who).Gain(int.MaxValue / 2, config).After, config, text),
                AttributesPage.PointsLine(growth, text),
                .. Enum.GetValues<AttributeKind>().Select(kind => AttributesPage.AttributeLine(kind, now, draft, text)),
                .. after,
                AttributesPage.AskLine(who, draft, text),
                AttributesPage.AllocatedLine(who, draft, text),
            ]);
            Assert.Equal(CharacterInfoBox.PanelLines(combat.PanelOf(now), who.ActionPoints, who.CombatWisdom, combat.Config, text), before.Skip(1));
            Assert.True(combat.PanelOf(AttributesPage.Preview(now, draft)).HpMax > combat.PanelOf(now).HpMax, $"{who.Id} 体质加了一点，HP 上限没变大");
        }

        Assert.All(lines, line => Assert.True(
            !line.Contains('{', StringComparison.Ordinal) && !line.Contains('◆', StringComparison.Ordinal) && !line.Contains('\u2212'),
            $"拼出来的这一行不对：{line}"));
    }
}
