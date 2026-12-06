namespace Tinderhearth.Rules.UI;

/// <summary>
/// 面板里放字的那几块怎么按整行滚：滚一下、翻一屏各走几行，滚到哪为止，细滚动条出不出现、钮多长、摆在哪。
/// </summary>
/// <remarks>
/// 规则与理由在设计仓 reference/godot/文字与文本框.md 的「按整行滚：面板里那几块」与 production/界面绘制约定.md 的
/// 「排版：间距、行宽、行距与字色」：
/// <list type="bullet">
/// <item>每一步滚整行，停下时最上面一行总是完整的：这里只按行数算滚到第几行，引擎那一侧照行号跳。</item>
/// <item>PageUp、PageDown 一下翻一屏，上一屏最后一行留在最上面，所以一屏走看得见的行数减一。</item>
/// <item>细滚动条只在字放不下时出现，它那一列一直留着：字宽不看有没有条（<see cref="TextWidth"/>），条出现时折行不变。</item>
/// <item>钮的长短按看得见的那几行占全文多少拉，摆在哪按滚到第几行占能滚的行数多少算。</item>
/// </list>
/// 一行多高、条多宽是排版单位，不是玩法数值，所以写在这里、由测试管着，理由同 <see cref="UIMetrics"/>。
/// </remarks>
public static class LineScroll
{
    /// <summary>成段的字一行占多高：字号 12 的 1.5 倍。放字那一块的高取它的整数倍，滚到底时最上面那一行也完整。</summary>
    public const int LineStep = 18;

    /// <summary>行与行之间空多少：一行占的高减去字高。引擎那一侧照它设行距。</summary>
    public const int LineGap = LineStep - UIMetrics.LineHeight;

    /// <summary>细滚动条多宽，照画好的那张槽（<c>kit/scroll_slim_track</c>）。</summary>
    public const int BarWidth = 6;

    /// <summary>细滚动条与字之间空多少。</summary>
    public const int BarGap = 4;

    /// <summary>字右边一直留着的那一列：条，加上它与字之间空的那一段。</summary>
    public const int BarColumn = BarWidth + BarGap;

    /// <summary>滚轮一格滚几行。</summary>
    public const int WheelLines = 1;

    /// <summary>一块放字的地方，字占多宽：那一块的宽减去右边一直留着的那一列，不看字放不放得下。</summary>
    /// <param name="blockWidth">那一块连同右边那一列多宽。</param>
    public static int TextWidth(int blockWidth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(blockWidth, BarColumn);
        return blockWidth - BarColumn;
    }

    /// <summary>最多滚到第几行在最上面（从 0 数）：全文的行数减去看得见的行数，放得下的是 0。</summary>
    /// <param name="lines">全文折好之后几行，段与段之间空的那一行也算。</param>
    /// <param name="visible">那一块看得见几行，至少 1。</param>
    public static int MaxTop(int lines, int visible)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lines);
        ArgumentOutOfRangeException.ThrowIfLessThan(visible, 1);
        return Math.Max(0, lines - visible);
    }

    /// <summary>最上面那一行限在 0 到 <see cref="MaxTop"/> 之间。</summary>
    public static int Clamp(int top, int lines, int visible) => Math.Clamp(top, 0, MaxTop(lines, visible));

    /// <summary>滚轮滚了几格之后，最上面是第几行。</summary>
    /// <param name="top">现在最上面是第几行。</param>
    /// <param name="notches">滚了几格，往下滚为正、往上为负。</param>
    /// <param name="lines">全文几行。</param>
    /// <param name="visible">看得见几行。</param>
    public static int Wheel(int top, int notches, int lines, int visible) =>
        Clamp(top + (notches * WheelLines), lines, visible);

    /// <summary>翻一屏走几行：看得见的行数减一，上一屏最后一行留在最上面；只看得见一行时也走一行。</summary>
    public static int PageStep(int visible)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(visible, 1);
        return Math.Max(1, visible - 1);
    }

    /// <summary>PageDown 之后最上面是第几行。</summary>
    public static int PageDown(int top, int lines, int visible) => Clamp(top + PageStep(visible), lines, visible);

    /// <summary>PageUp 之后最上面是第几行。</summary>
    public static int PageUp(int top, int lines, int visible) => Clamp(top - PageStep(visible), lines, visible);

    /// <summary>细滚动条出不出现：字放不下才出现。</summary>
    public static bool BarShown(int lines, int visible) => MaxTop(lines, visible) > 0;

    /// <summary>
    /// 钮从槽顶往下多少、多长。槽与那一块字一样高（看得见的行数乘 <see cref="LineStep"/>）；
    /// 钮长按看得见的那几行占全文多少拉，不短于 <paramref name="minLength"/>；滚到底时钮贴着槽底。放得下时是整条槽。
    /// </summary>
    /// <param name="top">现在最上面是第几行。</param>
    /// <param name="lines">全文几行。</param>
    /// <param name="visible">看得见几行。</param>
    /// <param name="minLength">钮最短多长：那张钮上下不拉伸的那两段加起来。</param>
    public static (int Offset, int Length) Knob(int top, int lines, int visible, int minLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minLength, 1);
        var track = visible * LineStep;
        var maxTop = MaxTop(lines, visible);
        if (maxTop == 0)
        {
            return (0, track);
        }

        var length = Math.Clamp(Round((double)track * visible / lines), Math.Min(minLength, track), track);
        return (Round((double)(track - length) * Clamp(top, lines, visible) / maxTop), length);
    }

    /// <summary>拖钮时，钮的中间对着槽里往下 <paramref name="y"/> 那一点，最上面该是第几行；拖出槽外的停在两头。</summary>
    /// <param name="y">从槽顶往下多少。</param>
    /// <param name="lines">全文几行。</param>
    /// <param name="visible">看得见几行。</param>
    /// <param name="minLength">钮最短多长，与 <see cref="Knob"/> 那一格同一个数。</param>
    public static int TopAt(double y, int lines, int visible, int minLength)
    {
        var (_, length) = Knob(0, lines, visible, minLength);
        var room = (visible * LineStep) - length;
        var maxTop = MaxTop(lines, visible);
        return room <= 0 || maxTop == 0 ? 0 : Clamp(Round((y - (length / 2.0)) * maxTop / room), lines, visible);
    }

    /// <summary>引擎那一侧滚到的像素换成最上面是第几行：取最近的那一整行。</summary>
    /// <param name="scrolled">从全文顶上往下滚了多少像素。</param>
    public static int TopOf(double scrolled) => Round(scrolled / LineStep);

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
