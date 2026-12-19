using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 带字按钮的字摆在作者画的按钮面上：面的上下边就是那四张图的九宫格上下边距，按钮的高就是图的高。
/// </summary>
/// <remarks>作者重画按钮、面挪了或厚边变了，这几条先红，排版跟着改（<see cref="ButtonLayout"/>）。</remarks>
public class ButtonLayoutTests
{
    private static readonly string[] Buttons = ["button_normal", "button_focus", "button_pressed", "button_disabled"];

    [Fact]
    public void 字摆在那四张图的按钮面上()
    {
        Assert.All(Buttons, name =>
        {
            var piece = UIArtManifest.Find("kit", name);
            var nine = Assert.NotNull(piece.Nine);
            Assert.Equal(ButtonLayout.FaceTop, nine.Top);
            Assert.Equal(ButtonLayout.FaceBottom, nine.Bottom);
            Assert.Equal(ButtonLayout.Height, piece.Size.Height);
        });
    }

    [Fact]
    public void 每一态字那一行都落在按钮面上_按下那一态往下挪了也是()
    {
        // 字那一行：左右各空 PaddingX，从面的上边（按下那一态再往下挪）起一个行高。这一块里每一点都要是面的颜色，
        // 字才不压到描边或下面那截厚边上。
        var problems = new List<string>();
        foreach (var name in Buttons)
        {
            var image = PngPixels.Read(Path.Combine(RepoFiles.Root(), "assets", "self-drawn", "ui", "kit", $"{name}.png"));
            var top = ButtonLayout.FaceTop + (name == "button_pressed" ? ButtonLayout.PressedShift : 0);
            if (FirstOffFace(image, ButtonLayout.PaddingX, top, image.Width - (2 * ButtonLayout.PaddingX),
                    UIMetrics.LineHeight) is { } at)
            {
                problems.Add($"kit/{name}：字那一行的 {at} 不是按钮面的颜色");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>一块里头一个跟这一块左上角颜色不一样的点；都一样是 <c>null</c>。</summary>
    internal static (int X, int Y)? FirstOffFace(PngPixels image, int x0, int y0, int width, int height)
    {
        var face = image.At(x0, y0);
        for (var y = y0; y < y0 + height; y++)
        {
            for (var x = x0; x < x0 + width; x++)
            {
                if (image.At(x, y) != face)
                {
                    return (x, y);
                }
            }
        }

        return null;
    }
}
