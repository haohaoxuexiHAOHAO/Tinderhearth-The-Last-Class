using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 世界空间 UI：读条圆环、头顶的血条与蓝条、头顶的记号、瞄准时写的数与伤害数字，都画在角色身上、跟着角色走。
/// </summary>
/// <remarks>
/// 挂载点必须是 <see cref="UILayer.WorldSpace"/>，不能改成 <see cref="UILayer.Hud"/>。那一层开了
/// <c>FollowViewportEnabled</c>（见 <see cref="UIRoot"/>），所以它的子节点用世界坐标、自动跟着
/// 相机变换与缩放走，元素只要跟着目标报的那个脚底节点走就对齐了。换成 Hud 层不报错，表现是读条跑到界面角落去。
///
/// 往谁身上挂由目标自己报（<see cref="IWorldUITarget"/>）：头顶那几样按它报的头顶摆、条宽按体型档给，尺寸与偏移
/// 全取自 <see cref="WorldUILayout"/>；读条圆环不跟身高走。显示的值由调用方给，这里不写玩法数字。
/// 状态小图标不画在头顶，在讨伐那一屏技能栏上方那一行（<see cref="BattleHud"/>）。
///
/// 两根条都是 <see cref="GaugeBar"/>，伤害数字到期直接消失、不做半透明淡出 —— 见设计仓
/// production/像素绘制原则.md 的「硬边、抗锯齿与点绘」一节。字用全局回退字体，像素主题装上之后就是像素字体（<see cref="PixelTheme"/>）。
/// </remarks>
public sealed partial class WorldSpaceUI : Node
{
    private readonly CanvasLayer _layer;
    private readonly UIArt _art;
    private readonly GaugeChaseSettings _chase;
    private readonly CastRing _ring;
    private readonly List<WorldGauges> _bars = [];
    private readonly List<WorldHeadMarks> _marks = [];
    private readonly List<WorldHeadText> _aims = [];
    private readonly List<DamageNumber> _damage = [];
    private WorldUIOptions _options = WorldUIOptions.Default;

    /// <summary>装好世界空间那一层的元素。读条圆环与血条的图从素材资源取，血条回血时追多快由调用方给。</summary>
    public WorldSpaceUI(UIRoot ui, UIArt art, GaugeChaseSettings chase)
    {
        _layer = ui.LayerOf(UILayer.WorldSpace);        // 世界空间层，不能换成 Hud 层
        _art = art;
        _chase = chase ?? throw new ArgumentNullException(nameof(chase));
        _ring = new CastRing(art);
        _layer.AddChild(_ring);
    }

    /// <summary>读条圆环，整个场景共用这一个。</summary>
    public CastRing Ring => _ring;

    /// <summary>现在挂出来的那些条，一个人一对。</summary>
    public IReadOnlyList<WorldGauges> Bars => _bars;

    /// <summary>伤害数字当前开没开。</summary>
    public bool DamageEnabled => _options.ShowDamageNumbers;

    /// <summary>此刻还在世界里飘着的伤害数字个数。</summary>
    public int LiveDamageCount => _damage.Count(GodotObject.IsInstanceValid);

    /// <summary>读条圆环跟谁走（执行者）：贴在它画出来的脚底上，不跟身高走。</summary>
    public void TrackCast(IWorldUITarget target) => _ring.Track(FeetOf(target));

    /// <summary>更新读条状态。被打断时圆环就隐藏，玩家看得出读条断了。</summary>
    public void SetCast(CastState state) => _ring.Set(state);

    /// <summary>给一个人挂血条与蓝条，每个人都有这一对。目标没报头顶高度或体型档当场抛。</summary>
    public WorldGauges AttachGauges(IWorldUITarget target, GaugeLevel health, GaugeLevel mana)
    {
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(mana);
        var bars = new WorldGauges(_art, _chase, AnchorOf(target));
        _layer.AddChild(bars);
        bars.Track(FeetOf(target));
        bars.Set(health, mana);
        _bars.Add(bars);
        return bars;
    }

    /// <summary>给一个人挂头顶的记号那一排，起先一个都不画。目标没报头顶高度或体型档当场抛。</summary>
    public WorldHeadMarks AttachHeadMarks(IWorldUITarget target)
    {
        var marks = new WorldHeadMarks(AnchorOf(target));
        _layer.AddChild(marks);
        marks.Track(FeetOf(target));
        _marks.Add(marks);
        return marks;
    }

    /// <summary>在一个人头顶写瞄准时的那一行数：他头顶有记号的写在记号上面。目标没报头顶高度或体型档当场抛。</summary>
    public void ShowAim(IWorldUITarget target, string text, bool hasHeadMarks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var aim = new WorldHeadText(AnchorOf(target), text, PixelTheme.Ink, hasHeadMarks);
        _layer.AddChild(aim);
        aim.Track(FeetOf(target));
        _aims.Add(aim);
    }

