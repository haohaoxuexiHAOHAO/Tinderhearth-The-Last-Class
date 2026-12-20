using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一季的季节图标：右上角那一块的季节格盖的那一张。在 Godot 里存成 .tres，一季一份。</summary>
/// <remarks>
/// 资源上写它是哪一季，理由同 <see cref="StatusIcon"/>：从季节图标表 <c>assets/self-drawn/icons/season/season.png</c> 上框出那一格
/// （AtlasTexture），存在表的同一目录，文件名取那一季的标识。四季都要有，缺不缺、重不重、多大由 <see cref="PictureSetCheck"/>
/// 在基地启动时一次全报。
/// </remarks>
[GlobalClass]
public partial class SeasonIcon : Resource
{
    /// <summary>它配的是哪一季：spring、summer、autumn、winter 之一（<see cref="DayPanelView.SeasonIdOf"/>）。</summary>
    [Export]
    public string SeasonId { get; set; } = "";

    /// <summary>「暂无」：这一季的图标还没画。勾上它，Icon 留空，季节格写那一季名字的第一个字。</summary>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那张季节图标，小图标那一档大、整格不透明，盖满季节格。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    public PictureEntry ToEntry() => new(SeasonId, PictureSizes.Of(Icon), NotDrawnYet);
}
