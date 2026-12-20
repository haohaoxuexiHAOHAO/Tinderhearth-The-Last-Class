using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>没见过的东西画的那一张：一张小图标，现在画在敌人还没放过的技能上。在 Godot 里存成 .tres，由作者配，全游戏一份。</summary>
/// <remarks>
/// 放 <c>assets/self-drawn/icons/unknown.tres</c>，图放同一个目录的 <c>unknown.png</c>，小图标那一档大。画什么由作者定。
/// 还没画就勾「暂无」，那一格写「未知」的第一个字，理由同 <see cref="StatusIcon.NotDrawnYet"/>。
/// 配得对不对由 <see cref="PictureSetCheck"/> 在开打时核，与技能图标同一道。
/// </remarks>
[GlobalClass]
public partial class UnknownIcon : Resource
{
    /// <summary>「暂无」：这一张还没画。勾上它，Icon 留空。</summary>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那张小图标。</summary>
    [Export]
    public Texture2D? Icon { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    /// <param name="id">报错时它叫什么。</param>
    public PictureEntry ToEntry(string id) => new(id, PictureSizes.Of(Icon), NotDrawnYet);
}
