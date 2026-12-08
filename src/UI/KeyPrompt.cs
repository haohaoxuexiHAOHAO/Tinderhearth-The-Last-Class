using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>走到门、委托板、床这类东西跟前时它上方那一行：一个键，后面一句按了做什么。底边正中落在那一样的提示点上。</summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」，排法在 <see cref="WorldUILayout"/>。不垫框：垫了就与引导提示一个样子。
/// 那一句与出口旁那一行字同一个写法（<see cref="ExitLabel"/>）。键是生成器画的键帽那张件横着拉开、里面用字体写键名，
/// 作者画的那一整张交来之后换成它（设计仓台账 ART-42）；手柄上只写那一句（<see cref="InteractPrompt.ShowsKey"/>）。
///
/// 只画，不接鼠标：它是 Node2D 不是控件，盖在门上也点得到底下那扇门。挂在世界空间那一层上，摆在哪、什么时候露出来由
/// 本场景那一个接交互键的节点管（<see cref="World.Maps.MapInteraction"/>）。
/// </remarks>
public sealed partial class KeyPrompt : Node2D
{
    private static readonly Color KeyInk = PixelTheme.ToColor(HudPalette.PaperInk);

    private readonly StyleBoxTexture _keycap;
    private readonly int _keycapLeft;
    private readonly int _keycapRight;

    /// <summary>用这一张键帽画键。</summary>
    /// <param name="keycap">素材资源里的 <c>glyph/keycap</c>：横着拉开，两头那两截照原样。</param>
    public KeyPrompt(NinePiece keycap)
    {
        ArgumentNullException.ThrowIfNull(keycap);
        Name = "KeyPrompt";
        Visible = false;
        _keycap = PixelTheme.Box(keycap, 0, 0);
        _keycapLeft = keycap.Left;
        _keycapRight = keycap.Right;
    }

    /// <summary>键上写的那个键名；不画键（手柄上）时是 <c>null</c>。</summary>
    public string? Key { get; private set; }

    /// <summary>键后面那一句。</summary>
    public string Words { get; private set; } = "";

    /// <summary>露出来：键上写什么（<c>null</c> 就不画键）、后面那一句、底边正中落在世界里哪一点。藏起来用引擎的 <c>Hide</c>。</summary>
    public void ShowAt(string? key, string words, Vector2 at)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(words);
        Key = key;
        Words = words;
        // 落在整像素上：那一点摆在半个像素上时，字不发虚。
        Position = at.Round();
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var ascent = font.GetAscent(UIMetrics.FontSize);
        var keycapWidth = Key is null ? 0 : WorldUILayout.KeycapWidth(WidthOf(font, Key), _keycapLeft, _keycapRight);
        var x = WorldUILayout.CenteredLeftX(WorldUILayout.PromptWidth(keycapWidth, WidthOf(font, Words)));
        const int top = WorldUILayout.PromptTopY;

        if (Key is not null)
        {
            DrawStyleBox(_keycap, new Rect2(x, top, keycapWidth, WorldUILayout.PromptHeight));
            var baseline = top + WorldUILayout.KeyLabelTopY + ascent;
            DrawString(font, new Vector2(x + _keycapLeft, baseline), Key, HorizontalAlignment.Left, -1, UIMetrics.FontSize, KeyInk);
            x += keycapWidth + WorldUILayout.PromptKeyGap;
        }

        DrawString(font, new Vector2(x, top + ascent), Words, HorizontalAlignment.Left, -1, UIMetrics.FontSize, PixelTheme.Ink);
    }

    private static int WidthOf(Font font, string text) =>
        Mathf.CeilToInt(font.GetStringSize(text, fontSize: UIMetrics.FontSize).X);
}
