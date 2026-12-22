using Godot;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 一块按整行滚的字：放不下时滚轮一格走一整行，停下时最上面一行总是完整的；
/// 右边一直留着一列，放不下时那里画细滚动条，钮拖得动。面板里放字的那几块都用它。
/// </summary>
/// <remarks>
/// 规则在 <see cref="LineScroll"/>，这里只把它翻成节点与输入。引擎那一半的实测在设计仓 reference/godot/文字与文本框.md
/// 的「按整行滚：面板里那几块」：
/// <list type="bullet">
/// <item>字用 RichTextLabel 自带的滚动。它自带的那根条一出现就占 8 像素、把字挤窄重新折行，所以那几个样式盒全换成空的，
/// 宽是 0；看得见的细条画在右边那一列里，字宽不看有没有条。</item>
/// <item>滚轮照引擎原样一格只走几个像素、停在半行上。它发 gui_input 信号先于自己处理，所以在信号里吃掉，再按整行跳。
/// 引擎对竖滚轮的按下与松开各滚一下，两下都要吃。</item>
/// <item>键鼠上滚字只有滚轮，没有翻页键（工作区根 desc/按键操作.md 的「界面里」）。字块不拿焦点，所以十字键不滚字，
/// 它们在列表里移焦点。</item>
/// </list>
/// 行距照 <see cref="LineScroll.LineGap"/> 设，那一块的高是看得见的行数乘 <see cref="LineScroll.LineStep"/>；字体与字号从主题来。
///
/// 字里可以带语义标记（<see cref="TextMarkup"/>）：标出来的那一段画成强调色，几种标记都是这一个颜色；没标的画字色。
/// 不走 BBCode：一段一段压颜色、写字（RichTextLabel 的 push_color 与 add_text），名字里有方括号也不会被引擎当成标记。
/// 标记写错的那一行写一句显眼的占位、报一条错，不原样显示，也不吞掉（理由同 <see cref="TextMarkup"/>）。
/// 写进去的字只在标签栈里，Text 一直留空：引擎在节点进树、换语言时照 Text 重写，Text 不空的话写进去的颜色会被冲掉
/// （推断，照引擎那一段的说明；实测 Text 留空时把这一块挪个父节点，字与颜色都还在）。
/// </remarks>
public sealed partial class LineScrollText : HBoxContainer
{
    private static readonly string[] BuiltinBarBoxes = ["scroll", "scroll_focus", "grabber", "grabber_highlight", "grabber_pressed"];

    private readonly RichTextLabel _text;
    private readonly Control _bar;
    private readonly NinePatchRect _track;
    private readonly NinePatchRect _knob;
    private readonly int _visible;
    private readonly int _minKnob;
    private readonly Color _emphasis;
    private bool _dragging;

