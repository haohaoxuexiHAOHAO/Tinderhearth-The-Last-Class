using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Progression;

/// <summary>在册的全部物品、类别与稀有度那几档，加上品质那一轴的星数规矩，读进来时已经互相核过一遍。</summary>
/// <remarks>
/// 物品、类别与稀有度各是一个内容目录、一份文件一条，读法与作物定义同一套（<see cref="ContentCatalog.ResolveById"/>：基础内容加
/// mod 覆盖，同一个标识被两份文件用了当场报错，一份读不出来点名是哪一份、来自哪里）；星数规矩是配置里的一份（<see cref="ItemStarRule"/>）。
/// 每一份自己读得出来之后，跨文件的那几条在这里一次核完、一次全报，一行一处：物品指的类别与稀有度在不在册、类别的层级接不接得上、
/// 显示色与星色在不在色板里、顶上那一档与两种星色的色带撞不撞、同一级的几档系数是不是同一个、哪一档标了变异、每一种变异了是哪一种指得对不对。
///
/// 档位按排序位排、排序位相同再按标识排，读的人遍历这一张表，不按序号取某一档（设计仓 design/物品系统.md 的
/// 「档位」一节）—— 所以多放一份档位文件、不改代码，它就排进该在的位置。
///
/// 色板不由这一层读：规则层的这一侧不认识色板的格式，只问一句「这一项在色板里吗、属于哪条色带」，由调用方按
/// 那份色板答（引擎层读发行包里那一份，测试读仓库里那一份）。
/// </remarks>
public sealed class ItemCatalog
{
    private ItemCatalog(
        IReadOnlyDictionary<string, ItemDefinition> items,
        IReadOnlyDictionary<string, ItemCategory> categories,
        IReadOnlyList<ItemTier> rarities,
        ItemStarRule stars)
    {
        Items = items;
        Categories = categories;
        Rarities = rarities;
        Stars = stars;
    }

    /// <summary>在册的物品，按标识查。</summary>
    public IReadOnlyDictionary<string, ItemDefinition> Items { get; }

    /// <summary>在册的类别，按标识查。</summary>
    public IReadOnlyDictionary<string, ItemCategory> Categories { get; }

    /// <summary>稀有度那一轴在册的几档，由低到高；同一级的几档挨着、按标识排。</summary>
    public IReadOnlyList<ItemTier> Rarities { get; }

    /// <summary>品质那一轴：几颗星的范围、两种星色、每多一颗星价涨多少。</summary>
    public ItemStarRule Stars { get; }

