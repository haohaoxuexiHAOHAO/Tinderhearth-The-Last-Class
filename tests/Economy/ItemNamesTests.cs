using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>一句话里怎么写一样东西的名字：不带品质的只写名字，带品质的名字后面写几颗星；订货、货物箱与收购那几页都照这一处写。</summary>
public class ItemNamesTests
{
    private static readonly TextCatalog Text = new(new Dictionary<string, string>
    {
        [ItemNames.WithStarsKey] = "{0}（{1} 星）",
        [TestBags.Items.Items[TestBags.Turnip].NameKey] = "芜菁",
        [TestBags.Items.Items[TestBags.TurnipSeed].NameKey] = "芜菁种子",
    });

    [Fact]
    public void 不带品质的只写名字_带品质的名字后面写几颗星()
    {
        Assert.Equal("芜菁种子", ItemNames.Of(TestBags.TurnipSeed, null, TestBags.Items, Text));
        Assert.Equal("芜菁（3 星）", ItemNames.Of(TestBags.Turnip, TestBags.ThreeStars, TestBags.Items, Text));
    }

    [Fact]
    public void 那一条的占位写错了_报出是哪一条()
    {
        var broken = new TextCatalog(new Dictionary<string, string>
        {
            [ItemNames.WithStarsKey] = "{0}（{2} 星）",
            [TestBags.Items.Items[TestBags.Turnip].NameKey] = "芜菁",
        });

        var e = Assert.Throws<InvalidDataException>(() => ItemNames.Of(TestBags.Turnip, TestBags.ThreeStars, TestBags.Items, broken));

        Assert.Contains(ItemNames.WithStarsKey, e.Message);
    }

    [Fact]
    public void 文本表里有那一条()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Empty(table.MissingKeys(ItemNames.TextKeys));
    }
}
