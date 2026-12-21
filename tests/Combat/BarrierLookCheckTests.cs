using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 护罩那一份材质对不对：没放、不是着色器材质、颜色没填或不在色板里、方框与穹顶的大小不是正的、中心离脚底多高是负的、
/// 代码要设的那三格着色器里没有，各报一句、一次全报；别的数不核。
/// </summary>
public class BarrierLookCheckTests
{
    private const string Field = "BarrierLook";

    private static readonly PixelColor Bright = PixelColor.FromHex(0xD6F6FF);

    private static readonly PixelColor Mid = PixelColor.FromHex(0x8FDAFA);

    private static readonly PixelColor[] Palette = [Bright, Mid];

    [Fact]
    public void 颜色都在色板里_摆位置的几个数对得上_没有一处不对()
    {
        Assert.Empty(BarrierLookCheck.Problems(Field, Look(), Palette));
        Assert.Empty(BarrierLookCheck.Problems(Field, Look(centerHeight: 0), Palette));
    }

    [Fact]
    public void 没放材质或者放的不是着色器材质_各报一句()
    {
        var empty = new Dictionary<string, PixelColor?>();
        var none = new Dictionary<string, double?>();
        var noPairs = new Dictionary<string, (double X, double Y)?>();

        Assert.Equal(
            [$"{Field} 没放材质：要放护罩那一份（assets/self-drawn/battle_fx/barrier.tres）"],
            BarrierLookCheck.Problems(Field, new WiredBarrierLook(LookState.Missing, empty, none, noPairs), Palette));
        Assert.Equal(
            [$"{Field} 放的不是着色器材质（ShaderMaterial），或者它没有着色器"],
            BarrierLookCheck.Problems(Field, new WiredBarrierLook(LookState.NotShader, empty, none, noPairs), Palette));
    }

    /// <summary>色板外的颜色画上去多出一种色板外的颜色，在 Godot 里看不出是哪一格：点名那一格，几处一次全报。</summary>
    [Fact]
    public void 颜色没填或者不在色板里_点名那一格_一次全报()
    {
        var off = new PixelColor(1, 2, 3);

        var problems = BarrierLookCheck.Problems(Field, Wired(outline: off, rim: null), Palette);

        Assert.Equal(2, problems.Count);
        Assert.Contains($"{Field} 的 col_rim 没填颜色", problems);
        Assert.Contains(problems, p => p.StartsWith($"{Field} 的 col_outline 是 ", StringComparison.Ordinal) && p.EndsWith("不在色板里", StringComparison.Ordinal));
    }

    /// <summary>画护罩的那一块方框照这几格定：方框与穹顶横竖都要大于 0，中心离脚底多高不能是负的。</summary>
    [Theory]
    [InlineData(0.0, 40.0, 11.0, 17.0, 16.0, "rect_size 横、竖两个数都要大于 0")]
    [InlineData(28.0, -1.0, 11.0, 17.0, 16.0, "rect_size 横、竖两个数都要大于 0")]
    [InlineData(28.0, 40.0, 0.0, 17.0, 16.0, "ellipse_radius 横、竖两个数都要大于 0")]
    [InlineData(28.0, 40.0, 11.0, 17.0, -1.0, "center_height 要不小于 0")]
    public void 摆位置的几个数不对_点名那一格(double width, double height, double radiusX, double radiusY, double centerHeight, string expected)
    {
        var look = Look(rect: (width, height), radius: (radiusX, radiusY), centerHeight: centerHeight);

        var problems = BarrierLookCheck.Problems(Field, look, Palette);

        Assert.Contains(problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void 摆位置的几个数没填或者着色器里没有那一格_各报一句()
    {
        var look = Look();
        var unset = look with
        {
            Pairs = new Dictionary<string, (double X, double Y)?> { [BarrierLookCheck.RectSizeUniform] = null },
            Numbers = new Dictionary<string, double?>(look.Numbers) { [BarrierLookCheck.CenterHeightUniform] = null },
        };

        var problems = BarrierLookCheck.Problems(Field, unset, Palette);

        Assert.Contains($"{Field} 的 rect_size 横、竖两个数都要大于 0，实际 没填", problems);
        Assert.Contains($"{Field} 的着色器里没有 ellipse_radius：护罩要用 src/World/Combat/barrier_shield.gdshader", problems);
        Assert.Contains($"{Field} 的 center_height 要不小于 0，实际 没填", problems);
    }

    /// <summary>还剩几成、挨了一下那一闪、碎到几成由代码设：材质里填没填不要紧，着色器里没有那一格就报。</summary>
    [Fact]
    public void 代码要设的那三格着色器里没有_各报一句_材质里没填不报()
    {
        var look = Look();
        var numbers = new Dictionary<string, double?>(look.Numbers) { [BarrierLookCheck.HpRatioUniform] = null };
        numbers.Remove(BarrierLookCheck.HitFlashUniform);
        numbers.Remove(BarrierLookCheck.BreakProgressUniform);

        var problems = BarrierLookCheck.Problems(Field, look with { Numbers = numbers }, Palette);

        Assert.Equal(
            [
                $"{Field} 的着色器里没有 hit_flash：护罩要用 src/World/Combat/barrier_shield.gdshader",
                $"{Field} 的着色器里没有 break_progress：护罩要用 src/World/Combat/barrier_shield.gdshader",
            ],
            problems);
    }

    /// <summary>颜色都在色板里的那一份，摆位置的几个数照给的。</summary>
    private static WiredBarrierLook Look(
        (double X, double Y)? rect = null, (double X, double Y)? radius = null, double centerHeight = 16) =>
        Wired(Bright, Mid, rect ?? (28, 40), radius ?? (11, 17), centerHeight);

    /// <summary>着色器里两个颜色参数、方框与穹顶的大小、中心离脚底多高、代码设的三格与一个快慢。</summary>
    private static WiredBarrierLook Wired(
        PixelColor? outline,
        PixelColor? rim,
        (double X, double Y)? rect = null,
        (double X, double Y)? radius = null,
        double centerHeight = 16) =>
        new(
            LookState.Ready,
            new Dictionary<string, PixelColor?> { ["col_outline"] = outline, ["col_rim"] = rim },
            new Dictionary<string, double?>
            {
                [BarrierLookCheck.CenterHeightUniform] = centerHeight,
                [BarrierLookCheck.HpRatioUniform] = 1,
                [BarrierLookCheck.HitFlashUniform] = 0,
                [BarrierLookCheck.BreakProgressUniform] = 0,
                ["sheen_period"] = 0,
            },
            new Dictionary<string, (double X, double Y)?>
            {
                [BarrierLookCheck.RectSizeUniform] = rect ?? (28, 40),
                [BarrierLookCheck.EllipseRadiusUniform] = radius ?? (11, 17),
            });
}
