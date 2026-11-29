using Godot;
using Tinderhearth.UI;

namespace Tinderhearth.World;

/// <summary>场景里一层还没画的图块：挂在那一层 TileMapLayer 上，跑起来每一格画统一占位框，启动日志里列一行。</summary>
/// <remarks>
/// 口径与 <see cref="NotDrawnYetSprite"/> 相同：「还没画」要显式写出来，挂着这个脚本，就是这一层写了「暂无」。哪几格摆了图块
/// 照常在这一层上刷，代码照常读；跑起来时把这一层图块表里的每一张图换成同样大小、每一格描一圈边的那一张
/// （<see cref="NotDrawnYetArt.Outline"/>），所以每一格画的是同一个框，不画剪影。编辑器里看到的还是图块表里原来那张，换图不存进场景。
///
/// 图画好了，换上画好的图块表重刷这一层，再把这个脚本卸下。
/// </remarks>
public sealed partial class NotDrawnYetTiles : TileMapLayer
{
    public override void _Ready()
    {
        var tiles = TileSet ?? throw new InvalidOperationException(
            $"{nameof(NotDrawnYetTiles)}（节点 {Name}）还没有 TileSet —— 没有图块表就刷不了格子，也画不出占位框");

        var copy = (TileSet)tiles.Duplicate(true);
        var sheets = 0;
        for (var i = 0; i < copy.GetSourceCount(); i++)
        {
            if (copy.GetSource(copy.GetSourceId(i)) is TileSetAtlasSource { Texture: { } texture } atlas)
            {
                atlas.Texture = Boxed(atlas, texture);
                sheets++;
            }
        }

        if (sheets == 0)
        {
            throw new InvalidOperationException(
                $"{nameof(NotDrawnYetTiles)}（节点 {Name}）的 TileSet 里一张图块表都没有 —— 占位框按图块表上每一格的大小画");
        }

        TileSet = copy;
        var where = Owner is null ? Name.ToString() : Owner.GetPathTo(this).ToString();
        GD.Print("[素材] ", where, " 的图块还是「暂无」，每一格先画一个 ", copy.TileSize.X, "×", copy.TileSize.Y, " 的占位框");
    }

    /// <summary>与这张图块表一样大的一张：表上每一格各描一圈边，其余透明。</summary>
    private static ImageTexture Boxed(TileSetAtlasSource atlas, Texture2D texture)
    {
        var image = Image.CreateEmpty(texture.GetWidth(), texture.GetHeight(), false, Image.Format.Rgba8);
        for (var i = 0; i < atlas.GetTilesCount(); i++)
        {
            NotDrawnYetArt.Outline(image, atlas.GetTileTextureRegion(atlas.GetTileId(i)));
        }

        return ImageTexture.CreateFromImage(image);
    }
}
