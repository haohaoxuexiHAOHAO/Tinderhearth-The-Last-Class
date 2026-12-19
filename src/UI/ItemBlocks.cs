using System.Globalization;
using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 货物箱、收购这几页拼格子与一块块东西用的件：格子框、拿起来那一张、悬停那一张、稀有度那一圈与品质点，与背包页同一个画法。
/// </summary>
/// <remarks>
/// 一块是格子框（大东西把同一张件按九宫格拉开）、悬停那一张（盖在格子框上、压在图下面，起先藏着）、稀有度那一圈、
/// 图（图还是「暂无」时写名字的第一个字）、品质点、件数；件数在右下、品质点在左下（设计仓 production/界面绘制约定.md）。尺寸全从 <see cref="BagPageLayout"/> 取，
/// 颜色读那一档自己声明的显示色，这里不设一个颜色、不定一个尺寸。游戏菜单里的背包页另有一套（<see cref="BagPageView"/>），
/// 它多了锁着的格子与跟着走的那一块。
/// </remarks>
public sealed class ItemBlocks
{
    private readonly UIArt _art;
    private readonly ItemIconResolver _icons;
    private readonly Palette _palette;
    private readonly NinePiece _rarityRing;

    /// <param name="art">素材资源：格子各态与几样框从这里取，缺一张当场报。</param>
    /// <param name="icons">按物品标识与品质取图标。</param>
    /// <param name="palette">色板：稀有度框与品质点按档位声明的显示色染。</param>
    public ItemBlocks(UIArt art, ItemIconResolver icons, Palette palette)
    {
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        Frame = Nine(art.KitSlotNormal, "kit/slot_normal");
        HeldFrame = Nine(art.KitSlotHeld, "kit/slot_held");
        HoverFrame = Nine(art.KitSlotFocus, "kit/slot_focus");
        _rarityRing = Nine(art.KitRarityEdge, "kit/rarity_edge");
        SlotNormal = Frame.Texture!;
        SlotFocus = HoverFrame.Texture!;
    }

    /// <summary>格子框：一块的底。</summary>
    public NinePiece Frame { get; }

    /// <summary>拿起来那一张格子框：拿起来、选中的那一块换成它，指着它时不换成悬停那一张。</summary>
    public NinePiece HeldFrame { get; }

    /// <summary>悬停那一张格子框：鼠标指着与焦点停着是同一个样子，是一整张，盖在格子框上。</summary>
    public NinePiece HoverFrame { get; }

    /// <summary>空格子那一张。</summary>
    public Texture2D SlotNormal { get; }

    /// <summary>空格子悬停那一张。</summary>
    public Texture2D SlotFocus { get; }

    /// <summary>素材资源：件数那几个小字从这里取字形。</summary>
    public UIArt Art => _art;

    /// <summary>
    /// 在 <paramref name="root"/> 上铺一块：宽 <paramref name="width"/>、高 <paramref name="height"/> 格，画 <paramref name="content"/>。
    /// 交回格子框（换拿起来那一张用）与悬停那一张（起先藏着）。<paramref name="root"/> 要先摆好位置、设好大小。
    /// </summary>
    public (NinePatchRect Frame, NinePatchRect Focus) Dress(Control root, int width, int height, BagCell content)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(content);

        var size = BagPageLayout.BlockSize(width, height);
        var whole = new Vector2(size.Width, size.Height);
        var frame = Stretched(Frame, "Frame", Vector2.Zero, whole);
        root.AddChild(frame);

        // 悬停那一张是一整张格子框：盖在格子框上、压在图下面。
        var focus = Stretched(HoverFrame, "Focus", Vector2.Zero, whole);
        focus.Visible = false;
        root.AddChild(focus);

        var picture = BagPageLayout.PictureSize(width, height);
        var pictureSize = new Vector2(picture.Width, picture.Height);
        var offset = At(BagPageLayout.PictureOffset(width, height));
        var ring = new Vector2(UIMetrics.CellInset, UIMetrics.CellInset);
        var rarity = Stretched(_rarityRing, "Rarity", offset - ring, pictureSize + (2 * ring));
        rarity.Modulate = ColorOf(content.RarityColor);
        root.AddChild(rarity);

        var look = _icons(content.ItemId, content.QualityId);
        if (look.Texture is { } texture)
        {
            root.AddChild(new TextureRect
            {
                Name = "Icon",
                StretchMode = TextureRect.StretchModeEnum.Keep,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = offset,
                Size = pictureSize,
                Texture = texture,
            });
        }
        else
        {
            // 深色的格子底上配浅色的正文字，那一对在主题里，这里不设。
            root.AddChild(new Label
            {
                Name = "Placeholder",
                Text = look.Placeholder,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = offset,
                Size = pictureSize,
            });
        }

        if (content.QualityColor is { } quality)
        {
            var pipTexture = HudPlace.Piece(_art.KitPipLarge, "kit/pip_large");
            var pip = HudPlace.Picture(pipTexture, "kit/pip_large");
            pip.Name = "Pip";
            pip.Position = new Vector2(BagPageLayout.PipInset, size.Height - BagPageLayout.PipInset - pipTexture.GetHeight());
            pip.Modulate = ColorOf(quality);
            root.AddChild(pip);
        }

        if (content.ShowsCount)
        {
            var count = new MiniText(_art, MiniText.Corner.BottomRight)
            {
                Name = "Count",
                Text = content.Count.ToString(CultureInfo.InvariantCulture),
            };
            root.AddChild(count);
            count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.Minsize, HudLayout.CellCornerInset);
        }

        return (frame, focus);
    }

    /// <summary>按钮本身不画东西：各态都是空的样式盒，样子由叠在上面的件画；指针照可点的样子换。</summary>
    public static void Plain(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"])
        {
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        CursorSkin.ApplyButtonShape(button);
    }

    /// <summary>一片里的一层：跟着那一片一样大，自己不接鼠标。</summary>
    public static Control Layer(Control parent, string name)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(layer);
        layer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return layer;
    }

    /// <summary>一张按九宫格拉开的件，边距照素材资源里那一格。</summary>
    public static NinePatchRect Stretched(NinePiece piece, string name, Vector2 position, Vector2 size)
    {
        var rect = new NinePatchRect { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore, Position = position, Size = size };
        Wear(rect, piece);
        return rect;
    }

    /// <summary>换一张件：图与九宫格边距一起换。</summary>
    public static void Wear(NinePatchRect rect, NinePiece piece)
    {
        ArgumentNullException.ThrowIfNull(rect);
        ArgumentNullException.ThrowIfNull(piece);
        rect.Texture = piece.Texture;
        rect.PatchMarginLeft = piece.Left;
        rect.PatchMarginTop = piece.Top;
        rect.PatchMarginRight = piece.Right;
        rect.PatchMarginBottom = piece.Bottom;
    }

    public static Vector2 At(PixelPoint point) => new(point.X, point.Y);

    /// <summary>取一张拉得开的件；缺图当场报，说清缺哪一张。</summary>
    private static NinePiece Nine(NinePiece? piece, string name)
    {
        _ = HudPlace.Piece(piece?.Texture, name);
        return piece!;
    }

    /// <summary>档位声明的显示色是色板里一项的名字；载入物品时核过在色板里，取不到就是读的不是同一份色板。</summary>
    private Color ColorOf(string entry) =>
        _palette.Entries.TryGetValue(entry, out var color)
            ? PixelTheme.ToColor(color)
            : throw new InvalidOperationException($"色板里没有「{entry}」—— 物品载入时应当已经核过");
}
