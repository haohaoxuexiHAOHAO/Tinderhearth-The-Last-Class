using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>那一间屋里的一个站位：谁站在这里、是哪一边的、长什么样。作者在场景里摆，代码让他跳着走、冲一下、闪白、转身。</summary>
/// <remarks>
/// 节点的位置就是他画出来的脚底：落在那一格的下边正中，站在哪一格由它算（<see cref="BattleStage"/>）。站位在场景里的先后
/// 就是敏捷一样时的先后（工作区根 desc/战斗规则.md 的「轮与回合」）。
///
/// 长什么样是 <see cref="Body"/> 那一个 Sprite2D，画的是他那一份战斗图（<see cref="Figure"/>）里朝左或朝右那一张；
/// 还没画完的那一份勾着「暂无」，画占位框。战斗里不播帧动画，有图没图一个动法，都由代码做（设计仓 production/像素绘制原则.md 的
/// 「战斗表现」，理由在 decisions/ADR-0038-战斗里不播走路帧.md 与 decisions/ADR-0042-战斗里每人画朝左朝右两张图.md）：
/// 站着微微一起一伏，走一格跳一下，出手朝目标冲一下，挨打闪白。横着挪才转身，竖着走不转（<see cref="BattleFacings"/>）；
/// 开打时朝哪边由 <see cref="BattleStage"/> 照对方站在哪给（<see cref="Face"/>）。
/// </remarks>
[Tool]
public sealed partial class BattleSpot : Node2D, IWorldUITarget
{
    // 编辑器里预览那一组勾选框的先后：与 StatusLookCheck.ParticleStatuses 一一对应。
    private const string PreviewNames = "灼烧,流血,中毒,麻痹,寒冷,诅咒,魅惑,瘟疫,定身,失控,眩晕,沉默,致盲,标记,死亡标记,露出破绽";

    private Sprite2D _body = null!;

    // 身边冒的小点（StatusParticles）：挂着的那几种照轮流冒一种，自然回复那一阵另冒。由讨伐那一屏接上样子那一套之后才有。
    private StatusParticles? _particles;
    private StatusLookRotation? _rotation;
    private StatusLooks? _looks;
    private IReadOnlyDictionary<string, PixelColor>? _palette;
    private IReadOnlyList<(string Id, int Layers)> _heldLooks = [];
    private (string? Id, int Count, bool Big, double From) _shownCurrent;
    private (string? Id, double Until) _shownPrevious;
    private StatusLookSettings? _builtSettings;
    private double _previewTime;
    private Sprite2D? _previewBody;
    private Texture2D? _previewPicture;
    private readonly Dictionary<string, Texture2D> _previewRecolored = new(StringComparer.Ordinal);

    // 撒的那一块（搭身边那两块时算的）；编辑器里预览时另画的那一张画了哪几个像素、上边相对脚底在哪。小点贴着画了的那一块撒。
    private StatusLookRect _particleRect;
    private PixelMask? _previewMask;
    private int _previewPictureTop;

    // 换过色的那几张（寒冷、诅咒、露出破绽），按状态记，朝左、朝右各一张；挂着的那一种由 HoldLooks 设。
    private readonly Dictionary<string, (Texture2D Left, Texture2D Right)> _recolored = new(StringComparer.Ordinal);
    private string? _recolor;
    private BattleFigure _figure = null!;
    private Texture2D? _placeholder;
    private ShaderMaterial _flash = null!;
    private BattleFacing _facing = BattleFacing.Right;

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

    // 状态特效按状态标识记，挂着时一直播；技能特效播一遍就删。都摆在站位那一层（本节点的父节点）里，跟着脚底走，见 Spawn。
    private readonly Dictionary<string, EffectSprite> _held = new(StringComparer.Ordinal);
    private readonly List<EffectSprite> _once = [];