    /// <summary>这一批要在文本表里有的全部键：每种物品的名字与描述、每个类别与每一档稀有度的名字。</summary>
    public IReadOnlyList<string> TextKeys =>
        [
            .. Items.Values.OrderBy(i => i.Id, StringComparer.Ordinal).SelectMany(i => i.TextKeys),
            .. Categories.Values.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => c.NameKey),
            .. Rarities.Select(t => t.NameKey),
        ];

    /// <summary>这一种是不是变异出来的：它落在标了变异的那一档稀有度上。物品不在册是调用方的错，当场抛。</summary>
    public bool IsMutated(string itemId)
    {
        var rarityId = Item(itemId).RarityId;
        return Rarities.Any(r => r.Id == rarityId && r.MarksMutation);
    }

    /// <summary>这一种的星画成哪一色：变异出来的画变异那一色，别的画没变异那一色（色板里一档的名字）。</summary>
    public string StarColorOf(string itemId) => IsMutated(itemId) ? Stars.MutatedColor : Stars.UnmutatedColor;

    /// <summary>这一样带的星数对不对：带品质的要写几颗星、在范围里，不带品质的不写。对是 <c>null</c>，不对是一句为什么。</summary>
    /// <remarks>背包、货物箱与价钱都照它核，所以三处说法一样。</remarks>
    /// <param name="itemId">哪一样。</param>
    /// <param name="stars">几颗星；不带品质的东西是 <c>null</c>。</param>
    public string? StarsProblem(string itemId, int? stars)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        if (!Items.TryGetValue(itemId, out var item))
        {
            return $"物品「{itemId}」不在册";
        }

        return (item.HasQuality, stars) switch
        {
            (true, null) => $"「{itemId}」带品质，没写几颗星",
            (false, { } some) => $"「{itemId}」不带品质，却写着 {some} 星",
            (true, { } some) when !Stars.Contains(some) =>
                $"「{itemId}」写着 {some} 星，星数要在 {Stars.MinStars} 到 {Stars.MaxStars} 之间",
            _ => null,
        };
    }

    /// <summary>读内容目录里的物品、类别、稀有度那几档与星数规矩，并互相核一遍。</summary>
    /// <param name="catalog">内容目录。</param>
    /// <param name="paletteBandOf">色板里那一项属于哪条色带；不在色板里返回 <c>null</c>。</param>
    public static ItemCatalog Load(ContentCatalog catalog, Func<string, string?> paletteBandOf)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var categories = catalog.ResolveById(ItemCategory.ContentDirectory, e => ItemCategory.Parse(e.Text, e.RelativePath), c => c.Id);
        var rarities = catalog.ResolveById(ItemTier.ContentDirectory, e => ItemTier.Parse(e.Text, e.RelativePath), t => t.Id);
        var stars = ItemStarRule.Load(catalog);
        var items = catalog.ResolveById(ItemDefinition.ContentDirectory, e => ItemDefinition.Parse(e.Text, e.RelativePath), i => i.Id);

        return Build(items.Values, categories.Values, rarities.Values, stars, paletteBandOf);
    }

    /// <summary>从已经各自读出来的四样建一份，跨文件的那几条在这里一次核完。</summary>
    /// <remarks>测试从这里进，不经内容目录；内容都从 <see cref="Load"/> 走，那一条最后也落到这里。</remarks>
    public static ItemCatalog Build(
        IEnumerable<ItemDefinition> items,
        IEnumerable<ItemCategory> categories,
        IEnumerable<ItemTier> rarities,
        ItemStarRule stars,
        Func<string, string?> paletteBandOf)
    {
        ArgumentNullException.ThrowIfNull(stars);
        ArgumentNullException.ThrowIfNull(paletteBandOf);

        var categoryTable = categories.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var itemTable = items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var rarityList = Ordered(rarities);

        var problems = new List<string>();
        problems.AddRange(EmptyRarityProblems(rarityList));
        problems.AddRange(CategoryProblems(categoryTable));
        problems.AddRange(ItemProblems(itemTable.Values, categoryTable, rarityList));
        problems.AddRange(ColorProblems(rarityList, paletteBandOf));
        problems.AddRange(TopRarityBandProblems(rarityList, paletteBandOf));
        problems.AddRange(SameLevelFactorProblems(rarityList));
        problems.AddRange(MutationMarkProblems(rarityList));
        problems.AddRange(MutationProblems(itemTable, rarityList));
        problems.AddRange(StarRuleProblems(stars, rarityList, paletteBandOf));

        return problems.Count == 0
            ? new ItemCatalog(itemTable, categoryTable, rarityList, stars)
            : throw new InvalidDataException(
                $"物品与档位互相对不上，共 {problems.Count} 处：{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }

    private ItemDefinition Item(string itemId) =>
        Items.TryGetValue(itemId, out var item) ? item : throw new ArgumentException($"物品「{itemId}」不在册", nameof(itemId));

    private static List<ItemTier> Ordered(IEnumerable<ItemTier> tiers) =>
        [.. tiers.OrderBy(t => t.SortOrder).ThenBy(t => t.Id, StringComparer.Ordinal)];

    /// <summary>稀有度一档都没有，报一句。</summary>
    /// <remarks>
    /// 目录名拼错、或者整个目录没进发行包，读出来就是空的，而一份文件都没读到不会有任何一份报错 —— 表现只是后面
    /// 用到稀有度的地方都查不到档。物品还没有时，「指不到在册的稀有度」那一条也兜不住它。
    /// </remarks>
    private static IEnumerable<string> EmptyRarityProblems(IReadOnlyList<ItemTier> tiers)
    {
        if (tiers.Count == 0)
        {
            yield return $"稀有度一档都没有：内容目录 {ItemTier.ContentDirectory}/ 下没有档位文件";
        }
    }

    /// <summary>父类别指不到的、层级绕回自己的，各报一句。</summary>
    private static IEnumerable<string> CategoryProblems(IReadOnlyDictionary<string, ItemCategory> categories)
    {
        foreach (var category in categories.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (category.ParentId is string parent && !categories.ContainsKey(parent))
            {
                yield return $"类别「{category.Id}」的上一层「{parent}」不在册";
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal) { category.Id };
            for (var up = category.ParentId; up is not null && categories.TryGetValue(up, out var next); up = next.ParentId)
            {
                if (!seen.Add(up))
                {
                    yield return $"类别「{category.Id}」往上走绕回了「{up}」—— 层级不能成圈";
                    break;
                }
            }
        }
    }

    /// <summary>物品指的类别或稀有度不在册的，各报一句、点名是哪种物品的哪一格。</summary>
    private static IEnumerable<string> ItemProblems(
        IEnumerable<ItemDefinition> items,
        IReadOnlyDictionary<string, ItemCategory> categories,
        IReadOnlyList<ItemTier> rarities)
    {
        foreach (var item in items.OrderBy(i => i.Id, StringComparer.Ordinal))
        {
            if (!categories.ContainsKey(item.CategoryId))
            {
                yield return $"物品「{item.Id}」的类别「{item.CategoryId}」不在册";
            }

            if (!rarities.Any(r => r.Id == item.RarityId))
            {
                yield return $"物品「{item.Id}」的稀有度「{item.RarityId}」不在册";
            }
        }
    }

    /// <summary>显示色不在色板里的档，各报一句。</summary>
    private static IEnumerable<string> ColorProblems(IReadOnlyList<ItemTier> tiers, Func<string, string?> bandOf) =>
        tiers
            .Where(t => bandOf(t.DisplayColor) is null)
            .Select(t => $"稀有度「{t.Id}」的显示色「{t.DisplayColor}」不在色板里");

    /// <summary>稀有度排序位最高那一档的几个名字彼此不许同一条色带。</summary>
    /// <remarks>
    /// 顶上那一档有两个名字，传奇与变异（工作区根 desc/物品.md 的「规则」一节）：不带品质的东西变没变异只靠框认，
    /// 框色撞了色带就认不出来（设计仓 design/物品系统.md 的「档位」一节）。其余各档不受这一条管。
    /// 不在色板里的那几档上面已经报过，这里跳过，免得同一处报两句。
    /// </remarks>
    private static IEnumerable<string> TopRarityBandProblems(IReadOnlyList<ItemTier> rarities, Func<string, string?> bandOf)
    {
        if (rarities.Count == 0)
        {
            yield break;
        }

        var topLevel = rarities.Max(r => r.SortOrder);
        var top = rarities.Where(r => r.SortOrder == topLevel && bandOf(r.DisplayColor) is not null);
        foreach (var clash in top.GroupBy(r => bandOf(r.DisplayColor)!, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            yield return $"稀有度顶上那一档的「{string.Join("」「", clash.Select(r => r.Id))}」都在色带「{clash.Key}」上 —— "
                + "那一档的几个名字只靠框色分，色带必须各不相同";
        }
    }

    /// <summary>同一级的几档共用一个基础价系数：同一级里系数不一样的，报一句。</summary>
    /// <remarks>
    /// 级是算账用的、名字是显示用的：顶上那一档的传奇与变异同级、同系数、不同名（设计仓 design/物品系统.md 的「档位」一节），
    /// 系数的出处在设计仓 design/数值模型.md 的定价那一节。
    /// </remarks>
    private static IEnumerable<string> SameLevelFactorProblems(IReadOnlyList<ItemTier> tiers) =>
        tiers
            .GroupBy(t => t.SortOrder)
            .Where(level => level.Select(t => t.BasePriceFactor).Distinct().Count() > 1)
            .Select(level => $"稀有度排序位 {level.Key} 那一级的几档基础价系数不一样（"
                + string.Join("、", level.Select(t => $"{t.Id} 是 {t.BasePriceFactor?.ToString() ?? "null"}"))
                + "）—— 同一级共用一个系数");

    /// <summary>
    /// 星数规矩自己对不对：最多不少于最少、两种星色在色板里而且不同色带、变异那一色与变异那一档的框色同一条色带。
    /// </summary>
    /// <remarks>
    /// 变没变异只靠星色与框色认（设计仓 design/物品系统.md 的「档位」一节）：两种星色撞了色带就认不出来；变异的星与变异的框
    /// desc 写的都是蓝色，一个蓝一个不蓝，就成了两种说法。没有一档标变异时，最后那一条不核。不在色板里的那一色只报不在色板里。
    /// </remarks>
    private static IEnumerable<string> StarRuleProblems(
        ItemStarRule stars, IReadOnlyList<ItemTier> rarities, Func<string, string?> bandOf)
    {
        if (stars.MaxStars < stars.MinStars)
        {
            yield return $"星数最多 {stars.MaxStars} 颗，比最少的 {stars.MinStars} 颗还少（{ItemStarRule.ContentPath}）";
        }

        var unmutated = bandOf(stars.UnmutatedColor);
        var mutated = bandOf(stars.MutatedColor);
        if (unmutated is null)
        {
            yield return $"没变异的星色「{stars.UnmutatedColor}」不在色板里（{ItemStarRule.ContentPath}）";
        }

        if (mutated is null)
        {
            yield return $"变异的星色「{stars.MutatedColor}」不在色板里（{ItemStarRule.ContentPath}）";
        }

        if (unmutated is not null && unmutated == mutated)
        {
            yield return $"两种星色「{stars.UnmutatedColor}」「{stars.MutatedColor}」都在色带「{mutated}」上 —— "
                + "变没变异只靠星色分，色带必须不同";
        }

        foreach (var marked in rarities.Where(r => r.MarksMutation))
        {
            if (mutated is not null && bandOf(marked.DisplayColor) is { } frame && frame != mutated)
            {
                yield return $"变异的星色「{stars.MutatedColor}」在色带「{mutated}」上，变异那一档「{marked.Id}」的框色"
                    + $"「{marked.DisplayColor}」却在色带「{frame}」上 —— 变异的星与框是同一种颜色，要同一条色带";
            }
        }
    }

    /// <summary>哪一档标了变异：至多一档、标在顶上那一级。</summary>
    /// <remarks>
    /// 变异出来的那一种落在哪一档，只认这个标（<see cref="ItemTier.MarksMutation"/>），不认标识。一档都没标，
    /// 只在有物品会变异时才报，那一条在 <see cref="MutationProblems"/>。
    /// </remarks>
    private static IEnumerable<string> MutationMarkProblems(IReadOnlyList<ItemTier> rarities)
    {
        var marked = rarities.Where(r => r.MarksMutation).ToList();
        if (marked.Count > 1)
        {
            yield return $"稀有度「{string.Join("」「", marked.Select(r => r.Id))}」都标了 {nameof(ItemTier.MarksMutation)} —— 变异只有一档";
        }

        if (marked.Count > 0)
        {
            var topLevel = rarities.Max(r => r.SortOrder);
            foreach (var low in marked.Where(r => r.SortOrder != topLevel))
            {
                yield return $"稀有度「{low.Id}」标了 {nameof(ItemTier.MarksMutation)}，排序位却是 {low.SortOrder}、不在顶上那一级 {topLevel} —— "
                    + "变异跟传奇同一级";
            }
        }
    }

    /// <summary>每一种物品变异了是哪一种：指到的那一种要在册、落在变异那一档、有无品质跟原来那一种一样，一种对一种。</summary>
    /// <remarks>
    /// 规则在工作区根 desc/物品.md 的「规则」一节，字段在设计仓 design/物品系统.md 的「物品定义」一节。变异出来的那一种
    /// 不会再变：落在变异那一档的写了变异了是哪一种，报一句。指到的那一种自己也写了的，不是落在这一句里，就是落在
    /// 「档不对」那一句里，所以不另报。
    /// </remarks>
    private static IEnumerable<string> MutationProblems(
        IReadOnlyDictionary<string, ItemDefinition> items, IReadOnlyList<ItemTier> rarities)
    {
        var mutationTiers = rarities.Where(r => r.MarksMutation).Select(r => r.Id).ToList();
        var mutating = items.Values.Where(i => i.MutatesIntoId is not null).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        if (mutating.Count > 0 && mutationTiers.Count == 0)
        {
            yield return $"物品「{string.Join("」「", mutating.Select(i => i.Id))}」写了变异了是哪一种，稀有度那一轴却没有一档标 "
                + $"{nameof(ItemTier.MarksMutation)} —— 变异出来的那一种落在哪一档答不出来";
        }

        foreach (var item in mutating)
        {
            if (!items.TryGetValue(item.MutatesIntoId!, out var target))
            {
                yield return $"物品「{item.Id}」的 {nameof(ItemDefinition.MutatesIntoId)}「{item.MutatesIntoId}」不在册";
                continue;
            }

            if (mutationTiers.Count > 0 && !mutationTiers.Contains(target.RarityId))
            {
                yield return $"物品「{item.Id}」变异出来的「{target.Id}」稀有度是「{target.RarityId}」—— "
                    + $"变异出来的那一种一律落在「{string.Join("」「", mutationTiers)}」那一档";
            }

            if (target.HasQuality != item.HasQuality)
            {
                yield return $"物品「{item.Id}」{QualityWord(item)}，变异出来的「{target.Id}」却{QualityWord(target)} —— "
                    + "变异出来的那一种带不带品质，跟原来那一种一样";
            }
        }

        foreach (var shared in mutating
            .GroupBy(i => i.MutatesIntoId!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            yield return $"物品「{string.Join("」「", shared.Select(i => i.Id))}」变异了都是「{shared.Key}」—— 一种对一种";
        }

        foreach (var again in items.Values
            .Where(i => i.MutatesIntoId is not null && mutationTiers.Contains(i.RarityId))
            .OrderBy(i => i.Id, StringComparer.Ordinal))
        {
            yield return $"物品「{again.Id}」落在变异那一档，又写了变异了是「{again.MutatesIntoId}」—— 变异出来的那一种不会再变，写 null";
        }
    }

    private static string QualityWord(ItemDefinition item) => item.HasQuality ? "有品质" : "声明了无品质";
}
