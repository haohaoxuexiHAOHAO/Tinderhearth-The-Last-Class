using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>一份作物素材里配了什么：给哪一种作物、生长阶段那几格与变异成熟那一格各配没配。</summary>
/// <remarks>由引擎层从作物素材读出来。规则层只看每一格配没配，看不见任何图片路径。</remarks>
/// <param name="CropId">它配给哪一种作物。</param>
/// <param name="StagesFilled">生长阶段那一组，每一项配没配，顺序即生长顺序。</param>
/// <param name="HasMutatedRipe">变异成熟那一张配没配。</param>
/// <param name="NotDrawnYet">勾没勾「暂无」：这一种作物的图还没配。勾了的那一份，那几格都要空着。</param>
public sealed record CropArtEntry(string CropId, IReadOnlyList<bool> StagesFilled, bool HasMutatedRipe, bool NotDrawnYet);

/// <summary>枯死那一张配了什么。它全部作物共用一张，配在地里那个节点上，不在每一份作物素材上。</summary>
/// <param name="HasTexture">那一张配没配。</param>
/// <param name="NotDrawnYet">勾没勾「暂无」：那一张还没配。勾了就要空着。</param>
public sealed record WitheredArtEntry(bool HasTexture, bool NotDrawnYet);

/// <summary>基地载入时那一次核对：作物素材缺哪几张、配给了谁、哪几种作物没有素材，连同共用的枯死那一张，一次全报。</summary>
/// <remarks>
/// 一次全报而不是撞到第一处就停：一种作物一份素材，全部作物一起配的时候，一处一处改、一次一次重跑，作者要来回
/// 跑很多趟。张数按那条作物自己声明的阶段数算，理由在设计仓 production/场景绘制约定.md 的「作物按它声明的阶段数交付」一节。
///
/// 变异成熟那一张只有会变异的作物才配，会不会变异读它收上来的那一样（<see cref="CropDefinition.MutatedYieldItemId"/>）。
/// 不会变异的配了也报：那一张永远显示不出来，图与数据对不上，要么数据漏写了变异，要么图配错了作物。
/// 枯死那一张全部作物共用，作者的作物图上只画了一份；它也要么配图、要么勾暂无，两样都有或都没有都报。
///
/// 两份素材配给同一种作物单独报一条：配好一份再复制、忘了改标识，是照着指南配的时候最容易出的错，而不报的话
/// 后一份会顶掉前一份，表现只是另一种作物「有定义但没有素材」，绕一圈才找得到原因。
///
/// 图还没配的那一种勾「暂无」，游戏照常起来，地里画统一的占位（口径在设计仓 production/像素绘制原则.md 的「像素基准」
/// 一节）。「暂无」要显式勾、整份一起勾：作者从素材表上一次框一整行，不会只框半种。勾了暂无又配了图也报，理由与
/// 物品图标那一条相同（<see cref="ItemIconCheck"/>）。
/// </remarks>
public static class CropArtCheck
{
    /// <summary>
    /// 核全部作物素材与共用的枯死那一张。全对返回空表；顺序先是枯死那一张，再按素材在那一组里的序号，最后是没有素材的那几种。
    /// </summary>
    /// <param name="crops">已载入的全部作物定义。</param>
    /// <param name="items">在册的物品：作物会不会变异读它收上来的那一样。</param>
    /// <param name="arts">那一组作物素材，顺序与检查器里一致；空着的那一项是 <c>null</c>。</param>
    /// <param name="withered">共用的枯死那一张配了什么。</param>
    public static IReadOnlyList<string> Problems(
        IEnumerable<CropDefinition> crops, ItemCatalog items, IReadOnlyList<CropArtEntry?> arts, WitheredArtEntry withered)
    {
        ArgumentNullException.ThrowIfNull(crops);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(arts);
        ArgumentNullException.ThrowIfNull(withered);

        var byId = crops.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var problems = new List<string>();
        if (WitheredProblem(withered) is { } witheredProblem)
        {
            problems.Add(witheredProblem);
        }

        var firstIndexOf = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var index = 0; index < arts.Count; index++)
        {
            if (arts[index] is not { } art)
            {
                problems.Add($"Crop Arts 第 {index} 项（从 0 数）是空的");
                continue;
            }

            if (!firstIndexOf.TryAdd(art.CropId, index))
            {
                problems.Add($"Crop Arts 第 {firstIndexOf[art.CropId]} 项与第 {index} 项（从 0 数）都配给了作物「{art.CropId}」"
                    + " —— 复制出来的那一份多半没改 Crop Id");
            }

            if (!byId.TryGetValue(art.CropId, out var crop))
            {
                problems.Add($"素材配的作物「{art.CropId}」没有对应的作物定义 —— 标识要与作物定义里的 id 逐字符一致");
                continue;
            }

            if (art.NotDrawnYet)
            {
                if (art.StagesFilled.Any(filled => filled) || art.HasMutatedRipe)
                {
                    problems.Add($"作物「{art.CropId}」勾了 Not Drawn Yet（暂无），又配了图 —— "
                        + "图配好了就去掉暂无，还没配就把那几格清空");
                }

                continue;
            }

            problems.AddRange(ProblemsOf(art, crop, crop.MutatedYieldItemId(items)));
        }

