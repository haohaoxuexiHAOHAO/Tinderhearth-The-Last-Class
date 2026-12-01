using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>开局名册：工程里那一份读得进来、与角色定义对得上；缺格、认不出的学生、写了主角、重了、超了名册容量都报出来。</summary>
public class RosterConfigTests
{
    private static RosterConfig Shipped() =>
        RosterConfig.Parse(File.ReadAllText(Path.Combine(RepoFiles.Root(), "data", "config", "roster.json")));

    [Fact]
    public void 工程里那一份读得进来_与角色定义对得上()
    {
        var characters = ShippedCombat.Content().Characters;

        var roster = Shipped();

        Assert.NotEmpty(roster.StartingStudentIds);
        Assert.Empty(roster.Problems(characters, capacity: 9));
    }

    [Fact]
    public void 缺了那一格载入被拒()
    {
        Assert.ThrowsAny<Exception>(() => RosterConfig.Parse("{}"));
    }

    [Fact]
    public void 认不出的学生_写了主角_重了_超了容量_一次全报()
    {
        var characters = new Dictionary<string, CharacterDefinition>
        {
            ["a"] = TestCharacters.Definition("a", constitution: 5),
            [CharacterDefinition.ProtagonistId] = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5),
        };
        var roster = new RosterConfig { StartingStudentIds = ["a", "a", "ghost", CharacterDefinition.ProtagonistId] };

        var problems = roster.Problems(characters, capacity: 3);

        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, p => p.Contains("「ghost」", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("主角", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("写了 2 次", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("只放得下 3 名", StringComparison.Ordinal));
    }
}
