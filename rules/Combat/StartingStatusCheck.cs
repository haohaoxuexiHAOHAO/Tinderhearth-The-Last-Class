using System.Globalization;
using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>站位上配的一条开打时挂着的状态，照检查器里填的原样，还没核。</summary>
/// <param name="StatusId">挂哪个状态，写状态的标识，例如 burn。</param>
/// <param name="Layers">几层，至少 1。</param>
/// <param name="Turns">几回合，至少 1：他自己的回合结束时减 1。</param>
/// <param name="PerLayer">每层的数，要为正：「标记」是每层降多少闪避率（0.1 就是 10%），掉血那四种是每层扣几点 HP。</param>
public sealed record StartingStatusEntry(string StatusId, int Layers, int Turns, double PerLayer);

/// <summary>
/// 站位上配的开打时挂着的状态哪几条填得不对，一次全报（<see cref="StartingPosition.Statuses"/>）；全对就换成规则层挂状态的那一份。
/// </summary>
/// <remarks>
/// 检查器里填的一条一条交过来，先在这里核：直接拿去造 <see cref="StatusApplication"/> 的话，第一处不对就抛，后面的看不见。
/// 挂不挂得上（是不是按层数记的那几个）由 <see cref="BattleRoom"/> 一起判，这里也判一次，出征前那一道核就不用等挂上场景。
/// </remarks>
public static class StartingStatusCheck
{
    /// <summary>这一个站位配的哪几条不对，一条一行；全对是空的。</summary>
    /// <param name="spot">报错里写的「哪一个站位」，例如节点名。</param>
    /// <param name="entries">那几条，照检查器里的先后；空着没填的一条是 <c>null</c>。</param>
    public static IReadOnlyList<string> Problems(string spot, IReadOnlyList<StartingStatusEntry?> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spot);
        ArgumentNullException.ThrowIfNull(entries);
        var problems = new List<string>();
        for (var i = 0; i < entries.Count; i++)
        {
            var where = $"站位 {spot} 开打时挂着的状态第 {i + 1} 条";
            if (entries[i] is not { } entry)
            {
                problems.Add($"{where}是空的 —— 新建一份填上，或者把这一条删掉");
                continue;
            }

            if (!CombatStatusIds.Stacking.Contains(entry.StatusId))
            {
                problems.Add($"{where}写的「{entry.StatusId}」挂不上 —— 开打时挂得上的只有 "
                    + string.Join("、", CombatStatusIds.Stacking.Order(StringComparer.Ordinal)));
            }

            if (entry.Layers < 1)
            {
                problems.Add($"{where}的几层（Layers）要至少 1，现在是 {entry.Layers}");
            }

            if (entry.Turns < 1)
            {
                problems.Add($"{where}的几回合（Turns）要至少 1，现在是 {entry.Turns}");
            }

            if (!(double.IsFinite(entry.PerLayer) && entry.PerLayer > 0))
            {
                problems.Add($"{where}的每层的数（Per Layer）要为正，现在是 {entry.PerLayer.ToString(CultureInfo.InvariantCulture)}");
            }
        }

        return problems;
    }

    /// <summary>核过的那几条换成规则层挂状态的那一份，照先后。先拿 <see cref="Problems"/> 核，不对的交进来当场抛。</summary>
    public static IReadOnlyList<StatusApplication> Applications(IReadOnlyList<StartingStatusEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return
        [
            .. entries.Select(entry => new StatusApplication
            {
                StatusId = entry.StatusId,
                Layers = entry.Layers,
                Turns = entry.Turns,
                PerLayer = entry.PerLayer,
            }),
        ];
    }
}
