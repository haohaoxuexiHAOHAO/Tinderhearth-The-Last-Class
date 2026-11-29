using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>图还是「暂无」时画的那一张统一占位：一个只描一圈边的方框，大小与正式的图相同。</summary>
/// <remarks>
/// 口径在设计仓 production/像素绘制原则.md 的「像素基准」一节：每一样都画同一个框，不画剪影 —— 剪影会漏出形状，
/// 作者照着画时被它带偏。只描边、中间透明：作物画在耕地上，实心的框会盖住那一格干没干、湿没湿，而浇水时看的正是它。
/// 边的颜色取色板里的一档（<see cref="HudPalette.Dim"/>），不在这里写一个色板以外的颜色。
///
/// 图标那一类不用它，用文字（<see cref="IconPlaceholder"/>）。一种尺寸只做一张，之后复用。
/// </remarks>
public static class NotDrawnYetArt
{
    private static readonly Dictionary<Vector2I, Texture2D> Boxes = [];

    /// <summary>这么大的一张占位框。</summary>
    /// <param name="size">正式的图有多大，像素；两边都至少 1。</param>
    public static Texture2D Box(Vector2I size)
    {
        if (size.X < 1 || size.Y < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "占位框两边都至少 1 像素");
        }

        if (Boxes.TryGetValue(size, out var made))
        {
            return made;
        }

        var image = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
        Outline(image, new Rect2I(Vector2I.Zero, size));
        var texture = ImageTexture.CreateFromImage(image);
        Boxes[size] = texture;
        return texture;
    }

    /// <summary>在一张图上的这一块描那一圈边。一整张图块表上每一格各描一圈，用的是同一个框。</summary>
    /// <param name="image">画在这张图上，要是能逐像素写的格式。</param>
    /// <param name="rect">描哪一块，要整块落在图里，两边都至少 1。</param>
    public static void Outline(Image image, Rect2I rect)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (rect.Size.X < 1 || rect.Size.Y < 1 || !new Rect2I(Vector2I.Zero, image.GetSize()).Encloses(rect))
        {
            throw new ArgumentOutOfRangeException(nameof(rect), rect, $"占位框要整块落在 {image.GetSize()} 的图里、两边都至少 1 像素");
        }

        var edge = PixelTheme.ToColor(HudPalette.Dim.Color);
        var end = rect.End - Vector2I.One;
        for (var x = rect.Position.X; x <= end.X; x++)
        {
            image.SetPixel(x, rect.Position.Y, edge);
            image.SetPixel(x, end.Y, edge);
        }

        for (var y = rect.Position.Y; y <= end.Y; y++)
        {
            image.SetPixel(rect.Position.X, y, edge);
            image.SetPixel(end.X, y, edge);
        }
    }
}
