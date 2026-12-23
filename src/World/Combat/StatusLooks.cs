using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 状态的样子那一套：每种冒粒子的状态一份，回 HP、回 MP 那一阵各一份，加上几样共用的。两个讨伐场景的根接同一份
/// （<c>res://assets/self-drawn/battle_fx/status_looks.tres</c>）。
/// </summary>
[Tool]
[GlobalClass]
public partial class StatusLooks : Resource
{
    /// <summary>每种冒粒子的状态一份，冒粒子的每一种都要有。</summary>
    [Export]
    public StatusLook[] Looks { get; set; } = [];

    /// <summary>回 HP 那一阵。</summary>
    [Export]
    public StatusLook? HpRegen { get; set; }

    /// <summary>回 MP 那一阵。</summary>
    [Export]
    public StatusLook? MpRegen { get; set; }

    /// <summary>同时挂几种时，隔几秒换下一种。</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public double RotateSeconds { get; set; }

    /// <summary>自然回复那一阵新冒几秒，冒出来的照常飘完。</summary>
    [Export(PropertyHint.Range, "0,3,0.05")]
    public double BurstSeconds { get; set; }

    /// <summary>撒的范围比他那张图左右各宽几像素。</summary>
    [Export(PropertyHint.Range, "0,16,1")]
    public int SideMargin { get; set; }

    /// <summary>比他头顶高出几像素：往上飘的从这里飘出去。</summary>
    [Export(PropertyHint.Range, "0,32,1")]
    public int TopMargin { get; set; }

    /// <summary>比他脚底低几像素：脚下的藤蔓画在这里。</summary>
    [Export(PropertyHint.Range, "0,16,1")]
    public int BottomMargin { get; set; }

    /// <summary>头顶那一块的记号，上沿在蓝条下沿往下几像素：0 就是贴着蓝条，记号整个在血条下面。</summary>
    [Export(PropertyHint.Range, "0,16,1")]
    public int HeadDrop { get; set; }

    /// <summary>掉血那四种生效那一下的触发图，一种一份（<see cref="StatusTriggerArt"/>），四种都要有。</summary>
    [ExportGroup("生效那一下")]
    [Export]
    public StatusTriggerArt[] Triggers { get; set; } = [];

    /// <summary>触发图弹出来要几秒（一倍速时；倍速越快越短）。</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public double TriggerPopSeconds { get; set; }

    /// <summary>触发图停住几秒。</summary>
    [Export(PropertyHint.Range, "0,3,0.05")]
    public double TriggerShowSeconds { get; set; }

    /// <summary>触发图淡掉要几秒。</summary>
    [Export(PropertyHint.Range, "0,2,0.05")]
    public double TriggerFadeSeconds { get; set; }

    /// <summary>轻的那两档，图都出完之后镜头再停几秒才拉回。</summary>
    [Export(PropertyHint.Range, "0,3,0.05")]
    public double LightHoldSeconds { get; set; }

    /// <summary>重的那两档，图都出完之后镜头再停几秒才拉回：比轻的停得久。</summary>
    [Export(PropertyHint.Range, "0,3,0.05")]
    public double HeavyHoldSeconds { get; set; }

    /// <summary>拉回原来的大小之后再停几秒才接着播：两个人的生效那一下挨着时，看得出中间拉回过。</summary>
    [Export(PropertyHint.Range, "0,1,0.05")]
    public double ReturnHoldSeconds { get; set; }

    /// <summary>共用的那几格交给规则层。</summary>
    public StatusLookSettings Settings => new(RotateSeconds, BurstSeconds, SideMargin, TopMargin, BottomMargin, HeadDrop);

    /// <summary>这一套哪几处不对，一处一行；全对是空的。</summary>
    public IReadOnlyList<string> Problems(IReadOnlyDictionary<string, PixelColor> palette) =>
    [
        .. StatusLookCheck.Problems([.. Looks.Select(look => look?.ToSpec())], HpRegen?.ToSpec(), MpRegen?.ToSpec(), Settings, palette),
        .. TriggerProblems(),
    ];

    /// <summary>这一种掉血状态的触发图那一份；没配是 <c>null</c>。</summary>
    public StatusTriggerArt? TriggerOf(string statusId) => Triggers.FirstOrDefault(art => art?.StatusId == statusId);

    private IEnumerable<string> TriggerProblems()
    {
        for (var i = 0; i < Triggers.Length; i++)
        {
            if (Triggers[i] is not { } art)
            {
                yield return $"Triggers 第 {i} 项（从 0 数）是空的";
                continue;
            }

            if (!Rules.Combat.CombatStatusIds.Draining.Contains(art.StatusId))
            {
                yield return $"Triggers 第 {i} 项配的「{art.StatusId}」不是掉血的那几种 —— 只有 burn、bleed、poison、paralysis 有触发图";
            }

            foreach (var problem in art.Problems())
            {
                yield return problem;
            }
        }

        foreach (var id in Rules.Combat.CombatStatusIds.Draining.Order(StringComparer.Ordinal).Where(id => TriggerOf(id) is null))
        {
            yield return $"「{id}」没有触发图 —— 在 Triggers 里给它配一份，还没画就勾暂无";
        }

        double[] seconds = [TriggerPopSeconds, TriggerShowSeconds, TriggerFadeSeconds, LightHoldSeconds, HeavyHoldSeconds, ReturnHoldSeconds];
        if (seconds.Any(value => !(double.IsFinite(value) && value > 0)))
        {
            yield return "生效那一下那几个秒数（Trigger Pop、Show、Fade Seconds 与 Light、Heavy、Return Hold Seconds）都要为正";
        }
        else if (HeavyHoldSeconds < LightHoldSeconds)
        {
            yield return "Heavy Hold Seconds 比 Light Hold Seconds 还短 —— 重的要停得更久";
        }
    }

    /// <summary>这一种状态的样子；没配是 <c>null</c>。</summary>
    public StatusLook? Of(string statusId) => Looks.FirstOrDefault(look => look?.StatusId == statusId);
}
