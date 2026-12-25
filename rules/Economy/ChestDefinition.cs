using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一段从几到几的整数，两头都算：开出几件、开出来的东西几颗星。范围里每一个数几率一样。</summary>
public sealed record ChestRange
{
    /// <summary>最少几，至少 1。</summary>
    public required int Min
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Min), $"宝箱定义里一段范围的 {nameof(Min)} 至少是 1，实际 {value}");
    }

    /// <summary>最多几，不比 <see cref="Min"/> 少（载入时核）。</summary>
    public required int Max
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Max), $"宝箱定义里一段范围的 {nameof(Max)} 至少是 1，实际 {value}");
    }

    public override string ToString() => $"{Min}–{Max}";
}

/// <summary>一种宝箱怎么开：宝箱是哪一样物品、配哪一把钥匙、开出什么、开出几件、开出来的几颗星。一份文件一种宝箱。</summary>
/// <remarks>
/// 规则在工作区根 desc/物品.md 的「宝箱与钥匙」与 desc/经营规则.md 的「背包与仓库」：宝箱与钥匙都是物品，一种宝箱配一把钥匙，
/// 一一对应；开出几件、几颗星看宝箱的稀有度，大型比同一档的小型多开几件，范围里每一个数几率一样；开出什么从这种宝箱写的那几类里挑。
/// 几件与几颗星照 desc 那张表按它的稀有度与大小抄在每一份上，开出什么列成一张物品表，表里每一样几率一样。
/// 宝箱与钥匙那两样物品的名字、稀有度、占地与价在物品定义上（<see cref="ItemDefinition"/>），这里只指过去。
/// 一一对应与指到的物品对不对，由 <see cref="LoadAll"/> 一次全报。怎么开在 <see cref="ChestOpening"/>。
/// </remarks>
public sealed record ChestDefinition
{
    public const string ContentDirectory = "chests";

    /// <summary>宝箱物品的类别标识：这一类的每一样都要有一份宝箱定义。</summary>
    public const string ChestCategoryId = "chest";

    /// <summary>钥匙物品的类别标识：这一类的每一样都要配给一种宝箱。</summary>
    public const string KeyCategoryId = "key";

