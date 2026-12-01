using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Progression;

/// <summary>开局名册那一份配置（代码仓 <c>data/config/roster.json</c>）：开局就在册的学生有谁。主角另计，不写在这里。</summary>
/// <remarks>
/// 现在只有占位学生：准备页从这里读能带谁。学生陆续加入、什么时候加入在工作区根 desc/人物.md 的「主角与学生：总表」，
/// 名册真正记在世界状态里、跟着存档走归设计仓台账 GP-177，那时这一份换掉。每一格都用 <c>required</c>，缺了载入被拒；
/// 标识认不认得、重没重、超没超名册容量由 <see cref="Problems"/> 一次列全。
/// </remarks>
public sealed record RosterConfig
{
    public const string ContentPath = "config/roster.json";

    /// <summary>开局就在册的学生，照写的先后：准备页上也照这个先后排。</summary>
    public required IReadOnlyList<string> StartingStudentIds
    {
        get;
        init => field = value is not null && value.All(id => !string.IsNullOrWhiteSpace(id))
            ? value
            : throw new ArgumentException($"{ContentPath} 的 StartingStudentIds 不许缺，也不许有空的一项", nameof(StartingStudentIds));
    }

    public static RosterConfig Parse(string json) => ContentJson.Parse<RosterConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static RosterConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }

    /// <summary>与角色定义、名册容量对不上的地方，一行一处；全对是空的。</summary>
    /// <param name="characters">在册的角色定义，按标识取。</param>
    /// <param name="capacity">名册容量（代码仓 <c>data/config/game.json</c>），主角另计。</param>
    public IReadOnlyList<string> Problems(IReadOnlyDictionary<string, CharacterDefinition> characters, int capacity)
    {
        ArgumentNullException.ThrowIfNull(characters);
        var problems = new List<string>();
        foreach (var id in StartingStudentIds.Where(id => !characters.ContainsKey(id)))
        {
            problems.Add($"{ContentPath} 里的学生「{id}」没有角色定义 —— 代码仓 data/{CharacterDefinition.ContentDirectory}/ 下要有一份");
        }

        if (StartingStudentIds.Contains(CharacterDefinition.ProtagonistId, StringComparer.Ordinal))
        {
            problems.Add($"{ContentPath} 里写了主角「{CharacterDefinition.ProtagonistId}」—— 主角另计，一定在队里，不写在名册里");
        }

        problems.AddRange(StartingStudentIds.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => $"{ContentPath} 里学生「{g.Key}」写了 {g.Count()} 次"));

        if (StartingStudentIds.Count > capacity)
        {
            problems.Add($"{ContentPath} 里开局就有 {StartingStudentIds.Count} 名学生，名册只放得下 {capacity} 名");
        }

        return problems;
    }
}