    /// <param name="art">素材资源：细滚动条的槽与钮从这里取。</param>
    /// <param name="textWidth">字占多宽；右边那一列另加。</param>
    /// <param name="visibleLines">看得见几行，至少 1。</param>
    /// <param name="ink">字色。</param>
    /// <param name="emphasis">标出来的那一段画什么颜色。</param>
    public LineScrollText(UIArt art, int textWidth, int visibleLines, Color ink, Color emphasis)
    {
        ArgumentNullException.ThrowIfNull(art);
        ArgumentOutOfRangeException.ThrowIfLessThan(textWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(visibleLines, 1);
        _visible = visibleLines;
        _emphasis = emphasis;
        var height = visibleLines * LineScroll.LineStep;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", LineScroll.BarGap);

        _text = new RichTextLabel
        {
            Name = "Text",
            BbcodeEnabled = false,
            ScrollActive = true,
            ScrollFollowing = false,
            FitContent = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SelectionEnabled = false,
            ContextMenuEnabled = false,
            ShortcutKeysEnabled = false,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(textWidth, height),
        };
        _text.AddThemeConstantOverride("line_separation", LineScroll.LineGap);
        _text.AddThemeColorOverride("default_color", ink);
        var builtin = _text.GetVScrollBar();
        foreach (var box in BuiltinBarBoxes)
        {
            builtin.AddThemeStyleboxOverride(box, new StyleBoxEmpty());
        }

        AddChild(_text);

        _bar = new Control
        {
            Name = "Bar",
            CustomMinimumSize = new Vector2(LineScroll.BarWidth, height),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(_bar);
        _track = HudPlace.Stretch(art.KitScrollSlimTrack, "kit/scroll_slim_track", NinePatchRect.AxisStretchMode.Stretch);
        _track.Name = "Track";
        _bar.AddChild(_track);
        _track.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _knob = HudPlace.Stretch(art.KitScrollSlimKnob, "kit/scroll_slim_knob", NinePatchRect.AxisStretchMode.Stretch);
        _knob.Name = "Knob";
        _bar.AddChild(_knob);
        _minKnob = _knob.PatchMarginTop + _knob.PatchMarginBottom;

        // 还没有字：条那一列空着。
        _track.Visible = false;
        _knob.Visible = false;

        _text.GuiInput += OnTextInput;
        _text.Resized += SyncBar;
        _bar.GuiInput += OnBarInput;
        builtin.ValueChanged += _ => SyncBar();
        builtin.Changed += SyncBar;
    }

    /// <summary>全文折好之后几行，段与段之间空的那一行也算。</summary>
    public int Lines => _text.GetLineCount();

    /// <summary>现在最上面是第几行，从 0 数。</summary>
    public int Top => LineScroll.TopOf(_text.GetVScrollBar().Value);

    /// <summary>换一段字，回到最上面。一段几行，段与段之间空一整行。字里可以带标记。</summary>
    public void ShowParagraphs(IEnumerable<IEnumerable<string>> paragraphs)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        Write(paragraphs.Select(lines => (IReadOnlyList<string>)[.. lines]).ToList());
        _text.ScrollToLine(0);
        SyncBar();

        // 刚换的字要等这一帧排完版才知道折成几行：容器给它的宽也许还没落定。
        Callable.From(SyncBar).CallDeferred();
    }

    /// <summary>换成这几行，一条一行、中间不空行，停在最下面：最新的写在最下面的那种（战斗日志）。字里可以带标记。</summary>
    public void ShowLinesFromEnd(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        Write([[.. lines]]);
        ScrollToEnd();

        // 折成几行要等这一帧排完版才算得准，理由同 ShowParagraphs：排完再滚一次到底。
        Callable.From(ScrollToEnd).CallDeferred();
    }

    /// <summary>清掉重写：一段里一行接一行，段与段之间空一整行；每一行拆开标记，标出来的那一段压强调色。</summary>
    private void Write(IReadOnlyList<IReadOnlyList<string>> paragraphs)
    {
        _text.Clear();
        for (var p = 0; p < paragraphs.Count; p++)
        {
            if (p > 0)
            {
                _text.AddText("\n\n");
            }

            for (var l = 0; l < paragraphs[p].Count; l++)
            {
                if (l > 0)
                {
                    _text.AddText("\n");
                }

                WriteLine(paragraphs[p][l]);
            }
        }
    }

    private void WriteLine(string line)
    {
        IReadOnlyList<MarkupRun> runs;
        try
        {
            runs = TextMarkup.Parse(line);
        }
        catch (FormatException e)
        {
            GD.PushError($"[界面] {e.Message}");
            _text.AddText($"◆{e.Message}◆");
            return;
        }

        foreach (var run in runs)
        {
            if (run.Tag is null)
            {
                _text.AddText(run.Text);
                continue;
            }

            _text.PushColor(_emphasis);
            _text.AddText(run.Text);
            _text.Pop();
        }
    }

    /// <summary>滚到最上面是第 <paramref name="top"/> 行，限在能滚的范围里。</summary>
    public void ScrollTo(int top)
    {
        _text.ScrollToLine(LineScroll.Clamp(top, Lines, _visible));
        SyncBar();
    }

    /// <summary>滚到底：最后一行落在那一块的最下面一行，放得下时停在最上面。</summary>
    private void ScrollToEnd() => ScrollTo(LineScroll.MaxTop(Lines, _visible));

    /// <summary>滚轮在字上：吃掉引擎那一下，按整行滚。</summary>
    /// <remarks>引擎在滚轮按下与松开时各滚一下（实测：只吃按下那一下，松开那一下又多走了 3 像素），所以两下都吃。</remarks>
    private void OnTextInput(InputEvent @event)
    {
        if (WheelNotches(@event) is { } notches)
        {
            _text.AcceptEvent();
            ScrollTo(LineScroll.Wheel(Top, notches, Lines, _visible));
        }
    }

    /// <summary>条那一列：按住左键拖钮（点在槽上，钮的中间跳到那一点），滚轮也滚字。都停在整行上。</summary>
    private void OnBarInput(InputEvent @event)
    {
        if (WheelNotches(@event) is { } notches)
        {
            _bar.AcceptEvent();
            ScrollTo(LineScroll.Wheel(Top, notches, Lines, _visible));
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _bar.AcceptEvent();
                _dragging = press.Pressed && LineScroll.BarShown(Lines, _visible);
                if (_dragging)
                {
                    ScrollTo(LineScroll.TopAt(press.Position.Y, Lines, _visible, _minKnob));
                }

                break;
            case InputEventMouseMotion motion when _dragging:
                _bar.AcceptEvent();
                ScrollTo(LineScroll.TopAt(motion.Position.Y, Lines, _visible, _minKnob));
                break;
        }
    }

    /// <summary>滚轮这一下滚几格：按下那一下往下为 1、往上为 -1，松开那一下是 0。不是竖着的滚轮是 <c>null</c>。</summary>
    private static int? WheelNotches(InputEvent @event) => @event switch
    {
        InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } => 0,
        InputEventMouseButton { ButtonIndex: MouseButton.WheelDown } => 1,
        InputEventMouseButton { ButtonIndex: MouseButton.WheelUp } => -1,
        _ => null,
    };

    /// <summary>照现在的行数与滚到哪摆条：放得下时槽与钮都藏起来，那一列空着。</summary>
    private void SyncBar()
    {
        var lines = Lines;
        var shown = LineScroll.BarShown(lines, _visible);
        _track.Visible = shown;
        _knob.Visible = shown;
        if (!shown)
        {
            return;
        }

        var (offset, length) = LineScroll.Knob(Top, lines, _visible, _minKnob);
        _knob.Position = new Vector2(0, offset);
        _knob.Size = new Vector2(LineScroll.BarWidth, length);
    }
}
