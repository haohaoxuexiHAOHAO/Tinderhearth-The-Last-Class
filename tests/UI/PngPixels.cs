using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 读界面件的像素：只认生成器写出来的那种 PNG（8 位 RGBA、不隔行），别的格式抛。
/// </summary>
/// <remarks>
/// 字与底的对比度、字摆没摆在按钮面上，要看磁盘上那张图的真像素；引擎不进测试，所以在这里自己解。
/// </remarks>
internal sealed class PngPixels
{
    private readonly byte[] _rgba;

    private PngPixels(int width, int height, byte[] rgba)
    {
        Width = width;
        Height = height;
        _rgba = rgba;
    }

    /// <summary>宽，像素。</summary>
    public int Width { get; }

    /// <summary>高，像素。</summary>
    public int Height { get; }

    /// <summary>取一个像素。</summary>
    public (byte R, byte G, byte B, byte A) At(int x, int y)
    {
        var i = ((y * Width) + x) * 4;
        return (_rgba[i], _rgba[i + 1], _rgba[i + 2], _rgba[i + 3]);
    }

    /// <summary>读一张。</summary>
    public static PngPixels Read(string file)
    {
        var bytes = File.ReadAllBytes(file);
        var (width, height) = (0, 0);
        using var compressed = new MemoryStream();
        var pos = 8;
        while (pos + 8 <= bytes.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(pos, 4));
            var type = Encoding.ASCII.GetString(bytes, pos + 4, 4);
            var data = bytes.AsSpan(pos + 8, length);
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data[..4]);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..8]);
                if (data[8] != 8 || data[9] != 6 || data[12] != 0)
                {
                    throw new InvalidDataException(
                        $"{file} 不是 8 位 RGBA、不隔行的 PNG（位深 {data[8]}，色彩类型 {data[9]}，隔行 {data[12]}）");
                }
            }
            else if (type == "IDAT")
            {
                compressed.Write(data);
            }
            else if (type == "IEND")
            {
                break;
            }

            pos += 12 + length;
        }

        compressed.Position = 0;
        var stride = width * 4;
        var raw = new byte[height * (stride + 1)];
        using (var inflate = new ZLibStream(compressed, CompressionMode.Decompress))
        {
            inflate.ReadExactly(raw);
        }

        var rgba = new byte[height * stride];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            for (var i = 0; i < stride; i++)
            {
                int value = raw[(y * (stride + 1)) + 1 + i];
                var left = i >= 4 ? rgba[(y * stride) + i - 4] : 0;
                var up = y > 0 ? rgba[((y - 1) * stride) + i] : 0;
                var upLeft = i >= 4 && y > 0 ? rgba[((y - 1) * stride) + i - 4] : 0;
                rgba[(y * stride) + i] = unchecked((byte)(filter switch
                {
                    0 => value,
                    1 => value + left,
                    2 => value + up,
                    3 => value + ((left + up) / 2),
                    4 => value + Paeth(left, up, upLeft),
                    _ => throw new InvalidDataException($"{file} 第 {y} 行的过滤方式 {filter} 不认得"),
                }));
            }
        }

        return new PngPixels(width, height, rgba);
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var p = left + up - upLeft;
        var (pa, pb, pc) = (Math.Abs(p - left), Math.Abs(p - up), Math.Abs(p - upLeft));
        return pa <= pb && pa <= pc ? left : pb <= pc ? up : upLeft;
    }
}
