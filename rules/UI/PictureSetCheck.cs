namespace Tinderhearth.Rules.UI;

/// <summary>「一样东西一张图」的那一组资源叫什么、每一格叫什么，报错时照检查器里的名字说。</summary>
/// <param name="What">配的是哪一类东西，例如「状态」「角色」。</param>
/// <param name="ListName">那一组在检查器里叫什么，例如 Status Icons。</param>
/// <param name="IdField">每一份上写标识的那一格，例如 Status Id。</param>
/// <param name="PictureField">每一份上放图的那一格，例如 Icon。</param>
public sealed record PictureSet(string What, string ListName, string IdField, string PictureField);

/// <summary>一份图片资源里配了什么：给哪一样、那张图多大、勾没勾「暂无」。由引擎层从资源读出来，规则层看不见图片路径。</summary>
/// <param name="Id">它配给哪一样，照那一样的标识写。</param>
/// <param name="Picture">那张图的像素尺寸；没配是 <c>null</c>。</param>
/// <param name="NotDrawnYet">勾没勾「暂无」：图还没画。勾了的那一份，图那一格要空着。</param>
public sealed record PictureEntry(string Id, PixelSize? Picture, bool NotDrawnYet);

/// <summary>
/// 一样东西一张图的那一组资源（状态小图标、小头像）：载入时那一次核对，一次全报、一行一处。
/// </summary>
/// <remarks>
/// 与物品图标同一个做法（<see cref="Economy.ItemIconCheck"/>）：资源上写它配给哪一样，内容定义上没有这一格，所以缺不缺、重不重、
/// 多大只能从那一组资源里读出来。图还没画的那一样勾「暂无」，游戏照常起来、写那一样名字的第一个字（<see cref="IconPlaceholder"/>）；
/// 「暂无」要显式勾，空着与漏填长得一样，所以什么都没写照旧报（设计仓 production/像素绘制原则.md 的「像素基准」一节）。
/// 勾了暂无又配了图也报：图画好了却忘了去掉暂无，照旧写字、那张图白配，而那不报错。
///
/// 两份配给同一样的各报一行、点名两份的序号：不报的话后一份悄悄顶掉前一份，而出来的那一条错怪的是另一样。
/// </remarks>
public static class PictureSetCheck
{
    /// <summary>核那一组资源。全对返回空表；顺序先按资源在那一组里的序号，最后是没有图的那几样。</summary>
    /// <param name="set">那一组叫什么、每一格叫什么。</param>
    /// <param name="entries">那一组资源，顺序与检查器里一致；空着的那一项是 <c>null</c>。</param>
    /// <param name="knownIds">在册的全部标识：配给册外的那一份报错。</param>
    /// <param name="requiredIds">一定要有图的那几样，要在 <paramref name="knownIds"/> 里。</param>
    /// <param name="expected">每一张图应当多大。</param>
    public static IReadOnlyList<string> Problems(
        PictureSet set,
        IReadOnlyList<PictureEntry?> entries,
        IReadOnlyCollection<string> knownIds,
        IReadOnlyCollection<string> requiredIds,
        PixelSize expected)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(knownIds);
        ArgumentNullException.ThrowIfNull(requiredIds);

        var problems = new List<string>();
        var firstIndexOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < entries.Count; index++)
        {
            if (entries[index] is not { } entry)
            {
                problems.Add($"{set.ListName} 第 {index} 项（从 0 数）是空的");
                continue;
            }

            if (!firstIndexOf.TryAdd(entry.Id, index))
            {
                problems.Add($"{set.ListName} 第 {firstIndexOf[entry.Id]} 项与第 {index} 项（从 0 数）都配给了{set.What}「{entry.Id}」"
                    + $" —— 复制出来的那一份多半没改 {set.IdField}");
            }

            if (!knownIds.Contains(entry.Id))
            {
                problems.Add($"{set.ListName} 第 {index} 项配的{set.What}「{entry.Id}」不在册 —— {set.IdField} 要与那份定义里的标识逐字符一致");
                continue;
            }

            if (ProblemOf(set, entry, expected) is { } problem)
            {
                problems.Add(problem);
            }
        }

        problems.AddRange(requiredIds
            .Where(id => !firstIndexOf.ContainsKey(id))
            .Order(StringComparer.Ordinal)
            .Select(id => $"{set.What}「{id}」没有图 —— 在 {set.ListName} 里给它配一份"));
        return problems;
    }

    /// <summary>那一组里还是「暂无」的那几样，按标识排、不重复。启动日志照它列出还剩哪几样没画。</summary>
    public static IReadOnlyList<string> NotDrawnYet(IReadOnlyList<PictureEntry?> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return [.. entries.OfType<PictureEntry>()
            .Where(entry => entry.NotDrawnYet)
            .Select(entry => entry.Id)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    private static string? ProblemOf(PictureSet set, PictureEntry entry, PixelSize expected) => entry switch
    {
        { NotDrawnYet: true, Picture: not null } =>
            $"{set.What}「{entry.Id}」勾了 Not Drawn Yet（暂无），又配了 {set.PictureField} —— "
                + $"图画好了就去掉暂无，还没画就把 {set.PictureField} 清空",
        { NotDrawnYet: true } => null,
        { Picture: null } => $"{set.What}「{entry.Id}」的 {set.PictureField} 是空的 —— 还没画就勾上 Not Drawn Yet（暂无）",
        { Picture: { } size } when size != expected =>
            $"{set.What}「{entry.Id}」的 {set.PictureField} 应当正好 {expected}，实际 {size}",
        _ => null,
    };
}