    /// <summary>宝箱是哪一样物品，也是这一份的标识。</summary>
    public required string Id
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("宝箱定义的 Id 不得为空", nameof(Id))
            : value;
    }

    /// <summary>配哪一把钥匙：那一样物品的标识。</summary>
    public required string KeyId
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("宝箱定义的 KeyId 不得为空", nameof(KeyId))
            : value;
    }

    /// <summary>开出什么：一张物品表，每开一件从里面挑一样，每一样几率一样。</summary>
    public required IReadOnlyList<string> Opens
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Opens), "宝箱定义的 Opens 不得为 null");
    }

    /// <summary>开出几件。</summary>
    public required ChestRange Pieces
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Pieces), "宝箱定义的 Pieces 不得为 null");
    }

    /// <summary>开出来的东西几颗星；没有星数的东西照常给，不带星。</summary>
    public required ChestRange Stars
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Stars), "宝箱定义的 Stars 不得为 null");
    }

    public static ChestDefinition Parse(string json, string whatForDiagnostics) =>
        ContentJson.Parse<ChestDefinition>(json, whatForDiagnostics);

    /// <summary>读内容目录里的全部宝箱定义，按宝箱的标识建表，并对着在册的物品核一遍。</summary>
    /// <remarks>
    /// 核的是：宝箱与钥匙都在册、类别对、没有星数也不会变异；一把钥匙只配一种宝箱；宝箱那一类的每一样都有一份定义，
    /// 钥匙那一类的每一样都配给了一种宝箱；物品表不空、每一样在册；两段范围最少不比最多大，几颗星在星数规矩里。
    /// 对不上的一次全报，一行一处，点名是哪一份的哪一格。
    /// </remarks>
    public static IReadOnlyDictionary<string, ChestDefinition> LoadAll(ContentCatalog catalog, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(items);

        var chests = catalog.ResolveById(ContentDirectory, e => Parse(e.Text, e.RelativePath), c => c.Id);
        var problems = Problems(chests.Values, items);
        return problems.Count == 0
            ? chests
            : throw new InvalidDataException(
                $"宝箱定义有 {problems.Count} 处对不上：{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }

    /// <summary>这几份宝箱定义对着在册的物品有哪几处不对，见 <see cref="LoadAll"/>。全对是空表。</summary>
    public static IReadOnlyList<string> Problems(IEnumerable<ChestDefinition> chests, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(items);

        var all = chests.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var problems = all.SelectMany(c => c.ItemProblems(items)).ToList();
        problems.AddRange(all
            .GroupBy(c => c.KeyId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"宝箱「{string.Join("」「", g.Select(c => c.Id))}」配的是同一把钥匙「{g.Key}」 —— 一把钥匙只配一种宝箱"));

        var defined = all.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var keys = all.Select(c => c.KeyId).ToHashSet(StringComparer.Ordinal);
        foreach (var item in items.Items.Values.OrderBy(i => i.Id, StringComparer.Ordinal))
        {
            if (item.CategoryId == ChestCategoryId && !defined.Contains(item.Id))
            {
                problems.Add($"物品「{item.Id}」是宝箱，却没有宝箱定义 —— 在 {ContentDirectory}/ 下给它写一份，开出什么、几件、几颗星");
            }

            if (item.CategoryId == KeyCategoryId && !keys.Contains(item.Id))
            {
                problems.Add($"物品「{item.Id}」是钥匙，却没有哪一种宝箱配它 —— 一种宝箱配一把钥匙，写在那一份宝箱定义的 keyId");
            }
        }

        return problems;
    }

    /// <summary>这一份自己指的物品与两段范围对不对。</summary>
    private IEnumerable<string> ItemProblems(ItemCatalog items)
    {
        var where = $"宝箱定义「{Id}」";
        foreach (var problem in PartProblems(items, Id, ChestCategoryId, "宝箱"))
        {
            yield return $"{where}：{problem}";
        }

        foreach (var problem in PartProblems(items, KeyId, KeyCategoryId, "钥匙"))
        {
            yield return $"{where}：{problem}";
        }

        if (Opens.Count == 0)
        {
            yield return $"{where}：开出什么那张表（opens）是空的，至少写一样";
        }

        foreach (var (opens, index) in Opens.Select((id, i) => (id, i)))
        {
            if (!items.Items.ContainsKey(opens))
            {
                yield return $"{where}：开出什么的第 {index + 1} 样「{opens}」不在册";
            }
        }

        if (Pieces.Min > Pieces.Max)
        {
            yield return $"{where}：开出几件写的是 {Pieces}，最少比最多还多";
        }

        if (Stars.Min > Stars.Max)
        {
            yield return $"{where}：几颗星写的是 {Stars}，最少比最多还多";
        }

        if (!items.Stars.Contains(Stars.Min) || !items.Stars.Contains(Stars.Max))
        {
            yield return $"{where}：几颗星写的是 {Stars}，星数要在 {items.Stars.MinStars}–{items.Stars.MaxStars} 里";
        }
    }

    /// <summary>宝箱或钥匙那一样：在册、类别对、没有星数、不会变异。</summary>
    private static IEnumerable<string> PartProblems(ItemCatalog items, string itemId, string categoryId, string what)
    {
        if (!items.Items.TryGetValue(itemId, out var item))
        {
            yield return $"{what}「{itemId}」不在册";
            yield break;
        }

        if (item.CategoryId != categoryId)
        {
            yield return $"{what}「{itemId}」的类别是「{item.CategoryId}」，要是「{categoryId}」";
        }

        if (item.HasQuality)
        {
            yield return $"{what}「{itemId}」写了有品质：宝箱与钥匙都没有星数";
        }

        if (item.MutatesIntoId is not null)
        {
            yield return $"{what}「{itemId}」写了会变异：宝箱与钥匙都不会变异";
        }
    }
}