    /// <summary>撤掉瞄准时写的那几行。</summary>
    public void ClearAims()
    {
        foreach (var aim in _aims.Where(GodotObject.IsInstanceValid))
        {
            aim.QueueFree();
        }

        _aims.Clear();
    }

    /// <summary>撤掉所有血条。</summary>
    public void ClearBars()
    {
        foreach (var bar in _bars.Where(GodotObject.IsInstanceValid))
        {
            bar.QueueFree();
        }

        _bars.Clear();
    }

    /// <summary>
    /// 离开场景树时收掉自己挂在世界空间层上的元素。
    /// </summary>
    /// <remarks>
    /// 这些元素是本类加到 <see cref="UILayer.WorldSpace"/> 层上的，不是本节点的子节点，
    /// 所以本节点被释放时引擎不会顺带收掉它们 —— 不显式收的话它们会留在层上。
    /// </remarks>
    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_ring))
        {
            _ring.QueueFree();
        }

        ClearBars();
        ClearAims();
        foreach (var node in _marks.Concat<Node>(_damage).Where(GodotObject.IsInstanceValid))
        {
            node.QueueFree();
        }

        _marks.Clear();
        _damage.Clear();
    }

    /// <summary>设显示开关。伤害数字默认开着，默认值见 <see cref="WorldUIOptions"/>。</summary>
    public void SetOptions(WorldUIOptions options) => _options = options;

    /// <summary>讨伐时的倍速：新冒的伤害数字飘得按倍数快（<see cref="BattleSpeeds"/>）。基地与城区里一直是一倍。</summary>
    public BattleSpeed PlaybackSpeed { get; set; } = BattleSpeed.Normal;

    /// <summary>在目标头顶冒一个伤害数字。开关关着时什么都不冒，但目标没报头顶高度或体型档照样当场抛。</summary>
    /// <param name="target">冒在谁头顶。</param>
    /// <param name="popup">冒什么。</param>
    /// <param name="row">同一下同时冒几个时这是第几个，从 0 数：往上让一行一个（<see cref="WorldUILayout.DamageRowOffsetY"/>）。</param>
    public void PopDamage(IWorldUITarget target, DamagePopup popup, int row = 0)
    {
        ArgumentNullException.ThrowIfNull(popup);

        // 先核再看开关：开关关着时也要让没报的目标露出来，不等玩家打开那一项。
        var anchor = AnchorOf(target);
        if (!_options.ShowDamageNumbers)
        {
            return;
        }

        // 伤害数字到期会自己 QueueFree（见 DamageNumber._Process），但不会把自己从这张表里摘掉。
        // 所以每次冒新数字前先清掉已经消失的，否则一场战斗下来这张表会越来越长。
        _damage.RemoveAll(n => !GodotObject.IsInstanceValid(n));

        var num = new DamageNumber(
            popup, FeetOf(target).GlobalPosition + new Vector2(0, WorldUILayout.DamageRowOffsetY(row)), anchor, BattleSpeeds.Factor(PlaybackSpeed));
        _layer.AddChild(num);
        _damage.Add(num);
    }

    /// <summary>目标报的头顶高度与体型档，核过的；缺哪一项都抛，并说清是哪个目标。</summary>
    private static WorldUIAnchor AnchorOf(IWorldUITarget target) =>
        WorldUIAnchor.Of(NameOf(target), target.HeadHeightWorldPx, target.BodyTier);

    /// <summary>目标报的那个脚底节点。还没建出来（目标没就绪）就抛，不跟着一个空节点走。</summary>
    private static Node2D FeetOf(IWorldUITarget target) =>
        target.WorldUIFeet ?? throw new InvalidOperationException(
            $"目标「{NameOf(target)}」画出来的脚底那个节点还没有 —— 等它就绪之后再往它身上挂东西");

    private static string NameOf(IWorldUITarget target) => target is Node node ? node.Name : target.GetType().Name;
}

/// <summary>
/// 读条圆环：作者画的底环（<c>world/ring_cast</c>）上叠那一圈（<c>world/ring_cast_fill</c>），那一圈按进度露出，跟着执行者走。
/// </summary>
/// <remarks>
/// 按角度露出交给引擎的进度条（顺时针填充那一种）：它按进度切出那一圈的一扇，从 12 点方向起、顺时针转满一圈就是读完，
/// 不拉伸、不染色。圆环的中心落在执行者身上，所以往左上各挪半张；两个边长都是偶数，挪完仍在整像素上。
/// </remarks>
public sealed partial class CastRing : Node2D
{
    private readonly TextureProgressBar _dial;
    private Node2D? _target;
    private CastState _state = CastState.Idle;

