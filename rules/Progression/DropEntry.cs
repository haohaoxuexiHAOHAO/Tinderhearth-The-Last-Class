namespace Tinderhearth.Rules.Progression;

/// <summary>角色定义上的一条掉落：打死他时掉哪一样、几颗星、几成几率、掉几件。</summary>
/// <remarks>
/// 规则在工作区根 desc/战斗规则.md 的「东西归谁」与 desc/物品.md 的「变异」：几颗星照写的给、不掷，掷的只有掉不掉与变不变异。
/// 每一格都用 <c>required</c>，缺了载入被拒；写得对不对在 <see cref="Problems"/> 里一次核完，不在各格自己核：
/// 物品在不在册、星数对不对要读物品那一侧，各格自己核的话，写错几处要改一处、重跑一次才看见下一处。
/// </remarks>
public sealed record DropEntry
{
    /// <summary>掉哪一样，写物品的标识。</summary>
    public required string ItemId { get; init; }

    /// <summary>几颗星：带品质的写星数范围里的一个数，不带品质的写 <c>null</c>。</summary>
    public required int? Stars { get; init; }

    /// <summary>这一条掉不掉的几率：大于 0、不大于 1，写小数，0.5 就是一半一半，1 是一定掉。</summary>
    public required double Chance { get; init; }

    /// <summary>掉几件，至少 1。</summary>
    public required int Count { get; init; }

    /// <summary>
    /// 这几份角色定义上写的掉落对不对：每一条的物品在册、星数照那一样的声明、几率与件数在范围里，一行一处，全对是空的。
    /// </summary>
    /// <param name="characters">要核的角色定义。</param>
    /// <param name="items">在册的物品。</param>
    public static IReadOnlyList<string> Problems(IEnumerable<CharacterDefinition> characters, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(items);

        var problems = new List<string>();
        foreach (var character in characters.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            for (var i = 0; i < character.Drops.Count; i++)
            {
                var at = $"角色 {character.Id} 的掉落第 {i + 1} 条";
                if (character.Drops[i] is not { } drop)
                {
                    problems.Add($"{at}是空的：没有就把它删掉");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(drop.ItemId))
                {
                    problems.Add($"{at}没写掉哪一样（{nameof(ItemId)}）");
                }
                else if (items.StarsProblem(drop.ItemId, drop.Stars) is { } stars)
                {
                    problems.Add($"{at}：{stars}");
                }

                if (!double.IsFinite(drop.Chance) || drop.Chance <= 0 || drop.Chance > 1)
                {
                    problems.Add($"{at}的几率是 {drop.Chance}：要大于 0、不大于 1，写小数，1 是一定掉");
                }

                if (drop.Count < 1)
                {
                    problems.Add($"{at}掉 {drop.Count} 件：至少 1 件");
                }
            }
        }

        return problems;
    }

    /// <summary>照 <see cref="Problems"/> 核，有不对的当场抛，一次全报。</summary>
    public static void RequireValid(IEnumerable<CharacterDefinition> characters, ItemCatalog items)
    {
        var problems = Problems(characters, items);
        if (problems.Count > 0)
        {
            throw new InvalidDataException($"角色定义上写的掉落有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
        }
    }
}
