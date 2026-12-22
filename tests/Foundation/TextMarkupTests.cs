using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>
/// 文案里的语义标记：一对标记包住一段，说这一段是什么；拆出来照先后一段一段，去掉标记之后字一个不变；
/// 写错的当场报错，说清是哪一处（设计仓 decisions/ADR-0028-文案里的强调写成语义标记.md 那三条验证）。
/// </summary>
public class TextMarkupTests
{
    [Fact]
    public void 没有标记的一句是一整段没标的字()
    {
        Assert.False(TextMarkup.HasMarkup("烬倒下了。"));
        Assert.Equal([new MarkupRun("烬倒下了。", null)], TextMarkup.Parse("烬倒下了。"));
        Assert.Empty(TextMarkup.Parse(""));
    }

    [Fact]
    public void 标出来的那几段带着它是什么_照先后()
    {
        var runs = TextMarkup.Parse("烬使用[skill]凝聚屏障[/skill]，获得能够抵挡 45 点伤害的[status]屏障[/status]。");

        Assert.Equal(
            [
                new MarkupRun("烬使用", null),
                new MarkupRun("凝聚屏障", MarkupTag.Skill),
                new MarkupRun("，获得能够抵挡 45 点伤害的", null),
                new MarkupRun("屏障", MarkupTag.Status),
                new MarkupRun("。", null),
            ],
            runs);
    }

    /// <summary>标记只是包装：去掉之后字一个不多、一个不少，拆出来的那几段连起来也是这一句。</summary>
    [Fact]
    public void 去掉标记之后字逐个不变()
    {
        const string source = "[status]屏障[/status]挡下 20 点，学生受到 10 点伤害。";

        Assert.Equal("屏障挡下 20 点，学生受到 10 点伤害。", TextMarkup.Strip(source));
        Assert.Equal(TextMarkup.Strip(source), string.Concat(TextMarkup.Parse(source).Select(run => run.Text)));
    }

    /// <summary>认不出的标记当场报错，不吞掉、不原样显示；报错里写着认得的有哪几种。</summary>
    [Fact]
    public void 认不出的标记当场报错()
    {
        var error = Assert.Throws<FormatException>(() => TextMarkup.Parse("把[item]三筐萝卜[/item]送到商店"));

        Assert.Contains("[item]", error.Message, StringComparison.Ordinal);
        Assert.All(TextMarkup.KnownNames, name => Assert.Contains(name, error.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("烬使用[skill]凝聚屏障", "没有关上")]
    [InlineData("烬使用[skill]凝聚屏障[/status]", "关上了")]
    [InlineData("烬使用凝聚屏障[/skill]", "前面没有")]
    [InlineData("[skill]凝聚[status]屏障[/status][/skill]", "套")]
    [InlineData("烬使用凝聚屏障]", "多出来的")]
    [InlineData("烬使用[skill凝聚屏障", "没有配上")]
    public void 没关上_关错_套着写_多一个方括号_都当场报错(string source, string says)
    {
        var error = Assert.Throws<FormatException>(() => TextMarkup.Parse(source));

        Assert.Contains(says, error.Message, StringComparison.Ordinal);
        Assert.Contains(source, error.Message, StringComparison.Ordinal);
        Assert.Equal(error.Message, TextMarkup.ProblemOf(source));
    }

    [Fact]
    public void 文本表里写错标记的那几条照键排_一条一行()
    {
        var text = new TextCatalog(new Dictionary<string, string>
        {
            ["b.broken"] = "[item]萝卜[/item]",
            ["a.fine"] = "[skill]剑攻击[/skill]",
            ["c.plain"] = "倒下了",
            ["a.broken"] = "[skill]剑攻击",
        });

        var problems = text.MarkupProblems();

        Assert.Equal(2, problems.Count);
        Assert.StartsWith("「a.broken」", problems[0], StringComparison.Ordinal);
        Assert.StartsWith("「b.broken」", problems[1], StringComparison.Ordinal);
    }

    /// <summary>工程里那一份文本表：每一句的标记都认得、都关上了；标记只写在值里，键里没有方括号。</summary>
    [Fact]
    public void 工程里的文本表标记都写对了_键里没有标记()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var entries = ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path);

        Assert.Empty(new TextCatalog(entries).MarkupProblems());
        Assert.DoesNotContain(entries.Keys, key => TextMarkup.HasMarkup(key));
        Assert.Contains(entries.Values, value => TextMarkup.HasMarkup(value));
    }
}