        var missing = byId.Keys.Where(id => !firstIndexOf.ContainsKey(id)).Order(StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            problems.Add($"这几种作物有定义但没有素材：{string.Join("、", missing)} —— 每一种都要在 Crop Arts 里配一份");
        }

        return problems;
    }

    /// <summary>那一组里还是「暂无」的那几种，按标识排、不重复。启动日志照它列出还剩哪几种没配。</summary>
    /// <param name="arts">那一组作物素材；空着的那一项是 <c>null</c>，不算。</param>
    public static IReadOnlyList<string> NotDrawnYet(IReadOnlyList<CropArtEntry?> arts)
    {
        ArgumentNullException.ThrowIfNull(arts);
        return [.. arts.OfType<CropArtEntry>()
            .Where(art => art.NotDrawnYet)
            .Select(art => art.CropId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>共用的枯死那一张：要么配图、要么勾暂无，两样都有或都没有各报一句，写清两条出路。</summary>
    private static string? WitheredProblem(WitheredArtEntry withered) => withered switch
    {
        { NotDrawnYet: true, HasTexture: true } =>
            "勾了 Withered Not Drawn Yet（枯死那一张暂无），又配了 Withered Texture —— 图配好了就去掉暂无，还没配就把 Withered Texture 清空",
        { NotDrawnYet: false, HasTexture: false } =>
            "Withered Texture 是空的 —— 枯死那一张全部作物共用、只配这一处，还没配就勾上 Withered Not Drawn Yet（暂无）",
        _ => null,
    };

    /// <summary>一份没勾暂无的作物素材：生长阶段的张数、每一格，再看变异成熟那一张该不该有。</summary>
    /// <param name="mutatedInto">它收上来的那一样变异了是哪一种；不会变异是 <c>null</c>。</param>
    private static IEnumerable<string> ProblemsOf(CropArtEntry art, CropDefinition crop, string? mutatedInto)
    {
        if (art.StagesFilled.Count != crop.StageCount)
        {
            yield return $"作物「{crop.Id}」声明了 {crop.StageCount} 个阶段（{crop.StageDays.Count} 个计时阶段加成熟），"
                + $"所以生长阶段那一组（Stage Textures）要有 {crop.StageCount} 张，实际 {art.StagesFilled.Count} 张";
        }

        for (var stage = 0; stage < art.StagesFilled.Count; stage++)
        {
            if (!art.StagesFilled[stage])
            {
                yield return $"作物「{crop.Id}」的第 {stage} 阶段那一张是空的（阶段从 0 起算，第 {crop.RipeStage} 阶段是成熟）";
            }
        }

        if (mutatedInto is not null && !art.HasMutatedRipe)
        {
            yield return $"作物「{crop.Id}」缺变异成熟那一张（Mutated Ripe Texture）—— 它的收成「{crop.YieldItemId}」会变异成"
                + $"「{mutatedInto}」，变了的那一株待收时显示它";
        }
        else if (mutatedInto is null && art.HasMutatedRipe)
        {
            yield return $"作物「{crop.Id}」不会变异（收成「{crop.YieldItemId}」写的是不会变异），却配了变异成熟那一张（Mutated Ripe Texture）"
                + " —— 那一张显示不出来：作物该变异就去改收成那一份的 mutatesIntoId，不该就把这一格清空";
        }
    }
}
