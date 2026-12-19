using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 羊皮纸那一件：一张图，四个角多大，边上每一段长短的范围。四个角原样，每条边上的装饰整处搬到随机位置，
/// 中间用平的那一段连起来（<see cref="ParchmentBox"/>）。
/// </summary>
/// <remarks>
/// 角与范围跟图放在同一格里，理由同 <see cref="NinePiece"/>：它们只对这一张图有意义。每一项都要填，没填（0）
/// 或最短比最长还长，载入时由 <see cref="UIArtGuard"/> 跟别的缺格一起报；代码里不留能用的默认值。
/// 范围都是像素，两头都含。
/// </remarks>
[GlobalClass]
public partial class ParchmentPiece : Resource
{
    /// <summary>那一张图。</summary>
    [Export]
    public Texture2D? Texture { get; set; }

    /// <summary>四个角各多大，像素，正方形：这一块原样画，不搬不拉。至少 1，比图宽、图高的一半小。</summary>
    [Export]
    public int Corner { get; set; }

    /// <summary>缺口里每一段最短多长，像素，至少 1。</summary>
    [ExportGroup("缺口每一段", "Notch")]
    [Export]
    public int NotchMin { get; set; }

    /// <summary>缺口里每一段最长多长，像素，不小于最短。</summary>
    [Export]
    public int NotchMax { get; set; }

    /// <summary>深浅条里每一段最短多长，像素，至少 1。</summary>
    [ExportGroup("深浅条每一段", "Strip")]
    [Export]
    public int StripMin { get; set; }

    /// <summary>深浅条里每一段最长多长，像素，不小于最短。</summary>
    [Export]
    public int StripMax { get; set; }

    /// <summary>两处装饰之间、角与挨着它的那一处之间，平的那一段最短多长，像素，至少 1。</summary>
    [ExportGroup("两处之间平的那一段", "Gap")]
    [Export]
    public int GapMin { get; set; }

    /// <summary>平的那一段最长多长，像素，不小于最短。越长，边上的装饰越稀。</summary>
    [Export]
    public int GapMax { get; set; }

    /// <summary>填的那几个范围。</summary>
    public ParchmentRanges Ranges => new(new(NotchMin, NotchMax), new(StripMin, StripMax), new(GapMin, GapMax));
}
