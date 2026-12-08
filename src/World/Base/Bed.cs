using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.World.Maps;

namespace Tinderhearth.World.Base;

/// <summary>床：作者摆在基地里的一样交互点。人站进它的范围里按交互键、或鼠标左键点它，就睡，推进一天。</summary>
/// <remarks>
/// 床自己不听按键。交互键在本场景那一个接交互键的节点一处听（<see cref="MapInteraction"/>），门、委托板这类东西、床与当前操作格那一格一起挑
/// （规则层的 InteractPick）：站在床的范围里按 F 是睡，点一格地是那一格。两处各听各的话，同一下按键先被谁接住就看引擎的调用先后，
/// 而那不报错。
///
/// 范围与点哪里算点到它那两块接得对不对，载入时连别的问题一起核（<see cref="Problems"/>）。
/// 床在 _Ready 里把自己登记到检查器里接的那一片地上，离开场景树时撤掉、再进树时登记回去：讨伐时基地整棵摘下、
/// 打完挂回（<see cref="BattleTrip"/>），挂回时 _Ready 不再跑。那片地照它核「摆了床就要有醒来那一套」。
/// 没摆床的基地只能按推进一天那个调试键过一天，那不算配错：床迟早要搬进室内（设计仓台账 GP-44）。
/// </remarks>
public partial class Bed : Node2D, IMapSpot
{
    /// <summary>可交互范围：一个 Area2D，下面挂作者画的碰撞形状。</summary>
    /// <remarks>
    /// 掩码要勾上人所在的层、Monitoring 要开着，否则它永远看不见人走进来，而那不报错，所以载入时就核。
    /// 范围画多大由作者实机定：站在看起来该能睡的地方能睡，走开几步再按是锄地或浇水。
    /// </remarks>
    [Export]
    public Area2D? Reach { get; set; }

    /// <summary>点哪里算点到床：一个 Area2D，下面挂作者画的碰撞形状，盖住床的图。鼠标左键要指着这一块。只拿它的形状比，Monitoring 关着也行。</summary>
    [Export]
    public Area2D? Hit { get; set; }

    /// <summary>按键提示画在哪：一个 Marker2D，提示的底边正中落在它上面。摆在床的图上方，摆多高由作者实机定。</summary>
    [Export]
    public Marker2D? Prompt { get; set; }

    /// <summary>睡下去推进的是哪一片地的那一天。</summary>
    [Export]
    public BaseField? Field { get; set; }

    // 拿去与床的形状比的那一点：半像素大的小圆，随床一起释放。
    private readonly CircleShape2D _point = new() { Radius = 0.5f };

    // 登记过的那一片地；接上了才有。
    private BaseField? _field;

    /// <inheritdoc />
    public Node2D Spot => this;

    /// <inheritdoc />
    /// <remarks>
    /// 读的是引擎上一次物理同步攒下的重叠，也就是上一帧的。按键这种慢事在按下那一刻问一次就够用，
    /// 不用等进出范围的信号；命中判定那种要当帧准的才得自己做形状查询。
    /// </remarks>
    public bool IsInReach(CollisionObject2D walker) => Reach!.OverlapsBody(walker);

    /// <inheritdoc />
    public bool IsUnderPointer(Vector2 globalPoint) => AreaChecks.Covers(Hit!, globalPoint, _point);

    /// <inheritdoc />
    public Vector2 PromptPoint => Prompt!.GlobalPosition;

    /// <inheritdoc />
    public string PromptKey => InteractPrompt.BedKey;

    /// <inheritdoc />
    public IReadOnlyList<string> Problems(CollisionObject2D? walker)
    {
        var where = $"床「{Name}」";
        var problems = new List<string>();
        problems.AddRange(AreaChecks.ReachProblems(Reach, $"{where}的 {nameof(Reach)}（可交互范围）", walker));
        problems.AddRange(AreaChecks.ShapeProblems(Hit, $"{where}的 {nameof(Hit)}（点哪里算点到它）"));
        problems.AddRange(AreaChecks.PromptProblems(Prompt, $"{where}的 {nameof(Prompt)}（按键提示画在哪）"));
        if (Field is null)
        {
            problems.Add($"{where}的 {nameof(Field)} 没接上 —— 要睡下去推进的那一片地（挂了 {nameof(BaseField)} 的节点）");
        }

        return problems;
    }

    /// <inheritdoc />
    /// <remarks>接交互键的那个节点核过了才开始听，核过就说明那一片地接上了、床也登记过了。睡觉用不着那一组出口。</remarks>
    public void Use(MapExits? from) => _field!.Sleep();

    public override void _Ready()
    {
        // 没接上那一片地在载入时与别的问题一起报（Problems）；这里只登记接上了的。
        if (Field is null)
        {
            return;
        }

        _field = Field;
        _field.RegisterBed(this);
    }

    // 头一回进树早于 _Ready，那时还没登记，交给 _Ready；摘下再挂回时 _Ready 不再跑，在这里登记回去。
    public override void _EnterTree() => _field?.RegisterBed(this);

    public override void _ExitTree() => _field?.UnregisterBed(this);
}
