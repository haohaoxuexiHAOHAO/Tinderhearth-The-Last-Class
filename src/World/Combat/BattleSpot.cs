using Godot;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>那一间屋里的一个站位：谁站在这里、是哪一边的、长什么样。作者在场景里摆，代码让他走、冲一下、闪白。</summary>
/// <remarks>
/// 节点的位置就是他画出来的脚底：落在那一格的下边正中，站在哪一格由它算（<see cref="BattleStage"/>）。站位在场景里的先后
/// 就是敏捷一样时的先后（工作区根 desc/战斗规则.md 的「轮与回合」）。
///
/// 长什么样是 <see cref="Body"/> 那一个节点：烬接基地那套四向图（一个 AnimatedSprite2D，动画名照 <see cref="TopDownFrames"/>），
/// 还没画的接一个挂了「暂无」的 Sprite2D（<see cref="NotDrawnYetSprite"/>）。走、冲一下与闪白都由代码做（设计仓
/// production/像素绘制原则.md 的「战斗表现」）：有四向图的走路播行走、停下播待机；没有的走一格晃两下。
/// </remarks>
public sealed partial class BattleSpot : Node2D, IWorldUITarget
{
    private Node2D _body = null!;
    private AnimatedSprite2D? _animated;
    private ShaderMaterial _flash = null!;
    private Vector2I _facing = Vector2I.Down;

    // 图在本节点下面摆在哪：作者摆的那个位置。冲一下与晃一下都从这里起、回到这里。
    private Vector2 _rest;

    private IReadOnlyList<Vector2> _path = [];
    private int _step;
    private double _stepTime;
    private Vector2 _stepFrom;
    private Action? _walked;

    private Vector2 _lunge;
    private double _lungeTime = -1;
    private Action? _contact;
    private Action? _lunged;

    private double _flashTime = -1;

    /// <summary>站在这里的是谁，写那份角色定义里的标识，例如 jin。</summary>
    [Export]
    public string CharacterId { get; set; } = "";

    /// <summary>站在哪一边：我方或敌方。没选是「中立」，载入时被拒。</summary>
    [Export]
    public CombatSide Side { get; set; } = CombatSide.Neutral;

    /// <summary>他长什么样：一个 AnimatedSprite2D（有四向图的）或一个 Sprite2D（挂了「暂无」的），摆在本节点下面。</summary>
    [Export]
    public Node2D? Body { get; set; }

    /// <summary>头顶离脚底多高，世界像素。血条、状态小图标与伤害数字按它摆；两格高的人填 32。</summary>
    [Export]
    public int HeadHeightWorldPx { get; set; }

    /// <summary>体型档。血条宽按它给；人形填 Medium。</summary>
    [Export]
    public BodyTier BodyTier { get; set; }

    /// <summary>是不是这条委托要清的目标：战斗区域里敌方那几个，勾上的就是。一块战斗区域里至少要有一个，进去之前核。</summary>
    /// <remarks>勾上的头顶画一面小旗，屏上左上角数还剩几个；清完了也不结束，要走回入口撤离。打一场仗那一间屋里谁都不勾。</remarks>
    [Export]
    public bool Target { get; set; }

    /// <summary>画出来的脚底就是本节点。</summary>
    public Node2D WorldUIFeet => this;

    /// <summary>这会儿在不在走、在不在冲：在的话这一步还没播完。</summary>
    public bool IsMoving => _path.Count > 0 || _lungeTime >= 0;

