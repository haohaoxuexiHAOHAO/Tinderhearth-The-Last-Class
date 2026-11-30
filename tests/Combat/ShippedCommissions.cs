using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Tests.Foundation;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>工程里委托要读的那几份：委托模板与委托配置。只读不写，反证在内存里改这一份字典。</summary>
internal static class ShippedCommissions
{
    /// <summary>那几份文件，键是内容目录里的相对路径（例如 <c>commissions/placeholder_clear_relaxed.json</c>），值是正文。</summary>
    public static Dictionary<string, string> Files()
    {
        var data = Path.Combine(RepoFiles.Root(), "data");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(Path.Combine(data, CommissionTemplate.ContentDirectory), "*.json").Order(StringComparer.Ordinal))
        {
            files[$"{CommissionTemplate.ContentDirectory}/{Path.GetFileName(path)}"] = File.ReadAllText(path);
        }

        files[CommissionConfig.ContentPath] = File.ReadAllText(Path.Combine(data, "config", "commissions.json"));
        return files;
    }

    /// <summary>照这一份文件载入委托；不给就读工程里那一份。</summary>
    public static CommissionContent Content(Dictionary<string, string>? files = null)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files ?? Files()));
        return CommissionContent.Load(catalog);
    }
}
