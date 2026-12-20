using Godot;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>那一间屋里的一个站位：谁站在这里、是哪一边的、长什么样。作者在场景里摆，代码让他跳着走、冲一下、闪白。</summary>
/// <remarks>
/// 节点的位置就是他画出来的脚底：落在那一格的下边正中，站在哪一格由它算（<see cref="BattleStage"/>）。站位在场景里的先后
/// 就是敏捷一样时的先后（工作区根 desc/战斗规则.md 的「轮与回合」）。
///
/// 长什么样是 <see cref="Body"/> 那一个节点：烬接基地那一份四向图（一个 AnimatedSprite2D，动画名照 <see cref="TopDownFrames"/>），
/// 还没画的接一个挂了「暂无」的 Sprite2D（<see cref="NotDrawnYetSprite"/>）。战斗区域里谁都不播走路帧，有图没图一个动法，
/// 都由代码做（设计仓 production/像素绘制原则.md 的「战斗表现」，理由在 decisions/ADR-0038-战斗里不播走路帧.md）：
/// 站着显示朝向的那一段待机、微微一起一伏，走一格跳一下、脸转向那一格，出手朝目标冲一下，挨打闪白。
/// 所以这里只核四段待机，只在战斗里出现的人不用画走路帧。
/// </remarks>
public sealed partial class BattleSpot : Node2D, IWorldUITarget
{
    private Node2D _body = null!;
    private AnimatedSprite2D? _animated;
    private ShaderMaterial _flash = null!;
    private Vector2I _facing = Vector2I.Down;

    // 图在本节点下面摆在哪：作者摆的那个位置。起伏、跳一下与冲一下都从这里起、回到这里。
    private Vector2 _rest;

    // 站着起伏的节拍：从进场那一刻起一直数，走着、冲着时也数，所以站着的人同一个节拍。
    private double _standTime;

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
    /// <remarks>勾上的头顶画一面小旗，屏上左上角数还剩几个；清完了也不结束，要走回入口撤离。讨伐那一间屋里谁都不勾。</remarks>
    [Export]
    public bool Target { get; set; }

    /// <summary>
    /// 这一趟带的兵器攻击：出征带来的人站上我方那几格时由 <see cref="BattleStage"/> 照准备页上挑的给，开打时就是他的普通攻击。
    /// 场景里摆的人不给，用角色定义上写的那一个。不在检查器里填。
    /// </summary>
    public string? BasicAttackId { get; set; }

    /// <summary>倒下了：不再起伏，图停在作者摆的那个位置。由 <see cref="BattleStage"/> 照规则层的局面设。</summary>
    /// <remarks>倒下那一套图还没接，所以倒下的人照旧站着显示，只是不动了。</remarks>
    public bool IsDown { get; set; }

    /// <summary>画出来的脚底就是本节点。</summary>
    public Node2D WorldUIFeet => this;

    /// <summary>这会儿在不在走、在不在冲：在的话这一步还没播完。</summary>
    public bool IsMoving => _path.Count > 0 || _lungeTime >= 0;

    public override void _Ready()
    {
        // 先停掉每帧回调，全部核过了再开：_Ready 抛出之后引擎照旧每帧调 _Process，而站着的起伏每帧都要动那张图，
        // 一条说清缺了什么的报错会被每秒六十条空引用盖掉（理由同 BaseWalker）。
        SetProcess(false);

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
            string[] missing = animated.SpriteFrames is null
                ? ["整份 SpriteFrames"]
                : TopDownFrames.Missing(animated.SpriteFrames, TopDownFrames.Standing);
            if (missing.Length > 0)
            {
                throw new InvalidOperationException(
                    $"{nameof(BattleSpot)}（节点 {Name}）的四向图缺这几个动画：{string.Join("、", missing)} —— "
                        + "战斗里只播待机，四个朝向各要一段；走路那几段用不上");
            }

            _animated = animated;
            PlayStanding();
        }

        _rest = _body.Position;
        _flash = HitFlash.MaterialFor();
        _body.Material = _flash;
        SetProcess(true);
    }

    /// <summary>沿这几处一格一格跳过去，走完调 <paramref name="done"/>。每一处是那一格的脚底，世界坐标。</summary>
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
    /// <remarks>
    /// 跟东西互动也走这一下：采集、开箱、扶人、开关门这类都朝那一格冲一下，冲到头时被碰的东西自己动
    /// （设计仓 production/像素绘制原则.md 的「战斗表现」）。
    /// </remarks>
    public void Lunge(Vector2 toward, Action contact, Action done)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(done);
        var direction = toward - GlobalPosition;
        if (direction != Vector2.Zero)
        {
            _facing = TopDownFrames.FacingOf(new Vector2I(Math.Sign(direction.X), Math.Sign(direction.Y)));
            PlayStanding();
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

    /// <summary>当场站到那一处，不跳着过去：移动重置退回去时用。正在走、正在冲时不该调到这里，调到了就是调用方的错。</summary>
    /// <param name="feet">那一格的脚底，世界坐标。</param>
    public void PlaceAt(Vector2 feet)
    {
        if (IsMoving)
        {
            throw new InvalidOperationException($"{nameof(BattleSpot)}（节点 {Name}）还在走或在冲，不能当场挪走");
        }

        GlobalPosition = feet;
    }

    public override void _Process(double delta)
    {
        _standTime += delta;
        if (_path.Count > 0)
        {
            AdvanceWalk(delta);
        }

        if (_lungeTime >= 0)
        {
            AdvanceLunge(delta);
        }

        if (!IsMoving)
        {
            Breathe();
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
        PlayStanding();
    }

    /// <summary>走一格：脚底从这一格挪到下一格，图跟着跳一下，落地时回到摆的那个位置。</summary>
    private void AdvanceWalk(double delta)
    {
        _stepTime += delta;
        var t = Math.Min(1.0, _stepTime / BattleFeel.StepSeconds);
        GlobalPosition = _stepFrom.Lerp(_path[_step], (float)t).Round();
        _body.Position = _rest + (Vector2.Up * BattleFeel.HopRise(t));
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
        var done = _walked;
        _walked = null;
        done?.Invoke();
    }

    /// <summary>站着时微微一起一伏；倒下的不动。</summary>
    private void Breathe() =>
        _body.Position = _rest + (IsDown ? Vector2.Zero : Vector2.Up * BattleFeel.StandRise(_standTime));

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

    /// <summary>播朝向的那一段待机：战斗里只播这一样。挂「暂无」的没有动画，不播。</summary>
    private void PlayStanding() => _animated?.Play(TopDownFrames.AnimationName(TopDownFrames.Idle, _facing));
}
