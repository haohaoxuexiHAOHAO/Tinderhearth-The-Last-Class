using Godot;
using Tinderhearth.Rules.Foundation.Maps;

namespace Tinderhearth.World.Maps;

/// <summary>一条出口：作者摆在图边上、看起来就是出口的那一段。人贴着边朝外推够了，就换到出口表里写的那张图。</summary>
/// <remarks>
/// 它通向哪张图的哪条出口不在这里，在出口表里（代码仓 data/maps/ 下那张图那一份），两边按本节点的名字对上，载入时由
/// <see cref="MapExits"/> 核。这里只有场景那一半：朝哪一向出图、走多近写出那边的名字、贴着边的那一条、从别处走过来站在哪。
/// 那边的名字写在本节点所在的那一点上，所以本节点摆在哪，字就在哪。
///
/// 推着走那一下本节点自己不听：一张图的几条出口由 <see cref="MapExits"/> 每帧一起问，理由同床（<see cref="Base.Bed"/>）。
/// </remarks>
public partial class MapExit : Node2D
{
    /// <summary>朝哪一向出图：人要朝这一向推着走才换图。没选当场报错。</summary>
    [Export]
    public CardinalDirection Direction { get; set; }

    /// <summary>走近：人走进这一块，出口旁就写出那边是哪。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    [Export]
    public Area2D? Near { get; set; }

    /// <summary>贴着边的那一条：人在这一条里朝外推够了才换图。一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>
    /// 边上要有挡人的东西，人才站得住、推得够：没挡的话人一直往外走，走出这一条，推着的时长就从零再算，推多久都换不了图，
    /// 而那不报错。范围画多大由作者实机定：贴得太窄，人还没碰到边就出了这一条；画得太深，人还没走到边就换了图。
    /// </remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>从别的图走这条出口过来时站在哪：一个 Marker2D。人站上去，脸朝图里。</summary>
    /// <remarks>摆在贴着边那一条外面：摆在里面也换不回去（得朝外推），只是一进来就写着刚离开的那张图的名字。</remarks>
    [Export]
    public Marker2D? Arrival { get; set; }

    // 下面几个读的都是导出值：MapExits 载入时核过它们都接上了（Problems 那一张单子空着才往下走）。

    /// <summary>这个人这一刻在不在走近那一块里。读的是上一帧的重叠，理由同床。</summary>
    public bool IsNear(CollisionObject2D walker) => Near!.OverlapsBody(walker);

    /// <summary>这个人这一刻在不在贴着边的那一条里。</summary>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <summary>从别处走过来时站在哪，世界坐标。要在场景树上才读得到。</summary>
    public Vector2 ArrivalPoint => Arrival!.GlobalPosition;

    /// <summary>从这条出口进来时脸朝哪：与出图那一向相反。</summary>
    public Vector2I InwardFacing
    {
        get
        {
            var (x, y) = Direction.Opposite();
            return new Vector2I(x, y);
        }
    }

    /// <summary>这条出口哪几格没接好，一行一处；全接好了是空的。不在场景树上也核得了，换图那一方挂上那张图之前就核。</summary>
    /// <param name="walker">在这张图上走的那个人：两块范围的掩码要勾上他所在的层。</param>
    public IReadOnlyList<string> Problems(CollisionObject2D? walker)
    {
        var problems = new List<string>();
        var where = $"出口「{Name}」";
        if (!Enum.IsDefined(Direction) || Direction == CardinalDirection.NotSet)
        {
            problems.Add($"{where}的 {nameof(Direction)} 还没选 —— 选它朝哪一向出图，人要朝那一向推着走才换图");
        }

        problems.AddRange(AreaChecks.ReachProblems(Near, $"{where}的 {nameof(Near)}（走近那一块）", walker));
        problems.AddRange(AreaChecks.ReachProblems(Reach, $"{where}的 {nameof(Reach)}（贴着边的那一条）", walker));
        if (Arrival is null)
        {
            problems.Add($"{where}的 {nameof(Arrival)} 没接上 —— 要一个 Marker2D，从别的图走这条出口过来时站在它上面");
        }

        return problems;
    }
}
