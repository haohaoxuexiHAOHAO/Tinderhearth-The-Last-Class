using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 羊皮纸那种底：四个角原样，每条边上作者画的缺口与深浅条整处搬到随机位置、中间用平的那一段连起来，中间一色铺满。
/// </summary>
/// <remarks>
/// Godot 自带的九宫格（<see cref="StyleBoxTexture"/>）只会拉或铺，所以这里覆写样式盒的 <see cref="_Draw"/>，由
/// <see cref="PixelTheme"/> 挂进内容区与弹窗那两个类型变体；作者搭的节点照旧写 ContentInset，不用换。
///
/// 随机的种子跟着正在画它的那个节点走（<see cref="StyleBox.GetCurrentItemDrawn"/>）：节点上有
/// <see cref="BoardKeyMeta"/> 就用那一项，没有就用节点路径。同一块板每次打开都一样，换一块板、换一页不一样。
/// 每条边怎么排在规则层（<see cref="ParchmentLayout"/>），这里照着画：一截就是源图上那一条横截面拉成那么长，
/// 那一条只有一像素宽，拉多长每一格都是原样。
/// </remarks>
public partial class ParchmentBox : StyleBox
{
    /// <summary>
    /// 节点上这一项有值，种子就只看它、不看节点路径：一个节点先后当几块板用（游戏菜单的内容区一页一块），
    /// 或者同一块板在几个场景里都有（游戏菜单的每一页），就给它这一项。
    /// </summary>
    public const string BoardKeyMeta = "parchment_board";

    private readonly Dictionary<string, Drawn> _drawn = [];
    private Texture2D? _texture;
    private ParchmentModel? _model;
    private ParchmentRanges? _ranges;

    /// <summary>引擎要的无参构造。主题里用的那几个由 <see cref="From"/> 造。</summary>
    public ParchmentBox()
    {
    }

    /// <summary>照素材资源里羊皮纸那一格造一个，内容边距由调用方按排版单位给。</summary>
    /// <remarks>那一格不对就抛：启动时 <see cref="UIArtGuard"/> 应当已经报过，走到这里说明有人没先过那一关。</remarks>
    internal static ParchmentBox From(ParchmentPiece? piece, int contentX, int contentY)
    {
        var parchment = piece ?? throw new InvalidOperationException("素材资源里少了羊皮纸那一格 —— 应当已在启动时核过");
        var texture = parchment.Texture ?? throw new InvalidOperationException("羊皮纸那一格没放图 —— 应当已在启动时核过");
        var reading = ParchmentArt.Read(ImageOf(texture), parchment.Corner);
        var problems = parchment.Ranges.Problems().Concat(reading.Problems).ToList();
        if (problems.Count > 0 || reading.Model is null)
        {
            throw new InvalidOperationException($"羊皮纸 {texture.ResourcePath} 不对：" + string.Join("；", problems));
        }

        return new ParchmentBox
        {
            _texture = texture,
            _model = reading.Model,
            _ranges = parchment.Ranges,
            ContentMarginLeft = contentX,
            ContentMarginRight = contentX,
            ContentMarginTop = contentY,
            ContentMarginBottom = contentY,
        };
    }

    /// <summary>羊皮纸那一格哪里不对，一处一条，给载入核对用。那一格空着或没放图不在这里报：缺格那一条已经报了。</summary>
    internal static IReadOnlyList<string> Problems(ParchmentPiece? piece)
    {
        if (piece?.Texture is not { } texture)
        {
            return [];
        }

        return [.. piece.Ranges.Problems(), .. ParchmentArt.Read(ImageOf(texture), piece.Corner).Problems];
    }

    /// <inheritdoc/>
    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        if (_texture is null || _model is null || _ranges is null)
        {
            throw new InvalidOperationException("这个羊皮纸底没接上图 —— 主题里的要经 ParchmentBox.From 造");
        }

        var width = (int)rect.Size.X;
        var height = (int)rect.Size.Y;
        var corner = _model.Corner;
        var sourceWidth = _texture.GetWidth();
        var sourceHeight = _texture.GetHeight();
        var texture = _texture.GetRid();
        var origin = rect.Position;
        var drawn = Layout(BoardKey(GetCurrentItemDrawn()), width, height);

