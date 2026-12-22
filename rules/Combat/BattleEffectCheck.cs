using System.Globalization;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>一组特效资源叫什么、每一份上写标识的那一格叫什么、那一段该一直播还是播一遍，报错时照检查器里的名字说。</summary>
/// <param name="What">配的是哪一类东西：技能或状态。</param>
/// <param name="ListName">那一组在检查器里叫什么，例如 Skill Effects。</param>
/// <param name="IdField">每一份上写标识的那一格，例如 Skill Id。</param>
/// <param name="Loops">那一段该不该一直播：状态特效挂着时一直播，技能特效播一遍就收。</param>
public sealed record BattleEffectSet(string What, string ListName, string IdField, bool Loops);

/// <summary>
/// 一份特效资源里配了什么：给哪一样、画在身前还是身后、叠上别人时多不透明、放没放帧动画、那一份里几段、那一段开没开 Loop、
/// 每秒几帧、每一帧多大。由引擎层从资源读出来，规则层看不见图。
/// </summary>
/// <param name="Id">它配给哪一样，照那一样的标识写。</param>
/// <param name="Layer">画在那个人身前还是身后。</param>
/// <param name="OverlapAlpha">叠上别人时整段的不透明度（<see cref="BattleEffectLayout.Opacity"/>）。</param>
/// <param name="HasFrames">放没放 SpriteFrames。</param>
/// <param name="Animations">那一份 SpriteFrames 里有几段动画。</param>
/// <param name="Loops">那一段开没开 Loop；不是恰好一段时不看它。</param>
/// <param name="Speed">那一段每秒几帧；不是恰好一段时不看它。</param>
/// <param name="FrameSizes">那一段每一帧多大，照先后；空着的那一帧是 <c>null</c>。不是恰好一段时是空表。</param>
public sealed record WiredEffect(
    string Id,
    EffectLayer Layer,
    double OverlapAlpha,
    bool HasFrames,
    int Animations,
    bool Loops,
    double Speed,
    IReadOnlyList<PixelSize?> FrameSizes);

/// <summary>
/// 讨伐时那两组特效资源（技能特效、状态特效）的载入核对：一次全报、一行一处。
/// </summary>
/// <remarks>
/// 与图标那几组同一个做法（<see cref="PictureSetCheck"/>）：资源上写它配给哪一样，技能与状态那边没有这一格，所以缺不缺、
/// 重不重只能从那一组资源里读出来。不同的是特效可以不配：没配的那一样不播（凝聚屏障就不配技能特效，放完身上挂着「屏障」，
/// 播的是那个状态的特效），所以这里不报「没有特效」，配了哪几样由启动日志列出来。
///
/// 每一帧要一样大：特效摆在那个人身子正中，照第一帧的大小算偏移，后面哪一帧大小不同，播到它时就跳一下，而那不报错。
/// 技能特效播完才接着播下一样，开着循环（Linear 或 Pingpong）就播不完；状态特效不开循环，播一遍就停在最后一帧。这两样也在这里报。
/// </remarks>
public static class BattleEffectCheck
{
    /// <summary>核那一组资源。全对返回空表；顺序照资源在那一组里的序号。</summary>
    /// <param name="set">那一组叫什么、每一格叫什么、该不该一直播。</param>
    /// <param name="entries">那一组资源，顺序与检查器里一致；空着的那一项是 <c>null</c>。</param>
    /// <param name="knownIds">在册的全部标识：配给册外的那一份报错。</param>
    public static IReadOnlyList<string> Problems(
        BattleEffectSet set,
        IReadOnlyList<WiredEffect?> entries,
        IReadOnlyCollection<string> knownIds)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(knownIds);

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

            problems.AddRange(ProblemsOf(set, entry));
        }

        return problems;
    }

    /// <summary>那一组里配了特效的那几样，按标识排、不重复。启动日志照它列出配了哪几样。</summary>
    public static IReadOnlyList<string> Configured(IReadOnlyList<WiredEffect?> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return [.. entries.OfType<WiredEffect>().Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> ProblemsOf(BattleEffectSet set, WiredEffect entry)
    {
        var who = $"{set.What}「{entry.Id}」那一份";
        if (entry.Layer is not (EffectLayer.Behind or EffectLayer.Front))
        {
            yield return $"{who}的 Layer 没选 —— 选 Behind（画在这个人身后，同一行的人挡着它）或 Front（盖在他与同一行的人身上）";
        }

        // 不是 0 到 1 之间的报：没填是 0，叠上别人就整段看不见了，而那不报错。
        if (!(entry.OverlapAlpha > 0 && entry.OverlapAlpha <= 1))
        {
            yield return $"{who}的 Overlap Alpha 是 {entry.OverlapAlpha.ToString(CultureInfo.InvariantCulture)}"
                + " —— 填大于 0、不大于 1 的数：叠上别人时整段淡成这么不透明，填 1 就不变淡";
        }

        if (!entry.HasFrames)
        {
            yield return $"{who}没放 Frames —— 放一份 SpriteFrames，里面一段帧动画";
            yield break;
        }

        if (entry.Animations != 1)
        {
            yield return $"{who}的 Frames 里有 {entry.Animations} 段动画 —— 只放一段";
            yield break;
        }

        if (entry.FrameSizes.Count == 0)
        {
            yield return $"{who}的那一段一帧都没有";
            yield break;
        }

        // 大小不一样的只报头一处：一帧大小不对的，往后几帧多半跟着不对，一处说清就够改了。
        (int Frame, PixelSize Size)? first = null;
        var oddReported = false;
        for (var frame = 0; frame < entry.FrameSizes.Count; frame++)
        {
            if (entry.FrameSizes[frame] is not { } size)
            {
                yield return $"{who}的第 {frame} 帧（从 0 数）是空的";
                continue;
            }

            first ??= (frame, size);
            if (!oddReported && size != first.Value.Size)
            {
                oddReported = true;
                yield return $"{who}的每一帧要一样大：第 {first.Value.Frame} 帧是 {first.Value.Size}，第 {frame} 帧是 {size}（都从 0 数）";
            }
        }

        if (entry.Loops != set.Loops)
        {
            yield return set.Loops
                ? $"{who}的那一段没开 Loop —— {set.What}特效挂着时一直播，在 SpriteFrames 那一栏里把循环打开（Linear 或 Pingpong）"
                : $"{who}的那一段开着 Loop —— {set.What}特效播一遍就收，在 SpriteFrames 那一栏里把循环关掉（None）";
        }

        if (!double.IsFinite(entry.Speed) || entry.Speed <= 0)
        {
            yield return $"{who}的那一段每秒 {entry.Speed} 帧 —— 要大于 0";
        }
    }
}
