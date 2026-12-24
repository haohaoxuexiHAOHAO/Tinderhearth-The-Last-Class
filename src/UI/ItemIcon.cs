using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一样东西在格子里画什么：画好的那张图标，或者图还是「暂无」时写的那一个字。两样恰好有一样。</summary>
/// <remarks>写哪一个字由 <see cref="IconPlaceholder"/> 定；画字的那一处要按图标那一块的大小居中写，不另找地方。</remarks>
public sealed record ItemPicture
{
    private ItemPicture(Texture2D? texture, string? placeholder)
    {
        Texture = texture;
        Placeholder = placeholder;
    }

    /// <summary>画好的那张图标；图还是「暂无」时为 <c>null</c>。</summary>
    public Texture2D? Texture { get; }

    /// <summary>图还是「暂无」时格子里写的那一个字；画好了时为 <c>null</c>。</summary>
    public string? Placeholder { get; }

    /// <summary>画这一张。</summary>
    public static ItemPicture Drawn(Texture2D texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        return new ItemPicture(texture, null);
    }

    /// <summary>图还没画：写这一个字。</summary>
    public static ItemPicture NotDrawnYet(string placeholder)
    {
        ArgumentException.ThrowIfNullOrEmpty(placeholder);
        return new ItemPicture(null, placeholder);
    }
}

/// <summary>拿一样东西的标识换它在格子里画什么。每一样在册的东西都有图标资源（载入时核过），所以它不返回空。</summary>
/// <remarks>
/// 随身栏与背包页都按它取：图标那张表属于内容，由装东西的那一方持有，界面层只问、不存。
/// 同一种东西品质高低都画同一张；变异出来的是另一种物品，按它自己的标识取。
/// </remarks>
public delegate ItemPicture ItemIconResolver(string itemId);

/// <summary>一个物品的图标。在 Godot 里存成 .tres，由作者配，一个物品一份。</summary>
/// <remarks>
/// 资源上写它是哪个物品，物品定义上没有这一格（设计仓 design/物品系统.md 字段表的「图标」一行）。
/// 与作物素材同一个做法：长什么样归作者在 Godot 里配，规则层只看图标配没配、配的那一张多大（<see cref="ToEntry"/>），
/// 缺不缺、重不重、尺寸与占地对不对得上，由 <see cref="ItemIconCheck.Problems"/> 在载入时一次全报。
/// </remarks>
[GlobalClass]
public partial class ItemIcon : Resource
{
    /// <summary>它配的是哪一个物品。要和那份物品定义里的标识逐字符一致。</summary>
    /// <remarks>靠标识配对，不靠在检查器里排顺序：顺序对不上不报错，只表现为种子画成了别的种子。</remarks>
    [Export]
    public string ItemId { get; set; } = "";

    /// <summary>「暂无」：这一样东西的图还没画。勾上它，图标那一格留空，格子里写那一样名字的第一个字。</summary>
    /// <remarks>
    /// 要显式勾，不拿空着的图标那一格当暂无：空着与漏填长得一样，而漏填不报错（设计仓 production/像素绘制原则.md 的
    /// 「像素基准」一节）。勾了又配了图当场报错，启动日志列出还剩哪几样是暂无，都在 <see cref="ItemIconCheck"/>。
    /// </remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>图标那一张。这一种东西不论品质高低都画它。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份图标配了什么：给哪一个物品、图标配没配、配的那一张多大。交给 <see cref="ItemIconCheck"/> 核。</summary>
    /// <remarks>
    /// 尺寸取贴图自己报的宽高。从一张大图上框出来的那种（AtlasTexture）报的是框的宽高再加上它的 Margin
    /// （引擎源码 AtlasTexture::get_width），所以 Margin 填了数，核的就是加上之后的大小。
    /// </remarks>
    public ItemIconEntry ToEntry() => new(ItemId, SizeOf(Icon), NotDrawnYet);

    private static IconSize? SizeOf(Texture2D? texture) =>
        texture is null ? null : new IconSize(Width: texture.GetWidth(), Height: texture.GetHeight());
}