    public override void _Ready()
    {
        _body = Body ?? throw new InvalidOperationException(
            $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)} 没接上 —— 它要的是他长什么样的那个节点"
                + "（有四向图的接 AnimatedSprite2D，还没画的接一个挂了「暂无」的 Sprite2D），摆在本节点下面");

        if (!IsAncestorOf(_body))
        {
            throw new InvalidOperationException(
                $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)}（{_body.Name}）不在本节点下面 —— 他走的时候图要跟着走");
        }

        if (_body is AnimatedSprite2D animated)
        {
            string[] missing = animated.SpriteFrames is null ? ["整份 SpriteFrames"] : TopDownFrames.Missing(animated.SpriteFrames);
            if (missing.Length > 0)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleSpot)}（节点 {Name}）的四向图缺这几个动画：{string.Join("、", missing)} —— 每个朝向各要一套");
            }

            _animated = animated;
            Play(TopDownFrames.Idle);
        }

        _rest = _body.Position;
        _flash = HitFlash.MaterialFor();
        _body.Material = _flash;
    }

    /// <summary>沿这几处一格一格走过去，走完调 <paramref name="done"/>。每一处是那一格的脚底，世界坐标。</summary>
    public void WalkAlong(IReadOnlyList<Vector2> feet, Action done)
    {
        ArgumentNullException.ThrowIfNull(feet);
        ArgumentNullException.ThrowIfNull(done);
        if (feet.Count == 0)
        {
            done();
            return;
        }

        _path = feet;
        _step = 0;
        _walked = done;
        BeginStep();
    }

    /// <summary>朝那一处冲一下：冲到头时调 <paramref name="contact"/>（这时挨打的那一方闪白、冒数），回到原处再调 <paramref name="done"/>。</summary>
    public void Lunge(Vector2 toward, Action contact, Action done)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(done);
        var direction = toward - GlobalPosition;
        if (direction != Vector2.Zero && _animated is not null)
        {
            _facing = TopDownFrames.FacingOf(new Vector2I(Math.Sign(direction.X), Math.Sign(direction.Y)));
            Play(TopDownFrames.Idle);
        }

        _lunge = direction == Vector2.Zero ? Vector2.Zero : (direction.Normalized() * BattleFeel.LungePixels).Round();
        _lungeTime = 0;
        _contact = contact;
        _lunged = done;
    }

    /// <summary>闪白一下。</summary>
    public void Flash()
    {
        _flashTime = 0;
        _flash.SetShaderParameter(HitFlash.FlashParameter, true);
    }

    public override void _Process(double delta)
    {
        if (_path.Count > 0)
        {
            AdvanceWalk(delta);
        }

        if (_lungeTime >= 0)
        {
            AdvanceLunge(delta);
        }

        if (_flashTime >= 0)
        {
            _flashTime += delta;
            if (_flashTime >= BattleFeel.FlashSeconds)
            {
                _flashTime = -1;
                _flash.SetShaderParameter(HitFlash.FlashParameter, false);
            }
        }
    }

    private void BeginStep()
    {
        _stepFrom = GlobalPosition;
        _stepTime = 0;
        var to = _path[_step];
        _facing = TopDownFrames.FacingOf(new Vector2I(Math.Sign(to.X - _stepFrom.X), Math.Sign(to.Y - _stepFrom.Y)));
        Play(TopDownFrames.Walk);
    }

    private void AdvanceWalk(double delta)
    {
        _stepTime += delta;
        var t = Math.Min(1.0, _stepTime / BattleFeel.StepSeconds);
        GlobalPosition = _stepFrom.Lerp(_path[_step], (float)t).Round();
        Bob(t);
        if (t < 1.0)
        {
            return;
        }

        _step++;
        if (_step < _path.Count)
        {
            BeginStep();
            return;
        }

        _path = [];
        Play(TopDownFrames.Idle);
        var done = _walked;
        _walked = null;
        done?.Invoke();
    }

    /// <summary>没有四向图的走一格晃两下：一步分成抬起、放下交替的几段。有四向图的播行走，不再晃。</summary>
    private void Bob(double stepProgress)
    {
        if (_animated is not null)
        {
            return;
        }

        var segment = (int)(stepProgress * BattleFeel.BobsPerStep * 2);
        var raised = stepProgress < 1.0 && segment % 2 == 0;
        _body.Position = _rest + (raised ? Vector2.Up * BattleFeel.BobPixels : Vector2.Zero);
    }

    private void AdvanceLunge(double delta)
    {
        _lungeTime += delta;
        var outward = Math.Min(1.0, _lungeTime / BattleFeel.LungeSeconds);
        var back = Math.Clamp((_lungeTime - BattleFeel.LungeSeconds) / BattleFeel.LungeSeconds, 0.0, 1.0);
        var reach = _lungeTime < BattleFeel.LungeSeconds ? outward : 1.0 - back;
        _body.Position = _rest + (_lunge * (float)reach).Round();

        if (_contact is { } contact && _lungeTime >= BattleFeel.LungeSeconds)
        {
            _contact = null;
            contact();
        }

        if (back < 1.0)
        {
            return;
        }

        _lungeTime = -1;
        _body.Position = _rest;
        var done = _lunged;
        _lunged = null;
        done?.Invoke();
    }

    private void Play(string action)
    {
        if (_animated is not null)
        {
            _animated.Play(TopDownFrames.AnimationName(action, _facing));
        }
    }
}
