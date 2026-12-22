using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>一张贴图哪几个像素画了东西，读成规则层的 <see cref="PixelMask"/>：不透明度大于 0 的算画了。</summary>
/// <remarks>讨伐时特效叠没叠上别人照它算（<see cref="BattleEffectLayout.Opacity"/>）。开打时读一遍，跑着时不再读图。</remarks>
internal static class PictureMasks
{
    /// <summary>读那一张；读不出像素当场报错。</summary>
    /// <remarks>
    /// 读出来的那份像素读完当场放掉（<c>using</c>），不留给垃圾回收：留着的话，退出游戏时回收线程跟引擎的关闭撞上，
    /// 报「Leaked unsafe reference」后崩掉（实测）。
    /// </remarks>
    public static PixelMask Of(Texture2D texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        using var image = texture.GetImage() ?? throw new InvalidOperationException(
            $"{texture.ResourcePath} 读不出像素 —— 那张图要按无损导入（项目里图的默认导入就是）");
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
        var drawn = new bool[image.GetWidth() * image.GetHeight()];
        for (var i = 0; i < drawn.Length; i++)
        {
            drawn[i] = data[(4 * i) + 3] > 0;
        }

        return new PixelMask(image.GetWidth(), image.GetHeight(), drawn);
    }
}
