using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 右边那一列画星那一行：画几颗星，星照星色染、线稿叠在上面不染，排法照 <see cref="BagPageLayout.DetailStarAt"/>；
/// 无品质的东西整行藏起来（工作区根 desc/文本展示规则.md 的「背包页」一节）。
/// </summary>
/// <remarks>一行字那么高，放在名字与稀有度那两行下面。背包页与订货、收购那两页共用它；格子上的星记在 <see cref="CellStarMark"/>。</remarks>
public sealed partial class StarRow : Control
{
    private readonly Texture2D _fill;
    private readonly Texture2D _line;
    private readonly Palette _palette;
    private int _stars;
    private Color _color;

    /// <param name="art">素材资源：小星的两张从这里取，缺一张当场报。</param>
    /// <param name="palette">色板：星色是色板里一项的名字。</param>
    public StarRow(UIArt art, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(art);
        _fill = HudPlace.Piece(art.KitStarFill, "kit/star_fill");
        _line = HudPlace.Piece(art.KitStarLine, "kit/star_line");
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        Name = "Stars";
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, UIMetrics.LineHeight);
        Visible = false;
    }

    /// <summary>画几颗星、染哪一色；无品质的东西（两样都是 <c>null</c>）把这一行藏起来。</summary>
    /// <param name="stars">几颗星。</param>
    /// <param name="colorEntry">星色：色板里一项的名字，载入物品时核过在色板里。</param>
    public void Show(int? stars, string? colorEntry)
    {
        if (stars is not { } count || colorEntry is null)
        {
            Visible = false;
            return;
        }

        _stars = count;
        _color = _palette.Entries.TryGetValue(colorEntry, out var color)
            ? PixelTheme.ToColor(color)
            : throw new InvalidOperationException($"色板里没有「{colorEntry}」—— 物品载入时应当已经核过");
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var i = 0; i < _stars; i++)
        {
            var at = BagPageLayout.DetailStarAt(i);
            var position = new Vector2(at.X, at.Y);
            DrawTexture(_fill, position, _color);
            DrawTexture(_line, position);
        }
    }
}
