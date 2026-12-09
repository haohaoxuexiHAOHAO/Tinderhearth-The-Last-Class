using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>出口旁写的那一行字：前往那边（写哪一句照 <see cref="PassageWords"/>）。横竖都居中在出口那一点上，人走近才露出来。</summary>
/// <remarks>
/// 与头顶那几行字同一个写法（<see cref="WorldHeadText"/>）：全局回退字体、正文字号、正文色，像素主题装上之后就是像素字体
/// （<see cref="PixelTheme"/>）。挂在 <see cref="UILayer.WorldSpace"/> 那一层上，所以盖在地面与角色上面、跟着相机走；
/// 摆在哪、什么时候露出来由那一组出口管（<see cref="World.Maps.MapExits"/>）。
/// </remarks>
public sealed partial class ExitLabel : Node2D
{
    private readonly string _text;

    /// <summary>写这一行。</summary>
    public ExitLabel(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Name = "ExitLabel";
        _text = text;
    }

    /// <summary>写的是什么。</summary>
    public string Text => _text;

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var width = Mathf.CeilToInt(font.GetStringSize(_text, fontSize: UIMetrics.FontSize).X);
        var baseline = WorldUILayout.ExitLabelTopY + font.GetAscent(UIMetrics.FontSize);
        DrawString(font, new Vector2(WorldUILayout.CenteredLeftX(width), baseline), _text,
            HorizontalAlignment.Left, width, UIMetrics.FontSize, PixelTheme.Ink);
    }
}
