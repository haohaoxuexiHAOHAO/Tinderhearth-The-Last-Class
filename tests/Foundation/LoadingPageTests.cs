using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>加载页：出发与回家各写一句，两句都在工程里的文本表里。</summary>
public class LoadingPageTests
{
    [Fact]
    public void 出发与回家各写一句_都在工程里的文本表里()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));

        Assert.Equal(
            [LoadingPage.DepartKey, LoadingPage.HomeKey],
            Enum.GetValues<LoadingDestination>().Select(LoadingPage.TitleKeyOf));
        Assert.Empty(table.MissingKeys(LoadingPage.TextKeys));
    }
}
