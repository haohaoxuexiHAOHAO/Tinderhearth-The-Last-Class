using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// HUD 几块共用的那几样：照规则层的放置（<see cref="HudLayout.PlacementOf"/>）贴角、造画好的框、摆画好的件。
/// 基地那一块、随身栏与讨伐那一屏共用这一处。
/// </summary>
internal static class HudPlace
{
    // 认过、没问题的那几张槽：同一张只认一次。
    private static readonly HashSet<Texture2D> CheckedTracks = [];
    /// <summary>
    /// 先贴角，再按放置往里挪那两段距离。锚点跟着视口走，逻辑宽度撑开时贴右的那几块自动跟着走；居中的那一块
    /// 每次照父节点此刻的宽重算，所以要在尺寸变了的时候再调一次（随身栏那一块就是这么接的）。
    /// </summary>
    /// <remarks>
    /// 每次都从锚点预设重算一遍偏移再挪，所以尺寸一变就重摆也是幂等的。必须用
    /// <c>SetAnchorsAndOffsetsPreset</c>：实测对已经在树里的节点调 <c>SetAnchorsPreset</c>，引擎会改写偏移去
    /// 保住当前那个 0×0 的矩形，锚点对了尺寸还是 0×0，而且不报错。尺寸取的是这一块的最小尺寸，而块的
    /// 最小尺寸就是 <see cref="HudLayout.SizeOf"/>（块自己的 <c>CustomMinimumSize</c>）。
    /// </remarks>
    public static void Apply(Control block, HudPlacement placement)
    {
        // 居中的块先贴左下，再照规则层那一条往右挪到整像素上：不用引擎的居中锚点，理由见 HudAnchor。
        var preset = placement.Anchor switch
        {
            HudAnchor.TopLeft => Control.LayoutPreset.TopLeft,
            HudAnchor.TopRight => Control.LayoutPreset.TopRight,
            HudAnchor.BottomLeft or HudAnchor.BottomCenter => Control.LayoutPreset.BottomLeft,
            HudAnchor.BottomRight => Control.LayoutPreset.BottomRight,
            _ => throw new ArgumentOutOfRangeException(nameof(placement), $"没有这个位置：{placement.Anchor}"),
        };
        block.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize);

        var dx = placement.Anchor switch
        {
            HudAnchor.TopLeft or HudAnchor.BottomLeft => placement.InsetX,
            HudAnchor.BottomCenter => HudLayout.CenteredX(
                Mathf.RoundToInt(block.GetParentAreaSize().X), Mathf.RoundToInt(block.Size.X)) + placement.InsetX,
            _ => -placement.InsetX,
        };
        var dy = placement.Anchor is HudAnchor.TopLeft or HudAnchor.TopRight ? placement.InsetY : -placement.InsetY;
        block.OffsetLeft += dx;
        block.OffsetRight += dx;
        block.OffsetTop += dy;
        block.OffsetBottom += dy;
    }

    /// <summary>
    /// 造一块的底：作者画的 HUD 深色底（<c>kit/frame_thin_dark</c>），外框尺寸取 <see cref="HudLayout.SizeOf"/>。
    /// 随身栏那一条不垫底，不走这里。
    /// </summary>
    /// <remarks>
    /// 框的贴图边距读素材资源那一格，作者重画边框时在检查器里改；字与格子离框多远是框边，按 <see cref="HudLayout.InsetOf"/>
    /// 给 —— 两样分开，改边框粗细不会顺带挪动里面的东西。
    /// </remarks>
    public static PanelContainer Frame(HudBlock block, UIArt art)
    {
        var size = HudLayout.SizeOf(block);
        var (insetX, insetY) = HudLayout.InsetOf(block);

        var frame = new PanelContainer
        {
            Name = block.ToString(),
            CustomMinimumSize = new Vector2(size.Width, size.Height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        frame.AddThemeStyleboxOverride("panel", PixelTheme.Box(art.KitFrameThinDark, insetX, insetY));
        return frame;
    }

    /// <summary>
    /// 一张作者画的件，原尺寸摆、不吃鼠标。素材资源启动时核过，这里取不到就是没核。
    /// </summary>
    /// <remarks>不要碰 <c>TextureFilter</c>，项目级的最近邻过滤是像素清晰的唯一依靠。</remarks>
    public static TextureRect Picture(Texture2D? texture, string piece) => new()
    {
        Name = "Art",
        Texture = texture ?? throw new InvalidOperationException($"素材资源里少了「{piece}」—— 应当已在启动时核过"),
        StretchMode = TextureRect.StretchModeEnum.Keep,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>取一张作者画的件。素材资源启动时核过，这里取不到就是没核。</summary>
    public static Texture2D Piece(Texture2D? texture, string piece) =>
        texture ?? throw new InvalidOperationException($"素材资源里少了「{piece}」—— 应当已在启动时核过");

    /// <summary>
    /// 认一遍资源条的槽里放填充的那一片：照那一档颜色认，要正好在 <see cref="HudLayout"/> 那两个边距围出的那一块，
    /// 对不上当场报错（<see cref="GaugeChannelCheck"/>）。填充照那两个边距摆，不照图去找。同一张槽只认一次。
    /// </summary>
    public static void RequireChannel(Texture2D track, string piece)
    {
        if (CheckedTracks.Contains(track))
        {
            return;
        }

        var image = track.GetImage() ?? throw new InvalidOperationException(
            $"资源条的槽 {piece}（{track.ResourcePath}）读不出像素 —— 那张图要按无损导入（项目里界面件的默认导入就是）");
        if (image.IsCompressed())
        {
            image.Decompress();
        }

        image.Convert(Image.Format.Rgba8);
        var channel = PixelTheme.ToColor(HudPalette.GaugeChannel);
        var problem = GaugeChannelCheck.ProblemOf(piece, image.GetWidth(), image.GetHeight(), (x, y) =>
        {
            var pixel = image.GetPixel(x, y);
            return pixel.A8 == channel.A8 && pixel.R8 == channel.R8 && pixel.G8 == channel.G8 && pixel.B8 == channel.B8;
        });
        if (problem is not null)
        {
            throw new InvalidOperationException(problem);
        }

        CheckedTracks.Add(track);
    }

    /// <summary>
    /// 一件作者画的九宫格件做成一块拉得开的图：边距读素材资源那一格，中段平铺还是拉伸由调用方按那张图的画法给。
    /// </summary>
    /// <remarks>
    /// 中段带花纹的（竖滚动条滑块上那几道纹）只许平铺，拉伸会把花纹拉花；中段每一行或每一列都一样的（资源条的几张槽），
    /// 平铺与拉伸画出来一样。
    /// </remarks>
    public static NinePatchRect Stretch(NinePiece? piece, string name, NinePatchRect.AxisStretchMode mode)
    {
        var nine = piece ?? throw new InvalidOperationException($"素材资源里少了「{name}」—— 应当已在启动时核过");
        return new NinePatchRect
        {
            Name = "Art",
            Texture = Piece(nine.Texture, name),
            PatchMarginLeft = nine.Left,
            PatchMarginTop = nine.Top,
            PatchMarginRight = nine.Right,
            PatchMarginBottom = nine.Bottom,
            AxisStretchHorizontal = mode,
            AxisStretchVertical = mode,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
