using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>一个角色在战斗里的那两张图：朝左一张、朝右一张。在 Godot 里存成 .tres，由作者配，一个角色一份。</summary>
/// <remarks>
/// 战斗里不播帧动画，也不接基地与城区那一份四向图：站着、走、冲都是这两张，动作由代码做（<see cref="BattleSpot"/>），
/// 理由在设计仓 decisions/ADR-0042-战斗里每人画朝左朝右两张图.md。两张各画一张，代码不翻转。
/// 放 <c>assets/self-drawn/battle_figures/</c>，文件名取角色的标识；讨伐那一屏与战斗区域里同一个人接同一份，改图改一处。
///
/// 还没画完就勾「暂无」、两张都空着，跑起来画一个 <see cref="PictureSize"/> 那么大的占位框，与 <see cref="NotDrawnYetSprite"/> 同一个框。
/// 配得对不对由 <see cref="BattleFigureCheck"/> 在站位就绪时核。
/// </remarks>
[Tool]
[GlobalClass]
public partial class BattleFigure : Resource
{
    /// <summary>「暂无」：两张还没画完。勾上它，两张都空着，跑起来画占位框。</summary>
    /// <remarks>要显式勾，不拿空着的图当暂无，理由同 <see cref="StatusIcon.NotDrawnYet"/>。</remarks>
    [Export]
    public bool NotDrawnYet { get; set; }

    /// <summary>朝左那一张。</summary>
    [Export]
    public Texture2D? FacingLeft { get; set; }

    /// <summary>朝右那一张。</summary>
    [Export]
    public Texture2D? FacingRight { get; set; }

    /// <summary>这两张图多大，像素：两张都要正好这么大；还没画时占位框画成这么大。</summary>
    [Export]
    public Vector2I PictureSize { get; set; }

    /// <summary>这一份配得对不对，一行一处；全对是空的。</summary>
    public IReadOnlyList<string> Problems() =>
        BattleFigureCheck.Problems(
            NotDrawnYet, PictureSizes.Of(FacingLeft), PictureSizes.Of(FacingRight), new PixelSize(PictureSize.X, PictureSize.Y));

    /// <summary>朝这一边时画哪一张。勾了暂无的不该问到这里，问到了就是调用方没先看 <see cref="NotDrawnYet"/>。</summary>
    public Texture2D PictureFor(BattleFacing facing) =>
        (facing == BattleFacing.Left ? FacingLeft : FacingRight)
        ?? throw new InvalidOperationException($"{nameof(BattleFigure)}（{ResourcePath}）朝{(facing == BattleFacing.Left ? "左" : "右")}那一张是空的");
}