    /// <summary>装一个读条圆环。两张图从素材资源取，缺了当场报错。</summary>
    public CastRing(UIArt art)
    {
        Name = "CastRing";
        Visible = false;
        _dial = new TextureProgressBar
        {
            Name = "Dial",
            TextureUnder = HudPlace.Piece(art.WorldRingCast, "world/ring_cast"),
            TextureProgress = HudPlace.Piece(art.WorldRingCastFill, "world/ring_cast_fill"),
            FillMode = (int)TextureProgressBar.FillModeEnum.Clockwise,
            MinValue = 0,
            MaxValue = 1,
            Step = 0,           // 不按步取整：读条是连续的
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(-WorldUILayout.RingWidth / 2, -WorldUILayout.RingHeight / 2),
        };
        AddChild(_dial);
    }

    public void Track(Node2D target) => _target = target;

    public void Set(CastState state)
    {
        _state = state;
        Visible = state.Visible;
        _dial.Value = state.ClampedProgress;
    }

    public override void _Process(double delta)
    {
        if (_target is not null)
        {
            Position = _target.GlobalPosition;   // 贴在执行者身上
        }
    }

    /// <summary>当前读条进度，0 到 1。</summary>
    public double Progress => _state.ClampedProgress;
}

/// <summary>头顶的血条与蓝条：浮在目标头顶上方，跟着目标画出来的脚底走。每个人都有这一对，血条在上。</summary>
/// <remarks>
/// 两根都是 <see cref="GaugeBar"/>：小号那一套槽，一根填生命那张、一根填法力那张，回复时追上去、扣的当场落到新的长度。
/// 宽按目标的体型档给、顶边按它报的头顶摆，横着居中在脚底上（<see cref="WorldUILayout"/>）。
/// </remarks>
public sealed partial class WorldGauges : Node2D
{
    private readonly GaugeBar _health;
    private readonly GaugeBar _mana;
    private Node2D? _feet;
    private GaugeLevel _healthLevel = new(0, 0);

    /// <summary>装这一对。槽与填充从素材资源取，缺了当场报错；宽与高度照目标报的那两样。</summary>
    public WorldGauges(UIArt art, GaugeChaseSettings chase, WorldUIAnchor anchor)
    {
        Name = "WorldGauges";
        var width = WorldUILayout.HealthBarWidthOf(anchor.Tier);
        var left = WorldUILayout.HealthBarLeftX(anchor.Tier);
        _health = new GaugeBar(art, art.HudBarFillHp, "hud/bar_fill_hp", width, chase)
        {
            Name = "Health",
            Position = new Vector2(left, WorldUILayout.HealthBarTopY(anchor)),
        };
        AddChild(_health);
        _mana = new GaugeBar(art, art.HudBarFillMp, "hud/bar_fill_mp", width, chase)
        {
            Name = "Mana",
            Position = new Vector2(left, WorldUILayout.ManaBarTopY(anchor)),
        };
        AddChild(_mana);
    }

    /// <summary>跟着哪个节点走：目标报的那个脚底。</summary>
    public void Track(Node2D feet) => _feet = feet;

    /// <summary>两根一起换。第一次直接画到那么长，之后回复时追上去、扣的当场落下去（<see cref="GaugeBar.Set"/>）。</summary>
    public void Set(GaugeLevel health, GaugeLevel mana)
    {
        SetHealth(health);
        ArgumentNullException.ThrowIfNull(mana);
        _mana.Set(mana.Ratio);
    }

    /// <summary>只换血条：挨打时一下一下扣，蓝条等这一下播完再跟。</summary>
    public void SetHealth(GaugeLevel health)
    {
        _healthLevel = health ?? throw new ArgumentNullException(nameof(health));
        _health.Set(health.Ratio);
    }

    public override void _Process(double delta)
    {
        if (_feet is not null)
        {
            Position = _feet.GlobalPosition;
        }
    }

    /// <summary>剩余血量占上限的比例，0 到 1。</summary>
    public double Ratio => _healthLevel.Ratio;
}

/// <summary>头顶的记号那一排：血条上面，横着居中在脚底上。现在只有要清的目标头顶那面小旗。</summary>
/// <remarks>
/// 画好的图原样画；还是「暂无」的写那一样名字的第一个字，在小图标那么大的一格里居中（<see cref="IconPlaceholder"/>）。
/// 状态小图标不画在这里，在技能栏上方那一行（<see cref="BattleHud"/>）。
/// </remarks>
public sealed partial class WorldHeadMarks : Node2D
{
    private readonly WorldUIAnchor _anchor;
    private IReadOnlyList<ItemPicture> _pictures = [];
    private Node2D? _feet;

    /// <summary>装一排，起先一个都不画。</summary>
    public WorldHeadMarks(WorldUIAnchor anchor)
    {
        Name = "WorldHeadMarks";
        _anchor = anchor;
    }

