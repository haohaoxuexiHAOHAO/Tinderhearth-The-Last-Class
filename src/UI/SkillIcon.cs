using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一个技能的图标：技能栏那一格与右键看说明时框里画的那一张。在 Godot 里存成 .tres，由作者配，一个技能一份。</summary>
/// <remarks>
/// 资源上写它是哪个技能，技能定义上没有这一格，理由同 <see cref="StatusIcon"/>：哪张图配给哪个技能只在 Godot 里配，从技能图标表
/// （<c>assets/self-drawn/icons/skill/base_skills.png</c>）上框出那一格（AtlasTexture），写明标识。缺不缺、重不重、多大由
/// <see cref="PictureSetCheck"/> 在进讨伐时一次全报。
/// </remarks>
[GlobalClass]
public partial class SkillIcon : Resource
{
    /// <summary>它配的是哪一个技能，写那份技能定义里的标识（代码仓 <c>data/skills/</c> 下那个文件里的 <c>id</c>），例如 defend。</summary>
    [Export]
    public string SkillId { get; set; } = "";

    /// <summary>「暂无」：这个技能的图标还没画。勾上它，Icon 留空，技能栏那一格写那个技能名字的第一个字。</summary>
    /// <remarks>要显式勾，不拿空着的 Icon 当暂无，理由同 <see cref="StatusIcon.NotDrawnYet"/>。</remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那个图标，小图标那一档大。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    public PictureEntry ToEntry() => new(SkillId, PictureSizes.Of(Icon), NotDrawnYet);
}
