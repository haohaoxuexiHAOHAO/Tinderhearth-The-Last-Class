using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>人头顶冒的一个气泡：一行字装在气泡框里，尾巴尖朝下指着头顶，跟着人走；露够时长自己收起，再告诉调用方。</summary>
/// <remarks>
/// 气泡不接管输入、不暂停世界（工作区根 desc/经营规则.md 的「气泡与正式对话」）。它挂在世界空间那一层上，那一层跟着世界暂停，
/// 所以开着界面时它停着不收。排法在 <see cref="WorldUILayout"/>。框与尾巴是作者画的那一套（素材资源里 world/bubble 与
/// world/bubble_tail）：浅底深字，字取浅底上的正文色；尾巴的尖照那张图最下面一行量出来，对着说话的人。
///
/// 只画，不接鼠标：它是 Node2D 不是控件。头顶在哪由调用方给：相对人那个节点的纵向偏移。
/// </remarks>
public sealed partial class SpeechBubble : Node2D
{
    private readonly StyleBoxTexture _box;
    private readonly Texture2D _tail;
    private readonly NinePiece _piece;
    private readonly Node2D _speaker;
    private readonly float _headOffsetY;
    private readonly string _line;
    private readonly Action _done;
    private readonly int _tailTipX;
    private double _secondsLeft;

    /// <param name="box">气泡框：素材资源里的 <c>world/bubble</c>，九宫格四条边照原样。</param>
    /// <param name="tail">气泡尾巴：素材资源里的 <c>world/bubble_tail</c>。</param>
    /// <param name="speaker">说话的那个人：气泡跟着他的脚底走。</param>
    /// <param name="headOffsetY">他头顶相对脚底的纵向偏移，向上为负。</param>
    /// <param name="line">说的那一句，一行。</param>
    /// <param name="seconds">露多久再收起，要为正。</param>
    /// <param name="done">收起那一刻调一次。</param>
    public SpeechBubble(NinePiece box, Texture2D tail, Node2D speaker, float headOffsetY, string line, double seconds, Action done)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(tail);
        ArgumentNullException.ThrowIfNull(speaker);
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        ArgumentNullException.ThrowIfNull(done);
        Name = "SpeechBubble";
        _piece = box;
        _box = PixelTheme.Box(box, 0, 0);
        _tail = tail;
        var image = tail.GetImage();
        var bottom = image.GetHeight() - 1;
        _tailTipX = WorldUILayout.BubbleTailTipX([.. Enumerable.Range(0, image.GetWidth()).Select(x => image.GetPixel(x, bottom).A > 0)]);
        _speaker = speaker;
        _headOffsetY = headOffsetY;
        _line = line;
        _secondsLeft = seconds;
        _done = done;
    }

    public override void _Ready() => Follow();

    public override void _Process(double delta)
    {
        Follow();
        _secondsLeft -= delta;
        if (_secondsLeft > 0)
        {
            return;
        }

        SetProcess(false);
        QueueFree();
        _done();
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var textWidth = Mathf.CeilToInt(font.GetStringSize(_line, fontSize: UIMetrics.FontSize).X);
        var width = WorldUILayout.BubbleWidth(textWidth, _piece.Left, _piece.Right);
        var height = WorldUILayout.BubbleHeight(_piece.Top, _piece.Bottom);
        var tailSize = (Vector2I)_tail.GetSize();
        var left = WorldUILayout.CenteredLeftX(width);
        var top = WorldUILayout.BubbleTopY(height, tailSize.Y);

        DrawStyleBox(_box, new Rect2(left, top, width, height));
        var tailLeft = WorldUILayout.BubbleTailLeftX(_tailTipX, tailSize.X, left, width, _piece.Left, _piece.Right);
        DrawTexture(_tail, new Vector2(tailLeft, WorldUILayout.BubbleTailTopY(tailSize.Y)));
        var baseline = top + _piece.Top + WorldUILayout.BubblePadding + font.GetAscent(UIMetrics.FontSize);
        DrawString(
            font, new Vector2(left + _piece.Left + WorldUILayout.BubblePadding, baseline), _line, HorizontalAlignment.Left, -1,
            UIMetrics.FontSize, PixelTheme.ToColor(HudPalette.PaperInk));
    }

    /// <summary>落在说话那个人的头顶，取整像素：摆在半个像素上时字发虚。</summary>
    private void Follow()
    {
        if (IsInstanceValid(_speaker))
        {
            Position = (_speaker.GlobalPosition + new Vector2(0, _headOffsetY)).Round();
        }
    }
}
