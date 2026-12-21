using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Combat;

/// <summary>
/// 护罩那一份材质，由引擎层读出来：放了没有、是不是着色器材质，着色器里每个颜色参数、每个数的参数与每个两个数的参数填了什么。
/// </summary>
/// <param name="State">放了没有、是不是着色器材质。</param>
/// <param name="Colours">每个颜色参数：名字 → 材质里填的颜色；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
/// <param name="Numbers">每个数的参数：名字 → 材质里填的数；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
/// <param name="Pairs">每个两个数的参数（横、竖）：名字 → 材质里填的那一对；没填是 <c>null</c>。不是 <see cref="LookState.Ready"/> 时是空的。</param>
public sealed record WiredBarrierLook(
    LookState State,
    IReadOnlyDictionary<string, PixelColor?> Colours,
    IReadOnlyDictionary<string, double?> Numbers,
    IReadOnlyDictionary<string, (double X, double Y)?> Pairs);

/// <summary>
/// 挂着「屏障」的人身上那一层护罩用的材质对不对：开打时核一次，出征时出发那一下也核，几处不对一次全报。
/// 着色器在代码仓 <c>src/World/Combat/barrier_shield.gdshader</c>，颜色、大小与快慢填在材质里，作者在检查器里调。
/// </summary>
/// <remarks>
/// 填了色板以外的颜色，护罩上就多出一种色板外的颜色，在 Godot 里看不出是哪一格填错了；方框与穹顶的大小不是正的、
/// 中心离脚底多高是负的，画护罩的那一块方框就摆不对；代码照局面设的那三格着色器里没有，挨打、剩得少与碎掉就都不出来。
/// 别的数（起伏、扫光多快）不核：填 0 是关掉那一样，看得见。
/// </remarks>
public static class BarrierLookCheck
{
    /// <summary>画护罩的那一块方框多大（像素，横、竖）那一格在着色器里叫什么：方框照它定大小。</summary>
    public const string RectSizeUniform = "rect_size";

    /// <summary>穹顶横、竖两个半径（像素）那一格在着色器里叫什么。</summary>
    public const string EllipseRadiusUniform = "ellipse_radius";

    /// <summary>护罩中心离脚底多高（像素）那一格在着色器里叫什么：画护罩的那一块方框照它摆。</summary>
    public const string CenterHeightUniform = "center_height";

    /// <summary>屏障还剩几成那一格在着色器里叫什么：代码照局面设。</summary>
    public const string HpRatioUniform = "hp_ratio";

    /// <summary>挨了一下那一闪那一格在着色器里叫什么：代码设成 1 再退回 0。</summary>
    public const string HitFlashUniform = "hit_flash";

    /// <summary>碎到几成那一格在着色器里叫什么：代码从 0 推到 1。</summary>
    public const string BreakProgressUniform = "break_progress";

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
        foreach (var uniform in (ReadOnlySpan<string>)[RectSizeUniform, EllipseRadiusUniform])
        {
            if (!look.Pairs.TryGetValue(uniform, out var pair))
            {
                problems.Add(NotInShader(field, uniform));
            }
            else if (pair is not { } set || set.X <= 0 || set.Y <= 0)
            {
                problems.Add($"{field} 的 {uniform} 横、竖两个数都要大于 0，实际 {(pair is { } p ? $"({p.X}, {p.Y})" : "没填")}");
            }
        }

        if (!look.Numbers.TryGetValue(CenterHeightUniform, out var height))
        {
            problems.Add(NotInShader(field, CenterHeightUniform));
        }
        else if (height is not { } h || h < 0)
        {
            problems.Add($"{field} 的 {CenterHeightUniform} 要不小于 0，实际 {height?.ToString() ?? "没填"}");
        }

        // 这三格由代码设，材质里填了什么不要紧，着色器里要有。
        foreach (var uniform in (ReadOnlySpan<string>)[HpRatioUniform, HitFlashUniform, BreakProgressUniform])
        {
            if (!look.Numbers.ContainsKey(uniform))
            {
                problems.Add(NotInShader(field, uniform));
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

    private static string NotInShader(string field, string uniform) =>
        $"{field} 的着色器里没有 {uniform}：护罩要用 src/World/Combat/barrier_shield.gdshader";
}
