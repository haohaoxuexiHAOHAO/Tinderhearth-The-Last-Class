using Godot;
using Tinderhearth.Rules.Combat;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 站位上配的一条开打时挂着的状态：作者在讨伐那一间屋里给站着的人配，开打那一刻挂上，用来看状态的效果与样子。
/// 在检查器里一个站位的 Starting Statuses 下面新建，一条一份。
/// </summary>
/// <remarks>
/// 只收按层数记的那几个（标记与掉血那四种），哪一条填得不对开打时一次全报（<see cref="StartingStatusCheck"/>）。
/// 带 <c>[Tool]</c>：站位在编辑器里预览样子时要读它，工具脚本导出的自定义资源也要带（CONVENTIONS.md 的「工具脚本」）。
/// </remarks>
[Tool]
[GlobalClass]
public partial class StartingStatus : Resource
{
    /// <summary>挂哪个状态，写状态的标识（工作区根 desc/状态.md 的「标识」那一列），例如 burn。</summary>
    [Export]
    public string StatusId { get; set; } = "";

    /// <summary>几层，至少 1。掉血那几种按层数分档：1–5 层第 1 档，6–10 层第 2 档，11–15 层第 3 档，16 层以上第 4 档。</summary>
    [Export(PropertyHint.Range, "0,999,1")]
    public int Layers { get; set; }

    /// <summary>几回合，至少 1：他自己的回合结束时减 1，到 0 解除。</summary>
    [Export(PropertyHint.Range, "0,99,1")]
    public int Turns { get; set; }

    /// <summary>每层的数，要为正：「标记」是每层降多少闪避率（0.1 就是 10%），掉血那四种是每层扣几点 HP。</summary>
    [Export]
    public double PerLayer { get; set; }

    /// <summary>照检查器里填的原样交给规则层核。</summary>
    public StartingStatusEntry ToEntry() => new(StatusId, Layers, Turns, PerLayer);
}