    /// <summary>此刻画着几个。</summary>
    public int Count => _pictures.Count;

    /// <summary>跟着哪个节点走：目标报的那个脚底。</summary>
    public void Track(Node2D feet) => _feet = feet;

    /// <summary>换成这几个，照给的先后从左往右画。</summary>
    public void Set(IReadOnlyList<ItemPicture> pictures)
    {
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_feet is not null)
        {
            Position = _feet.GlobalPosition;
        }
    }

    public override void _Draw()
    {
        var top = WorldUILayout.HeadMarkTopY(_anchor);
        var font = ThemeDB.FallbackFont;
        for (var i = 0; i < _pictures.Count; i++)
        {
            var left = WorldUILayout.HeadMarkLeftX(_pictures.Count, i);
            if (_pictures[i].Texture is { } texture)
            {
                DrawTexture(texture, new Vector2(left, top));
                continue;
            }

            var baseline = top + font.GetAscent(UIMetrics.FontSize);
            DrawString(font, new Vector2(left, baseline), _pictures[i].Placeholder, HorizontalAlignment.Center,
                WorldUILayout.HeadMarkSide, UIMetrics.FontSize, PixelTheme.Ink);
        }
    }
}

/// <summary>头顶写的一行字：瞄准时写的命中几率与伤害，在头顶最上面那一样再往上。</summary>
public sealed partial class WorldHeadText : Node2D
{
    private readonly WorldUIAnchor _anchor;
    private readonly string _text;
    private readonly Color _color;
    private readonly bool _hasHeadMarks;
    private Node2D? _feet;

    /// <summary>写这一行，用这个颜色；他头顶有记号的写在记号上面。</summary>
    public WorldHeadText(WorldUIAnchor anchor, string text, Color color, bool hasHeadMarks)
    {
        Name = "WorldHeadText";
        _anchor = anchor;
        _text = text;
        _color = color;
        _hasHeadMarks = hasHeadMarks;
    }

    /// <summary>跟着哪个节点走：目标报的那个脚底。</summary>
    public void Track(Node2D feet) => _feet = feet;

    public override void _Process(double delta)
    {
        if (_feet is not null)
        {
            Position = _feet.GlobalPosition;
        }
    }

    public override void _Draw() =>
        DrawString(ThemeDB.FallbackFont,
            new Vector2(WorldUILayout.HeadTextLeftX, WorldUILayout.AimTextBaselineY(_anchor, _hasHeadMarks)), _text,
            HorizontalAlignment.Center, WorldUILayout.HeadTextWidth, UIMetrics.FontSize, _color);
}

/// <summary>伤害数字：从目标报的头顶冒出，向上飘 <see cref="WorldUILayout.DamageFloatDistancePx"/> 后消失。</summary>
/// <remarks>命中、暴击、未命中三种写什么、什么颜色判在规则层（<see cref="DamagePopup"/>），这里照着画。</remarks>
public sealed partial class DamageNumber : Node2D
{
    private readonly DamagePopup _popup;
    private readonly Color _color;
    private readonly Vector2 _base;
    private readonly WorldUIAnchor _anchor;
    private readonly int _speed;
    private double _elapsed;

    /// <summary>在 <paramref name="spawnFeet"/>（目标画出来的脚底，世界坐标）上方冒一个；冒出来之后不再跟着目标走。</summary>
    /// <param name="popup">冒什么。</param>
    /// <param name="spawnFeet">冒在谁脚底的上方。</param>
    /// <param name="anchor">那个人的头顶高度与体型档。</param>
    /// <param name="speed">冒出来那一刻的倍数：飘得跟着快。</param>
    public DamageNumber(DamagePopup popup, Vector2 spawnFeet, WorldUIAnchor anchor, int speed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(speed, 1);
        Name = "DamageNumber";
        _speed = speed;
        _popup = popup;
        _color = PixelTheme.ToColor(popup.Color);
        _base = spawnFeet;
        _anchor = anchor;
        Position = spawnFeet + new Vector2(0, WorldUILayout.DamageStartOffsetY(anchor));
    }

    /// <summary>这一个是哪一种、写的是什么。</summary>
    public DamagePopup Popup => _popup;

    public override void _Process(double delta)
    {
        _elapsed += delta * _speed;
        var life = _elapsed / WorldUILayout.DamageLifetimeSeconds;
        if (life >= 1.0)
        {
            QueueFree();        // 到期直接消失，不做半透明淡出
            return;
        }

        Position = _base + new Vector2(0, (float)WorldUILayout.DamageRiseAt(life, _anchor));
    }

    public override void _Draw() =>
        DrawString(ThemeDB.FallbackFont, new Vector2(WorldUILayout.HeadTextLeftX, 0), _popup.Text,
            HorizontalAlignment.Center, WorldUILayout.HeadTextWidth, UIMetrics.FontSize, _color);
}
