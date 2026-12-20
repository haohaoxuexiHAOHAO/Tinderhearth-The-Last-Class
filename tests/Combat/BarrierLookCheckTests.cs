using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 护罩那一份材质对不对：没放、不是着色器材质、颜色没填或不在色板里、弧离中心多远不是正的、中心离脚底多高是负的，
/// 各报一句、一次全报；别的数不核。
/// </summary>
public class BarrierLookCheckTests
{
    private const string Field = "BarrierLook";

    private static readonly PixelColor Bright = PixelColor.FromHex(0xD6F6FF);

    private static readonly PixelColor Mid = PixelColor.FromHex(0x8FDAFA);

    private static readonly PixelColor[] Palette = [Bright, Mid];

    [Fact]
    public void 颜色都在色板里_两个数对得上_没有一处不对()
    {
        Assert.Empty(BarrierLookCheck.Problems(Field, Look(), Palette));
        Assert.Empty(BarrierLookCheck.Problems(Field, Look(centerHeight: 0), Palette));
    }

    [Fact]
    public void 没放材质或者放的不是着色器材质_各报一句()
    {
        var empty = new Dictionary<string, PixelColor?>();
        var none = new Dictionary<string, double?>();

        Assert.Equal(
            [$"{Field} 没放材质：要放护罩那一份（assets/self-drawn/battle_fx/barrier.tres）"],
            BarrierLookCheck.Problems(Field, new WiredBarrierLook(LookState.Missing, empty, none), Palette));
        Assert.Equal(
            [$"{Field} 放的不是着色器材质（ShaderMaterial），或者它没有着色器"],
            BarrierLookCheck.Problems(Field, new WiredBarrierLook(LookState.NotShader, empty, none), Palette));
    }

    /// <summary>色板外的颜色画上去多出一种色板外的颜色，在 Godot 里看不出是哪一格：点名那一格，几处一次全报。</summary>
    [Fact]
    public void 颜色没填或者不在色板里_点名那一格_一次全报()
    {
        var off = new PixelColor(1, 2, 3);

        var problems = BarrierLookCheck.Problems(Field, Wired(rim: off, inner: null), Palette);

        Assert.Equal(2, problems.Count);
        Assert.Contains($"{Field} 的 inner_lit 没填颜色", problems);
        Assert.Contains(problems, p => p.StartsWith($"{Field} 的 rim_hot 是 ", StringComparison.Ordinal) && p.EndsWith("不在色板里", StringComparison.Ordinal));
    }

    /// <summary>画护罩的那一块方框照这两格定：弧离中心多远要大于 0，中心离脚底多高不能是负的；没填也报。</summary>
    [Theory]
    [InlineData(0.0, 16.0, "radius 要大于 0")]
    [InlineData(-3.0, 16.0, "radius 要大于 0")]
    [InlineData(20.0, -1.0, "center_height 要不小于 0")]
    public void 摆位置的两个数不对_点名那一格(double radius, double centerHeight, string expected)
    {
        var problems = BarrierLookCheck.Problems(Field, Look(radius: radius, centerHeight: centerHeight), Palette);

        Assert.Contains(problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void 摆位置的两个数没填或者着色器里没有那一格_各报一句()
    {
        var unset = Look() with { Numbers = new Dictionary<string, double?> { [BarrierLookCheck.RadiusUniform] = null } };

        var problems = BarrierLookCheck.Problems(Field, unset, Palette);

        Assert.Contains($"{Field} 的 radius 要大于 0，实际 没填", problems);
        Assert.Contains($"{Field} 的着色器里没有 center_height：护罩要用 src/World/Combat/barrier_shield.gdshader", problems);
    }

    /// <summary>颜色都在色板里的那一份，两个摆位置的数照给的。</summary>
    private static WiredBarrierLook Look(double radius = 20, double centerHeight = 16) => Wired(Bright, Mid, radius, centerHeight);

    /// <summary>着色器里两个颜色参数、两个摆位置的数与一个快慢。</summary>
    private static WiredBarrierLook Wired(PixelColor? rim, PixelColor? inner, double radius = 20, double centerHeight = 16) =>
        new(
            LookState.Ready,
            new Dictionary<string, PixelColor?> { ["rim_hot"] = rim, ["inner_lit"] = inner },
            new Dictionary<string, double?>
            {
                [BarrierLookCheck.RadiusUniform] = radius,
                [BarrierLookCheck.CenterHeightUniform] = centerHeight,
                ["glint_seconds"] = 0,
            });
}
