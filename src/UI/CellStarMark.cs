using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 格子上的星记：一颗小星后面跟几颗星的迷你字。小星是 <c>kit/star_fill</c> 照星色染、<c>kit/star_line</c> 叠在上面不染，
/// 迷你字照件数那一套画、不染（工作区根 desc/文本展示规则.md 的「背包页」一节）。
/// </summary>
/// <remarks>
/// 背包页与货物箱、收购那几页的格子都从这里画，摆在哪全照 <see cref="BagPageLayout"/>，这里不定一个数、不设一个颜色。
/// 右边那一列画星那一行在 <see cref="StarRow"/>。
/// </remarks>
public static class CellStarMark
{
    /// <summary>在一块上画星记。<paramref name="root"/> 是那一块，左上角是它的原点。</summary>
    /// <param name="root">那一块。</param>
    /// <param name="art">素材资源：小星的两张与迷你字从这里取，缺一张当场报。</param>
    /// <param name="blockWidth">那一块多宽，像素。</param>
    /// <param name="stars">几颗星。</param>
    /// <param name="color">小星染成的颜色：星色。</param>
    public static void Add(Control root, UIArt art, int blockWidth, int stars, Color color)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(art);

        var star = BagPageLayout.CellStarAt(blockWidth, stars);
        var fill = HudPlace.Picture(HudPlace.Piece(art.KitStarFill, "kit/star_fill"), "kit/star_fill");
        fill.Name = "StarFill";
        fill.Position = new Vector2(star.X, star.Y);
        fill.Modulate = color;
        root.AddChild(fill);

        var line = HudPlace.Picture(HudPlace.Piece(art.KitStarLine, "kit/star_line"), "kit/star_line");
        line.Name = "StarLine";
        line.Position = fill.Position;
        root.AddChild(line);

        var digits = BagPageLayout.StarDigits(stars);
        var at = BagPageLayout.CellStarDigitsAt(blockWidth, stars);
        root.AddChild(new MiniText(art, MiniText.Corner.TopLeft)
        {
            Name = "StarCount",
            Text = digits,
            Position = new Vector2(at.X, at.Y),
            Size = new Vector2(MiniFont.WidthOf(digits), MiniFont.CellHeight),
        });
    }
}
