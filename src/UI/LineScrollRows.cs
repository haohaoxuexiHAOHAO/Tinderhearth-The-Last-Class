using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 一块按整行滚的行：每一行一样高（<see cref="LineScroll.LineStep"/>），放不下时滚轮一格走一整行，停下时最上面一行总是完整的；
/// 右边一直留着一列，放不下时那里画细滚动条，钮拖得动。规则与 <see cref="LineScrollText"/> 同一套，放的不是一段字，
/// 而是调用方自己搭的一行行：左边写是什么、右边写多少，一人一块的格子也放得进来。
/// </summary>
/// <remarks>
/// 规则在 <see cref="LineScroll"/>，引擎那一半的实测在设计仓 reference/godot/文字与文本框.md 的「按整行滚：面板里那几块」。
/// 行放进 <see cref="Rows"/>，每一行的高要是 <see cref="LineScroll.LineStep"/> 的整数倍；放完照全文几行调 <see cref="Reset"/>：
/// 这一块不量像素，几行由调用方照排版单位算好交进来，与规则层那边的算式对得上。裁在一块里、往上挪整行，
/// 与家旁边的货物箱同一个做法（<see cref="CargoBoxPanel"/>）。
/// 键鼠上滚只有滚轮（工作区根 desc/按键操作.md 的「界面里」）；行里的东西不拿焦点，十字键不滚它。
/// </remarks>
public sealed partial class LineScrollRows : HBoxContainer
{
    private readonly Control _clip;
    private readonly Control _bar;
    private readonly NinePatchRect _track;
    private readonly NinePatchRect _knob;
    private readonly int _visible;
    private readonly int _minKnob;
    private bool _dragging;

    /// <param name="art">素材资源：细滚动条的槽与钮从这里取。</param>
    /// <param name="rowWidth">一行多宽；右边那一列另加。</param>
    /// <param name="visibleLines">看得见几行，至少 1。</param>
    public LineScrollRows(UIArt art, int rowWidth, int visibleLines)
    {
        ArgumentNullException.ThrowIfNull(art);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(visibleLines, 1);
        _visible = visibleLines;
        var height = visibleLines * LineScroll.LineStep;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", LineScroll.BarGap);

        // 行里的字都不收鼠标，滚轮落到这一块上。
        _clip = new Control
        {
            Name = "Clip",
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(rowWidth, height),
        };
        AddChild(_clip);
        Rows = new VBoxContainer
        {
            Name = "Rows",
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(rowWidth, 0),
        };
        Rows.AddThemeConstantOverride("separation", 0);
        _clip.AddChild(Rows);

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

        // 还没有行：条那一列空着。
        _track.Visible = false;
        _knob.Visible = false;

        _clip.GuiInput += OnClipInput;
        _bar.GuiInput += OnBarInput;
    }

    /// <summary>放行的地方：一行接一行、中间不空，每一行的高是一行或几行整的。</summary>
    public VBoxContainer Rows { get; }

    /// <summary>全文几行，空着隔开的那一行也算：<see cref="Reset"/> 交进来的那个数。</summary>
    public int Lines { get; private set; }

    /// <summary>现在最上面是第几行，从 0 数。</summary>
    public int Top { get; private set; }

    /// <summary>行都换过了：全文 <paramref name="lines"/> 行，回到最上面。</summary>
    public void Reset(int lines)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lines);
        Lines = lines;
        ScrollTo(0);
    }

    /// <summary>拿掉所有的行。之后要照新的行数再调 <see cref="Reset"/>。</summary>
    public void ClearRows()
    {
        foreach (var old in Rows.GetChildren())
        {
            Rows.RemoveChild(old);
            old.QueueFree();
        }
    }

    /// <summary>滚到最上面是第 <paramref name="top"/> 行，限在能滚的范围里。</summary>
    public void ScrollTo(int top)
    {
        Top = LineScroll.Clamp(top, Lines, _visible);
        Rows.Position = new Vector2(0, -Top * LineScroll.LineStep);
        SyncBar();
    }

    /// <summary>滚轮在那一块上：吃掉这一下，按整行滚。引擎对竖滚轮的按下与松开各发一下，两下都吃，理由同 <see cref="LineScrollText"/>。</summary>
    private void OnClipInput(InputEvent @event)
    {
        if (WheelNotches(@event) is { } notches)
        {
            _clip.AcceptEvent();
            ScrollTo(LineScroll.Wheel(Top, notches, Lines, _visible));
        }
    }

    /// <summary>条那一列：按住左键拖钮（点在槽上，钮的中间跳到那一点），滚轮也滚。都停在整行上。</summary>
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

    /// <summary>照现在几行、滚到哪摆条：放得下时槽与钮都藏起来，那一列空着。</summary>
    private void SyncBar()
    {
        var shown = LineScroll.BarShown(Lines, _visible);
        _track.Visible = shown;
        _knob.Visible = shown;
        if (!shown)
        {
            return;
        }

        var (offset, length) = LineScroll.Knob(Top, Lines, _visible, _minKnob);
        _knob.Position = new Vector2(0, offset);
        _knob.Size = new Vector2(LineScroll.BarWidth, length);
    }
}
