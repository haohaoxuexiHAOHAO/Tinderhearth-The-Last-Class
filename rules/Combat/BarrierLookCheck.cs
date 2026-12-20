using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>护罩那一份材质，由引擎层读出来：放了没有、是不是着色器材质，着色器里每个颜色参数与每个数的参数填了什么。</summary>
/// <param name="State">放了没有、是不是着色器材质。</param>
/// <param name="Colours">每个颜色参数：名字 → 材质里填的颜色；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
/// <param name="Numbers">每个数的参数：名字 → 材质里填的数；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
public sealed record WiredBarrierLook(
    LookState State, IReadOnlyDictionary<string, PixelColor?> Colours, IReadOnlyDictionary<string, double?> Numbers);

/// <summary>
/// 挂着「屏障」的人身上那一层护罩用的材质对不对：开打时核一次，出征时出发那一下也核，几处不对一次全报。
/// 着色器在代码仓 <c>src/World/Combat/barrier_shield.gdshader</c>，颜色、半径与快慢填在材质里，作者在检查器里调。
/// </summary>
/// <remarks>
/// 填了色板以外的颜色，护罩上就多出一种色板外的颜色，在 Godot 里看不出是哪一格填错了；弧离中心多远不是正的、离脚底多高是负的，
/// 画护罩的那一块方框就摆不对。别的数（弧多长、亮光多快多长）不核：填 0 是关掉那一样，看得见。
/// </remarks>
public static class BarrierLookCheck
{
    /// <summary>弧离护罩中心多远（像素）那一格在着色器里叫什么：画护罩的那一块方框照它定大小。</summary>
    public const string RadiusUniform = "radius";

    /// <summary>护罩中心离脚底多高（像素）那一格在着色器里叫什么：画护罩的那一块方框照它摆。</summary>
    public const string CenterHeightUniform = "center_height";

    /// <summary>核那一份材质。全对返回空表。</summary>
    /// <param name="field">检查器里那一格叫什么，报错时照它说。</param>
    /// <param name="look">放的那一份读出来的样子。</param>
    /// <param name="palette">色板里的每一种颜色。</param>
    public static IReadOnlyList<string> Problems(string field, WiredBarrierLook look, IReadOnlyCollection<PixelColor> palette)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(palette);

        switch (look.State)
        {
            case LookState.Missing:
                return [$"{field} 没放材质：要放护罩那一份（assets/self-drawn/battle_fx/barrier.tres）"];
            case LookState.NotShader:
                return [$"{field} 放的不是着色器材质（ShaderMaterial），或者它没有着色器"];
        }

        var problems = new List<string>();
        foreach (var (uniform, least, strict) in (ReadOnlySpan<(string, double, bool)>)[(RadiusUniform, 0, true), (CenterHeightUniform, 0, false)])
        {
            if (!look.Numbers.TryGetValue(uniform, out var value))
            {
                problems.Add($"{field} 的着色器里没有 {uniform}：护罩要用 src/World/Combat/barrier_shield.gdshader");
            }
            else if (value is not { } set || (strict ? set <= least : set < least))
            {
                problems.Add($"{field} 的 {uniform} 要{(strict ? "大于" : "不小于")} {least}，实际 {value?.ToString() ?? "没填"}");
            }
        }

        var colours = palette as IReadOnlySet<PixelColor> ?? palette.ToHashSet();
        foreach (var (name, colour) in look.Colours.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (colour is not { } set)
            {
                problems.Add($"{field} 的 {name} 没填颜色");
            }
            else if (!colours.Contains(set))
            {
                problems.Add($"{field} 的 {name} 是 {set}，不在色板里");
            }
        }

        return problems;
    }
}
