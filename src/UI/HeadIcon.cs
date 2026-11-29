using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>一个角色的小头像：出手顺序那一排、队友那一块放的那一张。在 Godot 里存成 .tres，由作者配，一个角色一份。</summary>
/// <remarks>
/// 资源上写它是哪个角色，角色定义上没有这一格，理由同 <see cref="StatusIcon"/>。小头像放 <c>assets/self-drawn/icons/head/</c>，
/// 文件名取角色的标识（设计仓 production/界面绘制约定.md 的「文件放哪、叫什么」一节），装进头像框中间那一格。
/// </remarks>
[GlobalClass]
public partial class HeadIcon : Resource
{
    /// <summary>它配的是哪一个角色，写那份角色定义里的标识，例如 jin。</summary>
    [Export]
    public string CharacterId { get; set; } = "";

    /// <summary>「暂无」：这个角色的小头像还没画。勾上它，Picture 留空，头像框里写那个角色名字的第一个字。</summary>
    /// <remarks>要显式勾，不拿空着的 Picture 当暂无，理由同 <see cref="StatusIcon.NotDrawnYet"/>。</remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那张小头像，小图标那一档大。</summary>
    [Export]
    public Texture2D? Picture { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    public PictureEntry ToEntry() => new(CharacterId, PictureSizes.Of(Picture), NotDrawnYet);
}
