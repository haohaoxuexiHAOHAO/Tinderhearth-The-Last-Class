using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.Tests.Progression;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>工程里那批宝箱定义，连同它们指的物品。只读不写。读法与启动、基地同一处（<see cref="ChestDefinition.LoadAll"/>）。</summary>
internal static class ShippedChests
{
    /// <summary>工程里的物品。</summary>
    public static ItemCatalog Items { get; } = ShippedItems.Load();

    /// <summary>工程里的宝箱定义，按宝箱的标识给。</summary>
    public static IReadOnlyDictionary<string, ChestDefinition> Load() => ChestDefinition.LoadAll(Catalog(Files()), Items);

    /// <summary>工程里那几份宝箱定义，路径写成内容目录里的相对路径。</summary>
    public static Dictionary<string, string> Files()
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(Path.Combine(RepoFiles.Root(), "data", ChestDefinition.ContentDirectory), "*.json")
                     .Order(StringComparer.Ordinal))
        {
            files[$"{ChestDefinition.ContentDirectory}/{Path.GetFileName(path)}"] = File.ReadAllText(path);
        }

        return files;
    }

    /// <summary>只装这几份文件的内容目录。</summary>
    public static ContentCatalog Catalog(Dictionary<string, string> files)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files));
        return catalog;
    }
}