    // 他那张图画了哪几个像素（朝左、朝右各一份；还是暂无的，两份都是那个框）与图的左上角相对脚底在哪：
    // 别人的特效叠没叠上他照它算。左上角只认站着不动时的，跳一下、冲一下与起伏都不算，特效不会跟着一会儿淡、一会儿不淡。
    private PixelMask _drawnLeft = null!;
    private PixelMask _drawnRight = null!;
    private PixelPoint _pictureTopLeft;

    // 站位那一层里的别人：摆一段特效时读一遍，叠没叠上照他们那张图算。
    private BattleSpot[] _others = [];

    /// <summary>站在这里的是谁，写那份角色定义里的标识，例如 jin。</summary>
    [Export]
    public string CharacterId { get; set; } = "";

    /// <summary>站在哪一边：我方或敌方。没选是「中立」，载入时被拒。</summary>
    [Export]
    public CombatSide Side { get; set; } = CombatSide.Neutral;

    /// <summary>他画在哪：一个 Sprite2D，摆在本节点下面。脚底对到本节点的那个偏移在它的 Offset 上。</summary>
    /// <remarks>画哪一张由代码照朝向从 <see cref="Figure"/> 里取：它自己的 Texture 跑起来被换掉，配了也只在编辑器里看位置用。</remarks>
    [Export]
    public Node2D? Body { get; set; }

    /// <summary>他那一份战斗图：朝左一张、朝右一张，一个角色一份，放 <c>assets/self-drawn/battle_figures/</c>，文件名是他的标识。</summary>
    [Export]
    public BattleFigure? Figure { get; set; }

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
    /// 开打时他身上已经挂着的状态，一条一份（<see cref="StartingStatus"/>）：在讨伐那一间屋里配，看状态的效果与样子用。
    /// 空着就是一样都没挂。哪一条填得不对，开打时一次全报。
    /// </summary>
    [Export]
    public StartingStatus[] StartingStatuses { get; set; } = [];

    /// <summary>
    /// 这一趟带的兵器攻击：出征带来的人站上我方那几格时由 <see cref="BattleStage"/> 照准备页上挑的给，开打时就是他的普通攻击。
    /// 场景里摆的人不给，用角色定义上写的那一个。不在检查器里填。
    /// </summary>
    public string? BasicAttackId { get; set; }

    /// <summary>倒下了：不再起伏，图停在作者摆的那个位置。由 <see cref="BattleStage"/> 照规则层的局面设。</summary>
    /// <remarks>倒下那一套图还没接，所以倒下的人照旧站着显示，只是不动了。</remarks>
    public bool IsDown { get; set; }

    /// <summary>
    /// 这时候的倍速：跳着走、冲一下与闪白都按倍数快，站着起伏不跟。由 <see cref="BattleStage"/> 照左下角那个倍速按钮设，
    /// 走到一半换了也当场跟着快。
    /// </summary>
    public BattleSpeed PlaybackSpeed { get; set; } = BattleSpeed.Normal;

    /// <summary>
    /// 编辑器里预览身上的样子：勾哪几种，选中这个人就在编辑器里看得到它们轮流冒（与讨伐里一样）。只在编辑器里画，不进游戏，
    /// 也不改场景里存着的别的东西。样子照讨伐场景根上接的那一套（<see cref="BattleStage.Looks"/>）。
    /// </summary>
    [ExportGroup("预览（只在编辑器里）")]
    [Export(PropertyHint.Flags, PreviewNames)]
    public int PreviewStatuses { get; set; }

    /// <summary>预览时挂几层：层数越多冒得越密。</summary>
    [Export(PropertyHint.Range, "1,30,1")]
    public int PreviewLayers { get; set; } = 1;

    /// <summary>战斗时钟的第几秒：暂停时不走、倍速时走得快，由 <see cref="BattleStage"/> 每一帧给。身边冒的小点照它动。</summary>
    public double LookTime { get; set; }

    /// <summary>画出来的脚底就是本节点。</summary>
    public Node2D WorldUIFeet => this;

