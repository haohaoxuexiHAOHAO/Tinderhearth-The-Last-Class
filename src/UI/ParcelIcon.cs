using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>留在原地的包裹画的那一张：一格那么大，画在敌人倒下那一格的地上。在 Godot 里存成 .tres，由作者配，全游戏一份。</summary>
/// <remarks>
/// 放 <c>assets/self-drawn/icons/parcel.tres</c>，图放同一个目录的 <c>parcel.png</c>。包裹不分稀有度，用这一张
/// （工作区根 desc/战斗规则.md 的「地上不放东西」）；画什么由作者定。还没画就勾「暂无」，那一格画一个只描边的占位框
/// （<see cref="NotDrawnYetArt"/>），理由同 <see cref="StatusIcon.NotDrawnYet"/>。配得对不对由 <see cref="PictureSetCheck"/>
/// 在出发前与开打时核。
/// </remarks>
[GlobalClass]
public partial class ParcelIcon : Resource
{
    /// <summary>「暂无」：这一张还没画。勾上它，Picture 留空。</summary>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>那一张图，要与地面的一格一样大。</summary>
    [Export]
    public Texture2D? Picture { get; set; }

    /// <summary>这份配了什么，交给 <see cref="PictureSetCheck"/> 核。</summary>
    /// <param name="id">报错时它叫什么。</param>
    public PictureEntry ToEntry(string id) => new(id, PictureSizes.Of(Picture), NotDrawnYet);
}