        void Put(int x, int y, int w, int h, int sx, int sy, int sw, int sh) =>
            RenderingServer.CanvasItemAddTextureRectRegion(
                toCanvasItem, new Rect2(origin.X + x, origin.Y + y, w, h), texture, new Rect2(sx, sy, sw, sh));

        if (width > 2 * corner && height > 2 * corner)
        {
            Put(corner, corner, width - (2 * corner), height - (2 * corner), corner, corner, 1, 1);
        }

        foreach (var p in drawn.Top)
        {
            Put(corner + p.Start, 0, p.Length, corner, p.Source, 0, 1, corner);
        }

        foreach (var p in drawn.Bottom)
        {
            Put(corner + p.Start, height - corner, p.Length, corner, p.Source, sourceHeight - corner, 1, corner);
        }

        foreach (var p in drawn.Left)
        {
            Put(0, corner + p.Start, corner, p.Length, 0, p.Source, corner, 1);
        }

        foreach (var p in drawn.Right)
        {
            Put(width - corner, corner + p.Start, corner, p.Length, sourceWidth - corner, p.Source, corner, 1);
        }

        Put(0, 0, corner, corner, 0, 0, corner, corner);
        Put(width - corner, 0, corner, corner, sourceWidth - corner, 0, corner, corner);
        Put(0, height - corner, corner, corner, 0, sourceHeight - corner, corner, corner);
        Put(width - corner, height - corner, corner, corner, sourceWidth - corner, sourceHeight - corner, corner, corner);
    }

    /// <summary>一块板四条边各怎么排；同一块板、同样大就用上一次排的。</summary>
    private Drawn Layout(string board, int width, int height)
    {
        if (_drawn.TryGetValue(board, out var cached) && cached.Width == width && cached.Height == height)
        {
            return cached;
        }

        var across = width - (2 * _model!.Corner);
        var down = height - (2 * _model.Corner);
        IReadOnlyList<ParchmentPlaced> Lay(ParchmentSide side, int length) =>
            ParchmentLayout.Lay(_model.Of(side), length, _ranges!, ParchmentLayout.SeedOf(board, side));

        var drawn = new Drawn(width, height, Lay(ParchmentSide.Top, across), Lay(ParchmentSide.Right, down),
            Lay(ParchmentSide.Bottom, across), Lay(ParchmentSide.Left, down));
        _drawn[board] = drawn;
        return drawn;
    }

    /// <summary>板的名字：节点上有 <see cref="BoardKeyMeta"/> 就只用它，没有就用节点路径。</summary>
    private static string BoardKey(CanvasItem? item)
    {
        if (item is null)
        {
            return "";
        }

        if (item.HasMeta(BoardKeyMeta))
        {
            return item.GetMeta(BoardKeyMeta).AsString();
        }

        return item.IsInsideTree() ? item.GetPath().ToString() : item.Name.ToString();
    }

    /// <summary>把贴图读成规则层认的像素。</summary>
    private static ParchmentImage ImageOf(Texture2D texture)
    {
        var image = texture.GetImage() ?? throw new InvalidOperationException(
            $"羊皮纸 {texture.ResourcePath} 读不出像素 —— 那张图要按无损导入（项目里界面件的默认导入就是）");
        if (image.IsCompressed())
        {
            image.Decompress();
        }

        if (image.HasMipmaps())
        {
            image.ClearMipmaps();
        }

        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        var rgba = new uint[data.Length / 4];
        for (var i = 0; i < rgba.Length; i++)
        {
            rgba[i] = ((uint)data[4 * i] << 24) | ((uint)data[(4 * i) + 1] << 16) | ((uint)data[(4 * i) + 2] << 8)
                | data[(4 * i) + 3];
        }

        return new ParchmentImage(image.GetWidth(), image.GetHeight(), rgba);
    }

    private sealed record Drawn(
        int Width,
        int Height,
        IReadOnlyList<ParchmentPlaced> Top,
        IReadOnlyList<ParchmentPlaced> Right,
        IReadOnlyList<ParchmentPlaced> Bottom,
        IReadOnlyList<ParchmentPlaced> Left);
}
