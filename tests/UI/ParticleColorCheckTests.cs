using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 粒子的颜色守不守像素那几条：都在色板里、不透明、一档一档换、不渐变；乘到颜色上的那几样（随机挑色、色相随机偏、
/// Modulate、材质）都不许用，贴了图的颜色全在图上。不对的一次列全。
/// </summary>
/// <remarks>色板用三个颜色的假色板；工程里那两份灰盒粒子由讨伐那一屏载入时核，缺了、不对都当场报错。</remarks>
public class ParticleColorCheckTests
{
    private static readonly Rgba Bright = new(0xA1, 0xEE, 0xD4, 0xFF);
    private static readonly Rgba Middle = new(0x7F, 0xD7, 0xB9, 0xFF);
    private static readonly Rgba Dark = new(0x5D, 0xBF, 0x9E, 0xFF);

    private static readonly PixelColor[] Palette = [Bright.Color, Middle.Color, Dark.Color];

    /// <summary>底色白的，随寿命一档一档换三档色板里的色：灰盒那两份就是这个样子。</summary>
    private static readonly ParticleColors Stepped = new(
        Color: Rgba.White,
        Ramp: [Bright, Middle, Dark],
        RampStepped: true,
        InitialRamp: false,
        HueVaried: false,
        Modulate: Rgba.White,
        SelfModulate: Rgba.White,
        HasMaterial: false,
        Textured: false);

    [Fact]
    public void 底色白的_随寿命一档一档换色板里的色_对()
    {
        Assert.Empty(Problems(Stepped));
    }

    [Fact]
    public void 不设随寿命换的那一条_底色就是颜色_要在色板里而且不透明()
    {
        Assert.Empty(Problems(Stepped with { Ramp = null, Color = Middle }));

        var problems = Problems(Stepped with { Ramp = null, Color = new Rgba(1, 2, 3, 128) });

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("半透明", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("不在色板里", StringComparison.Ordinal));
    }

    [Fact]
    public void 随寿命换的颜色是渐变的_要一档一档换()
    {
        var problem = Assert.Single(Problems(Stepped with { RampStepped = false }));

        Assert.Contains("Constant", problem, StringComparison.Ordinal);
    }

    /// <summary>到点直接消失、不淡出：哪一档半透明、哪一档不在色板里，各报一行，写明第几档。</summary>
    [Fact]
    public void 随寿命换的每一档都要不透明而且在色板里()
    {
        var problems = Problems(Stepped with { Ramp = [Bright, Middle with { A = 0 }, new Rgba(9, 9, 9, 255)] });

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("第 2 档", StringComparison.Ordinal) && p.Contains("半透明", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("第 3 档", StringComparison.Ordinal) && p.Contains("不在色板里", StringComparison.Ordinal));
    }

    [Fact]
    public void 设了随寿命换的颜色_底色就要是白的()
    {
        var problem = Assert.Single(Problems(Stepped with { Color = Middle }));

        Assert.Contains("底色", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void 随寿命换的那一条一档都没有_报出来()
    {
        Assert.Contains("一档都没有", Assert.Single(Problems(Stepped with { Ramp = [] })), StringComparison.Ordinal);
    }

    /// <summary>这几样都乘在颜色上，乘出来不在色板里，用了哪一样报哪一样，一次列全。</summary>
    [Fact]
    public void 随机挑色_色相随机偏_两个Modulate与材质都不许用_一次列全()
    {
        var problems = Problems(Stepped with
        {
            InitialRamp = true,
            HueVaried = true,
            Modulate = Middle,
            SelfModulate = Dark,
            HasMaterial = true,
        });

        Assert.Equal(5, problems.Count);
        Assert.All(problems, p => Assert.StartsWith("回 HP 的粒子：", p, StringComparison.Ordinal));
        string[] named = ["Color Initial Ramp", "Hue Variation", "节点的 Modulate", "Self Modulate", "Material"];
        Assert.All(named, word => Assert.Contains(problems, p => p.Contains(word, StringComparison.Ordinal)));
    }

    /// <summary>贴了图的颜色全在图上：底色要是白的，随寿命换的那一条不许设；底色白、不设那一条就对。</summary>
    [Fact]
    public void 贴了图的_底色要是白的_不设随寿命换的颜色()
    {
        Assert.Empty(Problems(Stepped with { Textured = true, Ramp = null }));

        var problems = Problems(Stepped with { Textured = true, Color = Middle });

        Assert.Equal(2, problems.Count);
    }

    private static IReadOnlyList<string> Problems(ParticleColors colors) => ParticleColorCheck.Problems("回 HP 的粒子", colors, Palette);
}
