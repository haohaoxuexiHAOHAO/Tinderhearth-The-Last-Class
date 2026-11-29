using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>挨打闪白：整张图一下变成同一个浅色，到点一下变回来。</summary>
/// <remarks>
/// 着色器只做「对整张图每个像素做同一件事」的那几样，闪白是其中一样（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// 透明的像素照旧透明，所以闪的是轮廓之内那一块。白取色板里最浅的正文那一档（<see cref="HudPalette.Ink"/>），
/// 不渐变：渐变出来的颜色不在色板里。每个人一份材质，谁挨打谁闪。
/// </remarks>
internal static class HitFlash
{
    /// <summary>着色器里开关闪白的那个参数。</summary>
    public const string FlashParameter = "flash";

    private const string ColorParameter = "flash_color";

    private const string Code = """
        shader_type canvas_item;

        uniform bool flash = false;
        uniform vec4 flash_color : source_color = vec4(1.0);

        void fragment() {
            vec4 color = texture(TEXTURE, UV) * COLOR;
            if (flash) {
                color.rgb = flash_color.rgb;
            }
            COLOR = color;
        }
        """;

    private static Shader? _shader;

    /// <summary>给一张图配一份闪白材质，起先不闪。</summary>
    public static ShaderMaterial MaterialFor()
    {
        _shader ??= new Shader { Code = Code };
        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter(ColorParameter, PixelTheme.ToColor(HudPalette.Ink));
        material.SetShaderParameter(FlashParameter, false);
        return material;
    }
}
