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

    /// <summary>头顶那一块的记号，中心在头顶往下几像素：记号整个在血条下面。</summary>
    [Export(PropertyHint.Range, "0,16,1")]
    public int HeadDrop { get; set; }

    /// <summary>共用的那几格交给规则层。</summary>
    public StatusLookSettings Settings => new(RotateSeconds, BurstSeconds, SideMargin, TopMargin, BottomMargin, HeadDrop);

    /// <summary>这一套哪几处不对，一处一行；全对是空的。</summary>
    public IReadOnlyList<string> Problems(IReadOnlyDictionary<string, PixelColor> palette) =>
        StatusLookCheck.Problems([.. Looks.Select(look => look?.ToSpec())], HpRegen?.ToSpec(), MpRegen?.ToSpec(), Settings, palette);

    /// <summary>这一种状态的样子；没配是 <c>null</c>。</summary>
    public StatusLook? Of(string statusId) => Looks.FirstOrDefault(look => look?.StatusId == statusId);
}
