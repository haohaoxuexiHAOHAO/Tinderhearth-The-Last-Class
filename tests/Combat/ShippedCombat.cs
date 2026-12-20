using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Foundation;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>工程里讨伐要读的那几份：角色、技能与战斗配置。只读不写，反证在内存里改这一份字典。</summary>
/// <remarks>读工程里那一份的用例都从这里拿，各处不各抄一份读文件的写法。</remarks>
internal static class ShippedCombat
{
    /// <summary>那几份文件，键是内容目录里的相对路径（例如 <c>characters/jin.json</c>），值是正文。</summary>
    public static Dictionary<string, string> Files()
    {
        var data = Path.Combine(RepoFiles.Root(), "data");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var directory in (string[])[CharacterDefinition.ContentDirectory, SkillDefinition.ContentDirectory])
        {
            foreach (var path in Directory.GetFiles(Path.Combine(data, directory), "*.json").Order(StringComparer.Ordinal))
            {
                files[$"{directory}/{Path.GetFileName(path)}"] = File.ReadAllText(path);
            }
        }

        files[CombatConfig.ContentPath] = File.ReadAllText(Path.Combine(data, "config", "combat.json"));
        return files;
    }

    /// <summary>照这一份文件载入讨伐的内容；不给就读工程里那一份。</summary>
    public static CombatContent Content(Dictionary<string, string>? files = null)
    {
        var catalog = new ContentCatalog();
        catalog.AddSource(new InMemoryContentSource("base", files ?? Files()));
        return CombatContent.Load(catalog);
    }

    /// <summary>
    /// 工程里会的技能最多的那一个上场时技能栏上有几个：兵器攻击加上别的（<see cref="CombatContent.OtherSkillsOf"/>），
    /// 每个在册角色站到我方、站到敌方各算一遍。
    /// </summary>
    public static int MostSkillsOnTheBar()
    {
        var content = Content();
        return content.Characters.Values
            .SelectMany(c => ((CombatSide[])[CombatSide.Ally, CombatSide.Enemy]).Select(side => 1 + content.OtherSkillsOf(c, side).Count))
            .Max();
    }
}
