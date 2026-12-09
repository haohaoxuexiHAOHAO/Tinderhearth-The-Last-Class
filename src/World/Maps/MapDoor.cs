using Godot;
using Tinderhearth.Rules.Foundation.Maps;

namespace Tinderhearth.World.Maps;

/// <summary>一扇门：站在门口范围里按交互键、或鼠标左键点它，就换到它通向的那张图。房子外面一扇、里面一扇，出口表里互相指着，进与出是同一条规则。</summary>
/// <remarks>
/// 它通向哪张图的哪扇门在出口表里（代码仓 data/maps/），两边按本节点的名字对上，载入时由 <see cref="MapExits"/> 核。这里只有场景那一半：
/// 点哪里算点到门、站在哪里才用得了、从那边进来站在哪、脸朝哪、按键提示画在哪。人站进门口范围，提示点上方出一句：进入、离开哪一栋，或前往哪一片（<see cref="Rules.UI.PassageWords"/>）。
///
/// 按键那一下本节点自己不听：一张图的门、交互点与当前操作格由 <see cref="MapInteraction"/> 一处听、照 <see cref="InteractPick"/> 挑，理由同床（<see cref="Base.Bed"/>）。
/// 与锄、播、浇、收同一个键，不读条（工作区根 desc/按键操作.md 的「在基地和城区里」，设计仓 decisions/ADR-0027-进出室内改成点一下门.md）。
/// </remarks>
public partial class MapDoor : Node2D
{
    /// <summary>点哪里算点到这扇门：一个 Area2D，下面挂作者画的碰撞形状，盖住门的图。鼠标左键要指着这一块。只拿它的形状比，Monitoring 关着也行。</summary>
    [Export]
    public Area2D? Hit { get; set; }

    /// <summary>门口范围：人站进这一块才进得了门。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>
    /// 范围外点门进不去，挡的是「屏幕上看得到就点得进去」那种免费传送；走进范围不按，什么都不发生。画多大由作者实机定：
    /// 站在看起来该进得去的地方就进得去（设计仓 decisions/ADR-0027-进出室内改成点一下门.md 的「明确不包含」）。
    /// </remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>从那边进来时站在哪：一个 Marker2D。外面那扇门的到达点在门外那一格，里面那扇在门里那一格。</summary>
    [Export]
    public Marker2D? Arrival { get; set; }

    /// <summary>按键提示画在哪：一个 Marker2D，提示的底边正中落在它上面。提示里写着进出哪一栋或前往哪一片，门旁不另写名字。</summary>
    [Export]
    public Marker2D? Prompt { get; set; }

    /// <summary>从这扇门进来的人脸朝哪：外面那扇朝外，离开房子那一向；里面那扇朝屋里。没选当场报错。</summary>
    [Export]
    public CardinalDirection ArrivalFacing { get; set; }

    // 拿去与门的形状比的那一点：半像素大的小圆。每扇门各一份，随门一起释放。
    private readonly CircleShape2D _point = new() { Radius = 0.5f };

    // 下面几个读的都是导出值：MapExits 载入时核过它们都接上了（Problems 那一张单子空着才往下走）。

    /// <summary>这个人这一刻在不在门口范围里。读的是上一帧的重叠，理由同床。</summary>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <summary>世界里这一点落没落在门上（点哪里算点到门那一块的形状里）。</summary>
    public bool IsUnderPointer(Vector2 globalPoint) => AreaChecks.Covers(Hit!, globalPoint, _point);

    /// <summary>从那边进来时站在哪，世界坐标。要在场景树上才读得到。</summary>
    public Vector2 ArrivalPoint => Arrival!.GlobalPosition;

    /// <summary>按键提示画在哪，世界坐标。要在场景树上才读得到。</summary>
    public Vector2 PromptPoint => Prompt!.GlobalPosition;

    /// <summary>从这扇门进来时脸朝哪。</summary>
    public Vector2I ArrivalFacingVector
    {
        get
        {
            var (x, y) = ArrivalFacing.Step();
            return new Vector2I(x, y);
        }
    }

    /// <summary>这扇门哪几格没接好，一行一处；全接好了是空的。不在场景树上也核得了，换图那一方挂上那张图之前就核。</summary>
    /// <param name="walker">在这张图上走的那个人：门口范围的掩码要勾上他所在的层。</param>
    public IReadOnlyList<string> Problems(CollisionObject2D? walker)
    {
        var problems = new List<string>();
        var where = $"门「{Name}」";
        if (!Enum.IsDefined(ArrivalFacing) || ArrivalFacing == CardinalDirection.NotSet)
        {
            problems.Add($"{where}的 {nameof(ArrivalFacing)} 还没选 —— 选从这扇门进来的人脸朝哪一向");
        }

        problems.AddRange(AreaChecks.ShapeProblems(Hit, $"{where}的 {nameof(Hit)}（点哪里算点到门）"));
        problems.AddRange(AreaChecks.ReachProblems(Reach, $"{where}的 {nameof(Reach)}（门口范围）", walker));
        if (Arrival is null)
        {
            problems.Add($"{where}的 {nameof(Arrival)} 没接上 —— 要一个 Marker2D，从那边进来时站在它上面");
        }

        problems.AddRange(AreaChecks.PromptProblems(Prompt, $"{where}的 {nameof(Prompt)}（按键提示画在哪）"));
        return problems;
    }
}
