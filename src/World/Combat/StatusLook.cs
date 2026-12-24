using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 一种状态挂着时身边冒的小点长什么样：怎么动、冒在哪一块、一颗什么样子、颜色、多密、飘多快。由着色器照游戏的像素格画
/// （<see cref="StatusParticles"/>），不画素材。在 Godot 里存成 .tres，一种状态一份，作者在检查器里调。
/// </summary>
/// <remarks>
/// 起步的那几份照工作区根 desc/战斗规则.md「状态在身上的样子」那张粒子表写，看了再调。颜色写色板里那一项的名字，
/// 不在色板里的载入时被拒（<see cref="StatusLookCheck"/>）。带 <c>[Tool]</c>：编辑器里预览时要读它。
/// </remarks>
[Tool]
[GlobalClass]
public partial class StatusLook : Resource
{
    /// <summary>它配的是哪一种状态，写状态的标识，例如 burn。自然回复那两份空着。</summary>
    [Export]
    public string StatusId { get; set; } = "";

    /// <summary>怎么动。</summary>
    [Export]
    public StatusMotion Motion { get; set; }

    /// <summary>冒在哪一块。</summary>
    [Export]
    public StatusArea Area { get; set; }

    /// <summary>一颗什么样子。</summary>
    [Export]
    public StatusShape Shape { get; set; }

    /// <summary>画在人身后还是身前：身后的碰到人就被他挡住，于是只看得见轮廓边上那一圈。</summary>
    [Export]
    public EffectLayer Layer { get; set; }

    /// <summary>
    /// 颜色，写色板里那一项的名字，一到四个，例如 flame 2：飘的、落的、闪的一颗从出生到消失照先后一档一档换；
    /// 转的、不动的、长出来的一颗一个，轮着取。
    /// </summary>
    [Export]
    public string[] Colors { get; set; } = [];

    /// <summary>一层时同时冒几颗，至少 1；火苗窜（Lick）的一颗是一簇火苗，带两点火星。</summary>
    [Export(PropertyHint.Range, "0,32,1")]
    public int CountAtOneLayer { get; set; }

    /// <summary>每多一层多几颗，小数照算；不叠层的状态填 0。</summary>
    [Export(PropertyHint.Range, "0,8,0.05")]
    public double CountPerLayer { get; set; }

    /// <summary>最多几颗，1 到 32；火苗窜最多 10 簇（一簇连火星占三颗）。</summary>
    [Export(PropertyHint.Range, "0,32,1")]
    public int CountMax { get; set; }

    /// <summary>一颗从出生到消失几秒。</summary>
    [Export(PropertyHint.Range, "0,5,0.05")]
    public double LifetimeSeconds { get; set; }

    /// <summary>
    /// 多快：飘、落、横着飘是每秒几像素，转是每秒几圈，闪是一秒闪几回；火苗窜是火星每秒往上飘几像素，冒泡是毒泡每秒往上飘几像素，
    /// 滴是往下掉的加速度（每秒每秒几像素，越大掉得越快，可以填过 64）；框角是一秒在暗、亮之间来回几趟。
    /// </summary>
    [Export(PropertyHint.Range, "0,64,0.1,or_greater")]
    public double Speed { get; set; }

    /// <summary>一个点的边长，1 到 3 像素；记号的大小是定的，不看它。</summary>
    [Export(PropertyHint.Range, "0,3,1")]
    public int Size { get; set; }

    /// <summary>照检查器里填的原样交给规则层核。</summary>
    public StatusLookSpec ToSpec() =>
        new(StatusId, Motion, Area, Shape, Layer, [.. Colors], CountAtOneLayer, CountPerLayer, CountMax, LifetimeSeconds, Speed, Size);
}
