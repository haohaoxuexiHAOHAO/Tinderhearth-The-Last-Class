using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Combat;

/// <summary>一张图照对照表换色：每个不透明的像素照表换成另一个颜色，透明度不动（<see cref="StatusRecolor"/>）。</summary>
/// <remarks>
/// 开打时给每个人的那几张图各做一份寒冷、诅咒、露出破绽的，挂着时换上，跑着时不再读图。照颜色的值换，所以换出来的都还在色板里。
/// 读出来的那份像素读完当场放掉，理由同 <see cref="PictureMasks"/>。
/// </remarks>
internal static class PictureRecolor
{
    /// <summary>这一张图用了哪几个颜色：不透明度大于 0 的像素，不重复。</summary>
    public static IReadOnlyList<PixelColor> ColorsOf(Texture2D texture)
    {
        using var image = Read(texture);
        var data = image.GetData();
        var colors = new HashSet<PixelColor>();
        for (var i = 0; i < data.Length; i += 4)
        {
            if (data[i + 3] > 0)
            {
                colors.Add(new PixelColor(data[i], data[i + 1], data[i + 2]));
            }
        }

        return [.. colors];
    }

    /// <summary>照这一份换色，交回一张新图。表里没有的颜色不该走到这里：先拿 <see cref="StatusRecolor.Missing"/> 核过。</summary>
    public static Texture2D Of(Texture2D texture, IReadOnlyDictionary<PixelColor, PixelColor> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        using var image = Read(texture);
        var data = image.GetData();
        for (var i = 0; i < data.Length; i += 4)
        {
            if (data[i + 3] == 0)
            {
                continue;
            }

            var to = map[new PixelColor(data[i], data[i + 1], data[i + 2])];
            (data[i], data[i + 1], data[i + 2]) = (to.R, to.G, to.B);
        }

        using var recolored = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        return ImageTexture.CreateFromImage(recolored);
    }

    private static Image Read(Texture2D texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        var image = texture.GetImage() ?? throw new InvalidOperationException(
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
        return image;
    }
}
