namespace Tinderhearth.Rules.UI;

/// <summary>一份粒子上管颜色的那几格，从引擎那一侧的粒子节点读出来。只记颜色、不记透明度：透明度不核。</summary>
/// <param name="Color">粒子的底色（检查器里的 Color）。</param>
/// <param name="Ramp">随寿命换颜色的那一条（Color Ramp）每一档的颜色，照先后；没设是 <c>null</c>。</param>
/// <param name="RampStepped">那一条是一档一档换的：Interpolation Mode 选的是 Constant。</param>
/// <param name="InitialRamp">出生时随机挑色的那一条（Color Initial Ramp）设了。</param>
/// <param name="HueVaried">色相随机偏（Hue Variation）的上下限有一个不是 0。</param>
/// <param name="Modulate">节点的 Modulate。</param>
/// <param name="SelfModulate">节点的 Self Modulate。</param>
/// <param name="HasMaterial">节点上挂了材质（Material）。</param>
/// <param name="Textured">贴了图（Texture）。</param>
public sealed record ParticleColors(
    PixelColor Color,
    IReadOnlyList<PixelColor>? Ramp,
    bool RampStepped,
    bool InitialRamp,
    bool HueVaried,
    PixelColor Modulate,
    PixelColor SelfModulate,
    bool HasMaterial,
    bool Textured);

/// <summary>一份粒子画出来的颜色在不在色板里：每一档都取色板里的、一档一档换、不渐变。</summary>
/// <remarks>
/// 规矩在设计仓 production/场景绘制约定.md 的「被砍、被挖的东西怎么动：形状变了才画帧」：颜色只从色板取。
/// 透明度不核：光点淡不淡出、淡到几成，作者在游戏里看着定。
///
/// 粒子节点画出来的颜色是几样乘起来的：底色、随寿命换的那一条、出生时随机挑的那一条、色相随机偏、节点的两个 Modulate，
/// 贴了图再乘图上的色；挂了材质还可能按加亮这类模式叠上去。乘出来、叠出来的颜色一般不在色板里，所以只许一样带颜色：
/// 没设随寿命换的那一条，颜色就是底色；设了那一条，底色得是白的。随机挑色、色相随机偏、Modulate 与材质都不许用。
/// 贴了图的，颜色全在图上，底色要是白的、那一条不许设；图上的色照色板核归代码仓 tools/check_art.py。
/// </remarks>
public static class ParticleColorCheck
{
    /// <summary>白：乘上去不改颜色的那一个。</summary>
    public static PixelColor White { get; } = new(byte.MaxValue, byte.MaxValue, byte.MaxValue);

    /// <summary>这一份哪几处不对，一处一行；全对是空的。</summary>
    /// <param name="name">报错里写的「哪一份」，例如节点名。</param>
    /// <param name="colors">从粒子节点读出来的那几格。</param>
    /// <param name="palette">色板里的每一个颜色。</param>
    public static IReadOnlyList<string> Problems(string name, ParticleColors colors, IReadOnlyCollection<PixelColor> palette)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentNullException.ThrowIfNull(palette);

        var problems = new List<string>();
        void Add(string problem) => problems.Add($"{name}：{problem}");

        if (colors.Textured)
        {
            if (colors.Color != White)
            {
                Add($"贴了图又染了底色（Color 是 {colors.Color}）—— 图上的色乘上它就不在色板里了，底色填白的");
            }

            if (colors.Ramp is not null)
            {
                Add("贴了图又设了随寿命换的颜色（Color Ramp）—— 乘出来的色不在色板里，颜色画在图上，那一条清空");
            }
        }
        else if (colors.Ramp is null)
        {
            CheckColor("底色（Color）", colors.Color);
        }
        else
        {
            if (colors.Color != White)
            {
                Add($"设了随寿命换的颜色（Color Ramp），底色（Color）就要是白的，现在是 {colors.Color} —— 两样乘起来不在色板里");
            }

            if (!colors.RampStepped)
            {
                Add("随寿命换的颜色（Color Ramp）是渐变的 —— 要一档一档换，Interpolation Mode 选 Constant");
            }

            if (colors.Ramp.Count == 0)
            {
                Add("随寿命换的颜色（Color Ramp）一档都没有");
            }

            for (var i = 0; i < colors.Ramp.Count; i++)
            {
                CheckColor($"随寿命换的颜色（Color Ramp）第 {i + 1} 档", colors.Ramp[i]);
            }
        }

        if (colors.InitialRamp)
        {
            Add("出生时随机挑色（Color Initial Ramp）要空着 —— 挑出来的色乘到上面那一份上，乘出来不在色板里");
        }

        if (colors.HueVaried)
        {
            Add("色相随机偏（Hue Variation）的上下限要都是 0 —— 偏出来的色不在色板里");
        }

        if (colors.Modulate != White)
        {
            Add($"节点的 Modulate 要是白的，现在是 {colors.Modulate} —— 它乘在粒子的颜色上");
        }

        if (colors.SelfModulate != White)
        {
            Add($"节点的 Self Modulate 要是白的，现在是 {colors.SelfModulate} —— 它乘在粒子的颜色上");
        }

        if (colors.HasMaterial)
        {
            Add("节点上挂了材质（Material）—— 加亮这类混合模式叠出来的色不在色板里，清空");
        }

        return problems;

        void CheckColor(string what, PixelColor color)
        {
            if (!palette.Contains(color))
            {
                Add($"{what} {color} 不在色板里");
            }
        }
    }
}
