using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>钱写成一串：金、银、铜三位，是 0 的那一位不写；一个铜都没有写 0 铜。</summary>
/// <remarks>
/// 100 铜换 1 银、100 银换 1 金，出自工作区根 desc/特殊建筑.md 的「鲨鱼商会」。文本表用的是测试用的一份，
/// 只判哪几位写、先后与夹在中间的那一段；工程里那一份怎么写只核有没有那几条。
/// </remarks>
public class MoneyTextTests
{
    private static readonly TextCatalog Text = new(new Dictionary<string, string>
    {
        [MoneyText.GoldKey] = "{0}金",
        [MoneyText.SilverKey] = "{0}银",
        [MoneyText.CopperKey] = "{0}铜",
        [MoneyText.BetweenKey] = "+",
    });

    [Theory]
    [InlineData(0, "0铜")]
    [InlineData(5, "5铜")]
    [InlineData(100, "1银")]
    [InlineData(6000, "60银")]
    [InlineData(10000, "1金")]
    [InlineData(10001, "1金+1铜")]
    [InlineData(10100, "1金+1银")]
    [InlineData(122060, "12金+20银+60铜")]
    [InlineData(2000000, "200金")]
    public void 是零的那一位不写_先金后银再铜(int copper, string expected)
    {
        Assert.Equal(expected, MoneyText.Of(copper, Text));
    }

    [Fact]
    public void 负的钱数被拒()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyText.Of(-1, Text));
    }

    [Fact]
    public void 文本表里有写钱要的每一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(MoneyText.TextKeys));
    }
}
