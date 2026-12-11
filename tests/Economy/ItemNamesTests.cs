using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>一句话里怎么写一样东西的名字：不带品质的只写名字，带品质的名字后面写品质；订货、货物箱与收购那几页都照这一处写。</summary>
public class ItemNamesTests
{
    private static readonly TextCatalog Text = new(new Dictionary<string, string>
    {
        [ItemNames.WithQualityKey] = "{0}（{1}）",
        [TestBags.Items.Items[TestBags.Turnip].NameKey] = "芜菁",
        [TestBags.Items.Items[TestBags.TurnipSeed].NameKey] = "芜菁种子",
        [TestBags.Items.Qualities.Single(q => q.Id == TestBags.Common).NameKey] = "寻常",
    });

    [Fact]
    public void 不带品质的只写名字_带品质的名字后面写品质()
    {
        Assert.Equal("芜菁种子", ItemNames.Of(TestBags.TurnipSeed, null, TestBags.Items, Text));
        Assert.Equal("芜菁（寻常）", ItemNames.Of(TestBags.Turnip, TestBags.Common, TestBags.Items, Text));
    }

    [Fact]
    public void 品质不在册当场抛()
    {
        Assert.Throws<ArgumentException>(() => ItemNames.Of(TestBags.Turnip, "missing", TestBags.Items, Text));
    }

    [Fact]
    public void 文本表里有那一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(ItemNames.TextKeys));
    }
}
