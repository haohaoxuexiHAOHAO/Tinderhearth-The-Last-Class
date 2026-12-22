using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一种委托特性的小图标：讨伐那一屏左上角那一块的第三格画它。在 Godot 里存成 .tres，由作者配，一种特性一份。</summary>
/// <remarks>
/// 资源上写它是哪一种特性，委托那一份配置里没有这一格，与状态图标同一个做法（<see cref="StatusIcon"/>）：哪张图配给哪一种只在 Godot 里配。
/// 缺不缺、重不重、多大由 <see cref="PictureSetCheck"/> 一次全报：战斗区域出发那一下核一次，挂上之后再核一次。
/// </remarks>
[GlobalClass]
public partial class TraitIcon : Resource
{
    /// <summary>它配的是哪一种特性，写委托那一份配置（代码仓 data/config/commissions.json 的 traits）里的标识，例如 ordinary。</summary>
    [Export]
    public string TraitId { get; set; } = "";

    /// <summary>「暂无」：这一种特性的图标还没画。勾上它，Icon 留空，那一格写特性名字的第一个字。</summary>
    /// <remarks>要显式勾，不拿空着的 Icon 当暂无：空着与漏填长得一样，而漏填不报错。</remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那个小图标，小图标那一档大。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    public PictureEntry ToEntry() => new(TraitId, PictureSizes.Of(Icon), NotDrawnYet);
}
