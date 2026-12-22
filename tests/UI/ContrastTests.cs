using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 每一处字与底的对比度到 4.5:1（WCAG 1.4.3）：字色是 <see cref="HudPalette"/> 那几档，底是那一件界面件中间那一点，
/// 从磁盘上那张图里读。不可用的控件不受这一条管，不列。
/// </summary>
/// <remarks>
/// 下面那张表就是设计仓 production/界面绘制约定.md「排版：间距、行宽、行距与字色」那张字色表的出处：作者换了一件的底色、
/// 或者改了一档字色，这条点名是哪一对、差多少。界面上新添一种字配底的搭法，往这张表里加一行。
/// </remarks>
public class ContrastTests
{
    private static readonly string UIDirectory = Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui");

    private static readonly (string InkName, PaletteEntry Ink, string Piece, string Use)[] Pairs =
    [
        (nameof(HudPalette.Ink), HudPalette.Ink, "kit/frame_thin_dark", "HUD 各块、讨伐那一屏的目标"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "world/bubble", "头顶的气泡"),
        (nameof(HudPalette.PopupInk), HudPalette.PopupInk, "kit/popup_dark", "顶层页签的名字"),
        (nameof(HudPalette.PopupInk), HudPalette.PopupInk, "kit/tab_focus", "悬停与焦点那一态的子页签"),
        (nameof(HudPalette.SubTabInk), HudPalette.SubTabInk, "kit/tab_normal", "没选中的子页签"),
        (nameof(HudPalette.ButtonInk), HudPalette.ButtonInk, "kit/tab_selected", "选中的子页签"),
        (nameof(HudPalette.ButtonInk), HudPalette.ButtonInk, "kit/button_normal", "带字按钮：常态"),
        (nameof(HudPalette.ButtonInk), HudPalette.ButtonInk, "kit/button_focus", "带字按钮：悬停与焦点"),
        (nameof(HudPalette.ButtonInk), HudPalette.ButtonInk, "kit/button_pressed", "带字按钮：按下"),
        (nameof(HudPalette.ButtonInk), HudPalette.ButtonInk, "kit/box_title", "名字带"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "kit/parchment", "内容区与压在面板上的弹窗"),
        (nameof(HudPalette.PaperSoft), HudPalette.PaperSoft, "kit/parchment", "内容区里次要的字"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "kit/frame_thin_light", "战斗日志与技能说明"),
        (nameof(HudPalette.PaperEmphasis), HudPalette.PaperEmphasis, "kit/frame_thin_light", "战斗日志与技能说明里标出来的技能名与状态名"),
        (nameof(HudPalette.PaperEmphasis), HudPalette.PaperEmphasis, "kit/parchment", "内容区里标出来的那一段"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "hud/portrait_frame", "出手顺序里还没画的小头像写的那个字"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "kit/row_selected", "列表里选中的那一行"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "kit/text_field", "输入框"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "kit/text_field_focus", "输入框：正在输入"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "world/hint_frame", "引导提示"),
        (nameof(HudPalette.PaperInk), HudPalette.PaperInk, "glyph/keycap", "按键提示的键帽"),
    ];

    [Fact]
    public void 每一处字与底都到四点五比一()
    {
        var problems = new List<string>();
        foreach (var (inkName, ink, piece, use) in Pairs)
        {
            if (Background(piece) is not { } background)
            {
                problems.Add($"{piece}：中间那一点是透明的，读不出底色（{use}）");
                continue;
            }

            var ratio = Contrast(ink.Color, background);
            if (ratio < 4.5)
            {
                problems.Add($"{use}：{inkName}（{ink.Name}）在 {piece} 的底上只有 {ratio:0.00}:1");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void 右上角那一块写字的几格到四点五比一()
    {
        // 那一块是一整张图，正中那一点不在字条上，照写字的那几格各取正中那一点。
        var image = PngPixels.Read(Path.Combine(UIDirectory, "hud", "day_panel.png"));
        HudRect[] cells = [DayPanelLayout.DayLine, DayPanelLayout.Gold, DayPanelLayout.Silver, DayPanelLayout.Copper];
        var problems = new List<string>();
        foreach (var cell in cells)
        {
            var (r, g, b, a) = image.At(cell.X + (cell.Width / 2), cell.Y + (cell.Height / 2));
            var ratio = a == 0 ? 0 : Contrast(HudPalette.PaperInk.Color, new PixelColor(r, g, b));
            if (ratio < 4.5)
            {
                problems.Add($"hud/day_panel 的 {cell}：{nameof(HudPalette.PaperInk)}（{HudPalette.PaperInk.Name}）只有 {ratio:0.00}:1");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void 算法对得上WCAG_到不了的那一对也算得出来()
    {
        // rust 1 在 soil 8 上 9.40:1、sky 5 在 ember 2.5 上 4.06:1，是拿 WCAG 的公式另算的（设计仓界面绘制约定那张字色表）。
        Assert.Equal(9.40, Contrast(HudPalette.PaperInk.Color, HudPalette.SubTabInk.Color), 2);
        Assert.Equal(4.06, Contrast(HudPalette.Ink.Color, Background("kit/popup_dark")!.Value), 2);
    }

    /// <summary>两种颜色的对比度（WCAG 2 的相对亮度）。</summary>
    internal static double Contrast(PixelColor a, PixelColor b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>那一件中间那一点的颜色；透明就是 <c>null</c>。</summary>
    private static PixelColor? Background(string piece)
    {
        var image = PngPixels.Read(Path.Combine(UIDirectory, $"{piece}.png"));
        var (r, g, b, a) = image.At(image.Width / 2, image.Height / 2);
        return a == 0 ? null : new PixelColor(r, g, b);
    }

    private static double Luminance(PixelColor c) =>
        (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));

    private static double Channel(byte value)
    {
        var s = value / 255.0;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
