using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>打一场仗那一屏的字：每一条都在工程里的文本表里；收场那个窗照怎么收的场、是不是战斗区域写哪一句。</summary>
public class BattleScreenTextTests
{
    [Fact]
    public void 每一条都在工程里的文本表里()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(BattleScreenText.TextKeys));
        Assert.Equal(BattleScreenText.TextKeys.Count, BattleScreenText.TextKeys.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(BattleOutcome.Victory, false, BattleScreenText.VictoryKey)]
    [InlineData(BattleOutcome.Defeat, false, BattleScreenText.DefeatKey)]
    [InlineData(BattleOutcome.Defeat, true, BattleScreenText.FailedKey)]
    [InlineData(BattleOutcome.Completed, true, BattleScreenText.CompletedKey)]
    [InlineData(BattleOutcome.Retreated, true, BattleScreenText.RetreatedKey)]
    public void 收场那个窗写哪一句(BattleOutcome outcome, bool hasObjective, string key)
    {
        Assert.Equal(key, BattleScreenText.TitleKeyOf(outcome, hasObjective));
    }

    [Fact]
    public void 每一种收场都有一句()
    {
        Assert.All(Enum.GetValues<BattleOutcome>(), outcome => Assert.Contains(
            BattleScreenText.TitleKeyOf(outcome, hasObjective: true), BattleScreenText.TextKeys));
    }
}
