using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一个状态头顶画的那个小图标。在 Godot 里存成 .tres，由作者配，一个状态一份。</summary>
/// <remarks>
/// 资源上写它是哪个状态，状态那边没有这一格，与物品图标同一个做法（<see cref="ItemIcon"/>）：哪张图配给哪个状态只在 Godot 里配，
/// 从状态图标表上框出那一格（AtlasTexture），写明标识（设计仓 production/界面绘制约定.md 的「文件放哪、叫什么」一节）。
/// 缺不缺、重不重、多大由 <see cref="PictureSetCheck"/> 在载入时一次全报。
/// </remarks>
[GlobalClass]
public partial class StatusIcon : Resource
{
    /// <summary>它配的是哪一个状态，写那个状态的标识（工作区根 desc/状态.md 的「标识」那一列），例如 block。</summary>
    [Export]
    public string StatusId { get; set; } = "";

    /// <summary>「暂无」：这个状态的图标还没画。勾上它，Icon 留空，头顶写那个状态名字的第一个字。</summary>
    /// <remarks>要显式勾，不拿空着的 Icon 当暂无：空着与漏填长得一样，而漏填不报错。</remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那个小图标，小图标那一档大。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    public PictureEntry ToEntry() => new(StatusId, PictureSizes.Of(Icon), NotDrawnYet);
}

/// <summary>一张图报的像素尺寸。</summary>
internal static class PictureSizes
{
    /// <summary>贴图自己报的宽高；没配是 <c>null</c>。框出来的那种报的是框的宽高再加上它的 Margin，理由同 <see cref="ItemIcon.ToEntry"/>。</summary>
    public static PixelSize? Of(Texture2D? texture) =>
        texture is null ? null : new PixelSize(Width: texture.GetWidth(), Height: texture.GetHeight());
}