    /// <summary>这会儿在不在走、在不在冲：在的话这一步还没播完。</summary>
    public bool IsMoving => _path.Count > 0 || _lungeTime >= 0;

    public override void _Ready()
    {
        // 编辑器里只做预览，不核、不换图、不挂材质：那几样一改就存进场景了。
        if (Engine.IsEditorHint())
        {
            SetProcess(true);
            return;
        }

        // 先停掉每帧回调，全部核过了再开：_Ready 抛出之后引擎照旧每帧调 _Process，而站着的起伏每帧都要动那张图，
        // 一条说清缺了什么的报错会被每秒六十条空引用盖掉（理由同 BaseWalker）。
        SetProcess(false);

        var body = Body ?? throw new InvalidOperationException(
            $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)} 没接上 —— 它要的是他画在哪的那个 Sprite2D，摆在本节点下面");

        if (!IsAncestorOf(body))
        {
            throw new InvalidOperationException(
                $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)}（{body.Name}）不在本节点下面 —— 他走的时候图要跟着走");
        }

        // 挂着「暂无」脚本的那种自己画占位框、又不许配图，跟这里照朝向换图打架；暂无在战斗图那一份里勾。
        _body = body switch
        {
            NotDrawnYetSprite => throw new InvalidOperationException(
                $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)}（{body.Name}）挂着 {nameof(NotDrawnYetSprite)} —— 把脚本卸下；"
                    + $"还没画就在 {nameof(Figure)} 那一份里勾 Not Drawn Yet（暂无）"),
            Sprite2D sprite => sprite,
            _ => throw new InvalidOperationException(
                $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Body)}（{body.Name}）是 {body.GetClass()} —— 战斗里不播帧动画，"
                    + $"接一个 Sprite2D，朝左、朝右那两张配在 {nameof(Figure)} 那一份里"),
        };

        _figure = Figure ?? throw new InvalidOperationException(
            $"{nameof(BattleSpot)}（节点 {Name}）的 {nameof(Figure)} 没接上 —— 接他那一份战斗图"
                + $"（assets/self-drawn/battle_figures/ 下文件名是「{CharacterId}」的那一份），还没画就新建一份勾暂无");
        if (_figure.Problems() is { Count: > 0 } problems)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleSpot)}（节点 {Name}）的战斗图（{_figure.ResourcePath}）配得不对：\n{string.Join("\n", problems)}");
        }

        if (_figure.NotDrawnYet)
        {
            _placeholder = NotDrawnYetArt.Box(_figure.PictureSize);
            GD.Print("[素材] 站位 ", Name, " 的战斗图（", _figure.ResourcePath, "）还是「暂无」，先画一个 ",
                     _figure.PictureSize.X, "×", _figure.PictureSize.Y, " 的占位框");
        }

        _drawnLeft = PictureMasks.Of(_placeholder ?? _figure.PictureFor(BattleFacing.Left));
        _drawnRight = _placeholder is null ? PictureMasks.Of(_figure.PictureFor(BattleFacing.Right)) : _drawnLeft;
        ShowFacing();
        _rest = _body.Position;
        var topLeft = ToLocal(_body.ToGlobal(_body.GetRect().Position));
        _pictureTopLeft = new PixelPoint(Mathf.RoundToInt(topLeft.X), Mathf.RoundToInt(topLeft.Y));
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
        TurnFor(direction.X);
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

    /// <summary>
    /// 这个状态的特效：<paramref name="held"/> 为真就在他身上一直循环播，已经在播的接着播、不从头来；为假就当场收。
    /// 由 <see cref="BattleStage"/> 照规则层的局面与播到的那一下设。
    /// </summary>
    public void HoldStatusEffect(string statusId, BattleEffectLook look, bool held)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
        ArgumentNullException.ThrowIfNull(look);
        if (!held)
        {
            if (_held.Remove(statusId, out var shown))
            {
                shown.Sprite.QueueFree();
            }

            return;
        }

        if (!_held.ContainsKey(statusId))
        {
            _held[statusId] = Spawn(look, statusId);
        }
    }

    /// <summary>状态特效与身边冒的小点全收：他倒下了。</summary>
    public void DropStatusEffects()
    {
        foreach (var shown in _held.Values)
        {
            shown.Sprite.QueueFree();
        }

        _held.Clear();
        _heldLooks = [];
        _rotation?.Clear();
        _particles?.ClearAll();
        _shownCurrent = default;
        _shownPrevious = default;
    }

    /// <summary>技能特效：在他身上播一遍那一段，播完删掉，再调 <paramref name="done"/>。</summary>
    public void PlaySkillEffect(BattleEffectLook look, Action done)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(done);
        var effect = Spawn(look, "Skill");
        _once.Add(effect);
        effect.Sprite.AnimationFinished += () =>
        {
            _once.Remove(effect);
            effect.Sprite.QueueFree();
            done();
        };
    }

    /// <summary>
    /// 摆一段特效：横着居中在脚底上、竖着居中在身子正中（<see cref="BattleEffectLayout.TopLeft"/>），当场开始播。
    /// </summary>
    /// <remarks>
    /// 不挂在本节点下面，挂在站位那一层（本节点的父节点，开着 Y Sort），每一帧跟着脚底挪（<see cref="FollowEffects"/>）：挂在本节点下面的话
    /// 它跟着本节点整个排前后，与同一行的人谁先画只看场景里的先后，左右两边不一样。排前后时它算在脚底往上或往下 1 像素
    /// （<see cref="BattleEffectLayout.SortBias"/>）：身后的比同一行的人先画，身前的盖在他身上；画出来的位置照旧，偏移里减回去。
    /// 跟着脚底、不跟着图：冲一下、站着起伏时特效不动，走一格时跟着走。叠上别人时整段变淡、位置不挪（<see cref="BattleEffectLayout.Opacity"/>）。
    /// </remarks>
    private EffectSprite Spawn(BattleEffectLook look, string what)
    {
        var layer = GetParent() as Node2D ?? throw new InvalidOperationException(
            $"{nameof(BattleSpot)}（节点 {Name}）不在站位那一层下面 —— 特效摆在那一层里，与人一起照脚底排前后");
        var (x, y) = BattleEffectLayout.TopLeft(look.FrameSize, HeadHeightWorldPx);
        var bias = BattleEffectLayout.SortBias(look.Layer);
        var sprite = new AnimatedSprite2D
        {
            Name = $"{Name}{what}Effect",
            SpriteFrames = look.Frames,
            Animation = look.Animation,
            Centered = false,
            Offset = new Vector2(x, y - bias),
        };
        _others = [.. layer.GetChildren().OfType<BattleSpot>().Where(spot => spot != this)];
        var effect = new EffectSprite(sprite, bias, new PixelPoint(x, y), look);
        Follow(effect, BattleSpeeds.Factor(PlaybackSpeed));
        layer.AddChild(sprite);
        sprite.Play();
        return effect;
    }

    /// <summary>特效跟着脚底走、跟着倍速快、跟着这个人藏起来，叠上别人时变淡。</summary>
    private void FollowEffects()
    {
        var speed = BattleSpeeds.Factor(PlaybackSpeed);
        foreach (var effect in _held.Values.Concat(_once))
        {
            Follow(effect, speed);
        }
    }

    /// <summary>一段特效跟上这个人此刻的脚底、倍速与藏没藏，再照叠没叠上别人定多不透明。</summary>
    private void Follow(EffectSprite effect, float speed)
    {
        effect.Sprite.Position = Position + new Vector2(0, effect.Bias);
        effect.Sprite.SpeedScale = speed;
        effect.Sprite.Visible = Visible;
        var feet = Feet();
        var at = new PixelPoint(feet.X + effect.TopLeft.X, feet.Y + effect.TopLeft.Y);
        var opacity = BattleEffectLayout.Opacity(effect.Look.Drawn, at, OthersShown(), effect.Look.OverlapAlpha);
        effect.Sprite.Modulate = new Color(1, 1, 1, (float)opacity);
    }

    /// <summary>站位那一层里看得见的别人：他画出来的那张图画了哪几个像素，与图的左上角在哪。</summary>
    private IEnumerable<(PixelMask Picture, PixelPoint At)> OthersShown() =>
        _others.Where(other => other.IsVisibleInTree()).Select(other => (other.Drawn, other.PictureAt()));

    /// <summary>这会儿朝的那一边那张图画了哪几个像素。</summary>
    private PixelMask Drawn => _facing == BattleFacing.Left ? _drawnLeft : _drawnRight;

    /// <summary>脚底在站位那一层里的整像素。</summary>
    private PixelPoint Feet() => new(Mathf.RoundToInt(Position.X), Mathf.RoundToInt(Position.Y));

    /// <summary>他那张图的左上角在站位那一层里的整像素：跟着脚底走，不跟着跳一下、冲一下与起伏。</summary>
    private PixelPoint PictureAt()
    {
        var feet = Feet();
        return new PixelPoint(feet.X + _pictureTopLeft.X, feet.Y + _pictureTopLeft.Y);
    }

    /// <summary>摆着的一段特效：排前后时挪的那 1 像素、它的左上角相对脚底在哪、配的是哪一份。</summary>
    private sealed record EffectSprite(AnimatedSprite2D Sprite, int Bias, PixelPoint TopLeft, BattleEffectLook Look);

    /// <summary>转向这一边，不动位置：开打时朝对方那一边，由 <see cref="BattleStage"/> 照 <see cref="BattleFacings.AtStart"/> 给。</summary>
    public void Face(BattleFacing facing)
    {
        _facing = facing;
        ShowFacing();
    }

    /// <summary>当场站到那一处，不跳着过去，朝向不变：移动重置退回去时用。正在走、正在冲时不该调到这里，调到了就是调用方的错。</summary>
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
        if (Engine.IsEditorHint())
        {
            PreviewInEditor(delta);
            return;
        }

        _standTime += delta;

        // 播的那几下按倍速算：一帧当倍数那么多帧走。
        var played = delta * BattleSpeeds.Factor(PlaybackSpeed);
        if (_path.Count > 0)
        {
            AdvanceWalk(played);
        }

        if (_lungeTime >= 0)
        {
            AdvanceLunge(played);
        }

        if (!IsMoving)
        {
            Breathe();
        }

        if (_flashTime >= 0)
        {
            _flashTime += played;
            if (_flashTime >= BattleFeel.FlashSeconds)
            {
                _flashTime = -1;
                _flash.SetShaderParameter(HitFlash.FlashParameter, false);
            }
        }

        FollowEffects();
        AdvanceLooks(LookTime);
    }

    public override void _ExitTree()
    {
        // 编辑器里换场景标签页、关掉场景时，预览那几样跟着拿掉；游戏里它们与站位那一层一起拿掉。
        if (Engine.IsEditorHint())
        {
            StopPreview();
        }
    }

    /// <summary>编辑器里收起预览：身边那两块与另画的那一张都拿掉。</summary>
    private void StopPreview()
    {
        _particles?.Free();
        _particles = null;
        if (_previewBody is not null && IsInstanceValid(_previewBody))
        {
            _previewBody.QueueFree();
        }

        _previewBody = null;
    }

    /// <summary>
    /// 接上样子那一套：身边冒的小点从此照它画（<see cref="StatusParticles"/>）。由 <see cref="BattleStage"/> 在开打时调，样子核过了。
    /// </summary>
    /// <param name="looks">样子那一套。</param>
    /// <param name="palette">色板：项名与颜色。</param>
    public void UseLooks(StatusLooks looks, IReadOnlyDictionary<string, PixelColor> palette)
    {
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        var width = _figure.NotDrawnYet ? _figure.PictureSize.X : _figure.PictureFor(_facing).GetWidth();
        BuildParticles(_pictureTopLeft.X, width);
    }

    /// <summary>
    /// 他此刻挂着的、冒粒子的那几种与各几层，照挂上的先后：由 <see cref="BattleStage"/> 照规则层的局面设。
    /// 挂着寒冷、诅咒、露出破绽的，整个人换成对照表里的那一份（<see cref="UseRecolor"/>），几样都挂照 <see cref="StatusRecolor.Statuses"/> 的先后。
    /// </summary>
    public void HoldLooks(IReadOnlyList<(string Id, int Layers)> held)
    {
        _heldLooks = held ?? throw new ArgumentNullException(nameof(held));
        var recolor = StatusRecolor.Which(held.Select(h => h.Id));
        if (recolor != _recolor)
        {
            _recolor = recolor;
            ShowFacing();
        }
    }

    /// <summary>
    /// 照对照表给他那两张图各做一份换过色的，换色那几种各一份（还没画的那个框也做）；图上有表里没有的颜色就一个都不做，交回哪几个缺了。
    /// 由 <see cref="BattleStage"/> 在开打时调，几个人缺的一起报。
    /// </summary>
    public IReadOnlyList<string> UseRecolor(StatusRecolor recolor)
    {
        ArgumentNullException.ThrowIfNull(recolor);
        Texture2D[] pictures = _placeholder is { } box ? [box] : [_figure.PictureFor(BattleFacing.Left), _figure.PictureFor(BattleFacing.Right)];
        var missing = recolor.Missing(pictures.SelectMany(PictureRecolor.ColorsOf));
        if (missing.Count > 0)
        {
            return [$"站位 {Name} 的战斗图（{_figure.ResourcePath}）有 {missing.Count} 个颜色对照表里没有："
                + $"{string.Join("、", missing.Select(c => c.ToString()))} —— 色板里没有的改成色板里的；色板里有的跑 python tools/status_recolor.py 补上"];
        }

        foreach (var statusId in StatusRecolor.Statuses)
        {
            var map = recolor.MapFor(statusId);
            var left = PictureRecolor.Of(pictures[0], map);
            _recolored[statusId] = (left, pictures.Length > 1 ? PictureRecolor.Of(pictures[1], map) : left);
        }

        return [];
    }

    /// <summary>自然回复那一下：回了 HP 冒回 HP 那一阵，回了 MP 冒回 MP 那一阵，冒几秒照样子那一套。</summary>
    public void BurstRegen(bool hp, bool mp)
    {
        if (_particles is null || _looks is null)
        {
            return;
        }

        var until = LookTime + _looks.BurstSeconds;
        if (hp && _looks.HpRegen is { } hpLook)
        {
            _particles.Set(StatusParticles.HpBurst, hpLook, CountOf(hpLook, 1), false, LookTime, until);
        }

        if (mp && _looks.MpRegen is { } mpLook)
        {
            _particles.Set(StatusParticles.MpBurst, mpLook, CountOf(mpLook, 1), false, LookTime, until);
        }
    }

    /// <summary>照这一刻的战斗时钟定冒哪一种、几颗，跟上脚底。挂着的没变、轮到的没换就不重设，只走时间。</summary>
    private void AdvanceLooks(double now)
    {
        if (_particles is null || _rotation is null || _looks is null)
        {
            return;
        }

        var turn = _rotation.Update([.. _heldLooks.Select(held => held.Id)], now);
        var layers = turn.Current is { } current ? _heldLooks.First(held => held.Id == current).Layers : 0;
        var currentLook = turn.Current is null ? null : _looks.Of(turn.Current);
        var count = currentLook is null ? 0 : CountOf(currentLook, layers);
        var big = StatusLookMath.BigAt(Math.Max(1, layers));
        if (_shownCurrent != (turn.Current, count, big, turn.CurrentSince))
        {
            _shownCurrent = (turn.Current, count, big, turn.CurrentSince);
            _particles.Set(StatusParticles.Current, currentLook, count, big, turn.CurrentSince);
        }

        if (_shownPrevious != (turn.Previous, turn.PreviousStoppedAt))
        {
            _shownPrevious = (turn.Previous, turn.PreviousStoppedAt);
            var previous = turn.Previous is null ? null : _looks.Of(turn.Previous);
            var previousCount = previous is null ? 0 : CountOf(previous, Math.Max(1, layers));
            _particles.Set(StatusParticles.Previous, previous, previousCount, big, 0, turn.PreviousStoppedAt);
        }

        _particles.Follow(Position, Visible, now);
    }

    /// <summary>照他那张图搭身边那两块：撒多宽跟着图走，贴着画了的那一块撒，头顶记号的上沿在蓝条下面。</summary>
    private void BuildParticles(int pictureLeft, int pictureWidth)
    {
        var layer = GetParent() ?? throw new InvalidOperationException(
            $"{nameof(BattleSpot)}（节点 {Name}）不在站位那一层下面 —— 身边冒的小点摆在那一层里，与人一起照脚底排前后");
        var settings = _looks!.Settings;
        _builtSettings = settings;
        var rect = StatusLookMath.RectOf(pictureLeft, pictureWidth, HeadHeightWorldPx, settings);
        _particles?.Free();
        _particles = new StatusParticles(layer, Name, rect, (float)(GetIndex() * 17.3), _palette!);
        _particles.SetMarkTop(StatusLookMath.MarkTop(rect, settings));
        _particleRect = rect;
        ShowFigure();
        _rotation = new StatusLookRotation(settings.RotateSeconds);
        _shownCurrent = default;
        _shownPrevious = default;
    }

    /// <summary>
    /// 身边冒的小点贴着他此刻那张图画了的那一块撒，火苗、毒泡、血珠贴着每一行画到哪：转身换了图就照新的那一张；
    /// 编辑器里照预览另画的那一张。
    /// </summary>
    private void ShowFigure()
    {
        if (_particles is null)
        {
            return;
        }

        var (mask, top) = _previewMask is { } preview
            ? (preview, _previewPictureTop)
            : (_facing == BattleFacing.Left ? _drawnLeft : _drawnRight, _pictureTopLeft.Y);
        _particles.SetFigure(StatusLookMath.FigureIn(_particleRect, top, mask));
        _particles.SetOutline(StatusLookMath.OutlineIn(_particleRect, top, mask));
    }

    private static int CountOf(StatusLook look, int layers) => StatusLookMath.CountOf(look.ToSpec(), Math.Max(1, layers));

    /// <summary>
    /// 编辑器里预览：选中这个人、勾了状态，就照讨伐场景根上那一套样子画它们轮流冒。样子那一套或色板读不出来、
    /// 样子配得不对时不画，也不报错：开打时那一道会一次全报。
    /// </summary>
    private void PreviewInEditor(double delta)
    {
        _previewTime += delta;
        var held = Enumerable.Range(0, StatusLookCheck.ParticleStatuses.Count)
            .Where(bit => (PreviewStatuses & (1 << bit)) != 0)
            .Select(bit => (StatusLookCheck.ParticleStatuses[bit], Math.Max(1, PreviewLayers)))
            .ToList();
        if (held.Count == 0)
        {
            StopPreview();
            return;
        }

        // 检查器里改到一半（颜色名只打了一半）时不画，改好了接着画；共用那几格改了就照新的重搭。
        if (_looks is not null && _palette is not null
            && (_looks.Problems(_palette).Count > 0 || _looks.Settings != _builtSettings))
        {
            StopPreview();
        }

        if (_particles is null && !TryStartPreview())
        {
            return;
        }

        // 每一帧重设那几份：检查器里改了样子，当场跟着变。
        _shownCurrent = default;
        _shownPrevious = default;
        _heldLooks = held;
        AdvanceLooks(_previewTime);
        if (_previewBody is not null)
        {
            _previewBody.Texture = StatusRecolor.Which(held.Select(h => h.Item1)) is { } status
                && _previewRecolored.TryGetValue(status, out var recolored)
                ? recolored
                : _previewPicture;
        }
    }

    /// <summary>编辑器里第一次要预览时搭那两块：样子那一套从讨伐场景根上读，色板照游戏里那一份。</summary>
    private bool TryStartPreview()
    {
        if (Body is not Sprite2D body || Figure is not { } figure
            || GetParent()?.GetParent()?.Get(nameof(BattleStage.Looks)).As<StatusLooks>() is not { } looks)
        {
            return false;
        }

        _palette ??= ContentBootstrap.LoadPalette().Entries;
        if (looks.Problems(_palette).Count > 0)
        {
            return false;
        }

        // 编辑器里那张图还没换上（跑起来才照朝向换），左上角照 Offset 与图多大算。
        // 预览时另画他朝右那一张（还没画的画占位框），盖在那个 Sprite2D 上：编辑器里它常常没配图，换色也画在这一张上；
        // 小点贴着这一张画了的那一块撒。这一张不存进场景。
        _looks = looks;
        var size = new Vector2(figure.PictureSize.X, figure.PictureSize.Y);
        var corner = body.Offset - (body.Centered ? size / 2 : Vector2.Zero);
        var topLeft = ToLocal(body.ToGlobal(corner));
        _previewPicture = figure.NotDrawnYet ? NotDrawnYetArt.Box(figure.PictureSize) : figure.PictureFor(BattleFacing.Right);
        _previewMask = PictureMasks.Of(_previewPicture);
        _previewPictureTop = Mathf.RoundToInt(topLeft.Y);
        BuildParticles(Mathf.RoundToInt(topLeft.X), figure.PictureSize.X);

        GetNodeOrNull($"{Name}PreviewBody")?.Free();
        _previewBody = new Sprite2D
        {
            Name = $"{Name}PreviewBody",
            Texture = _previewPicture,
            Centered = body.Centered,
            Offset = body.Offset,
            Position = body.Position,
        };
        AddChild(_previewBody);
        _previewRecolored.Clear();
        try
        {
            var recolor = StatusRecolor.Load(ContentBootstrap.BuildCatalog(), _palette);
            if (recolor.Missing(PictureRecolor.ColorsOf(_previewPicture)).Count == 0)
            {
                foreach (var statusId in StatusRecolor.Statuses)
                {
                    _previewRecolored[statusId] = PictureRecolor.Of(_previewPicture, recolor.MapFor(statusId));
                }
            }
        }
        catch (Exception problem) when (problem is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            // 对照表读不出来或填错了：预览只画粒子，开打时那一道会一次全报。
        }

        return true;
    }

    private void BeginStep()
    {
        _stepFrom = GlobalPosition;
        _stepTime = 0;
        TurnFor(_path[_step].X - _stepFrom.X);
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

    /// <summary>朝那边挪一下（横着挪了 <paramref name="dx"/> 世界像素）之前先转身：横着有分量才转，正上正下不转。</summary>
    private void TurnFor(float dx)
    {
        _facing = BattleFacings.After(_facing, Math.Sign(dx));
        ShowFacing();
    }

    /// <summary>
    /// 照朝向换那一张；还是「暂无」的画占位框，朝哪边都是它；挂着换色的那几种（寒冷、诅咒、露出破绽）换成换过色的那一份。
    /// 身边冒的小点跟着贴到新的那一张上。
    /// </summary>
    private void ShowFacing()
    {
        _body.Texture = _recolor is { } status && _recolored.TryGetValue(status, out var recolored)
            ? (_facing == BattleFacing.Left ? recolored.Left : recolored.Right)
            : _placeholder ?? _figure.PictureFor(_facing);
        ShowFigure();
    }
}
