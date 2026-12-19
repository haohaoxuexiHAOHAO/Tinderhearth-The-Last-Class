using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 一根资源条：作者画的槽，加一条按数值改长短的填充。头顶的血条就是它。
/// </summary>
/// <remarks>
/// 照设计仓 production/界面绘制约定.md 那张「代码管什么」表：槽 <c>hud/bar_track</c> 横着拉开；填充是从作者那条满的里切出来的
/// 一块，每一列一样，摆在槽里放填充的那一片上（<see cref="HudLayout.GaugeChannelInsetX"/>、<see cref="HudLayout.GaugeChannelInsetY"/>），
/// 按数值从左往右露出、拉多长都是那几道色带；不染色。那一片在不在那里，搭的时候认一遍（<see cref="HudPlace.RequireChannel"/>）。
/// 回血时填充逐帧追上数值，扣血当场落到新的长度（<see cref="GaugeChase"/>）。
/// </remarks>
public sealed partial class GaugeBar : Control
{
    private readonly int _width;
    private readonly GaugeChaseSettings _chaseSettings;
    private readonly TextureRect _fill;
    private GaugeChase? _chase;

    /// <summary>装一根资源条。槽与填充从素材资源取，缺了或槽里那一片认不出当场报错。</summary>
    /// <param name="art">素材资源。</param>
    /// <param name="fill">这一条用哪张填充。</param>
    /// <param name="fillName">那张填充在素材资源里叫什么，报错时用。</param>
    /// <param name="width">整根条多宽，界面像素。高是槽那张图的高（<see cref="HudLayout.GaugeBarHeight"/>）。</param>
    /// <param name="chase">回血时追多快。</param>
    public GaugeBar(UIArt art, Texture2D? fill, string fillName, int width, GaugeChaseSettings chase)
    {
        Name = "Bar";
        CustomMinimumSize = new Vector2(width, HudLayout.GaugeBarHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        _width = width;
        _chaseSettings = chase ?? throw new ArgumentNullException(nameof(chase));

        // 槽中段每一列都一样，拉伸与平铺画出来一样。
        var track = HudPlace.Stretch(art.HudBarTrack, "hud/bar_track", NinePatchRect.AxisStretchMode.Stretch);
        track.Name = "Track";
        track.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(track);
        HudPlace.RequireChannel(track.Texture, "hud/bar_track");

        // 填充每一列一样，按长度拉开或压短画出来都是那几道色带。
        _fill = new TextureRect
        {
            Name = "Fill",
            Texture = HudPlace.Piece(fill, fillName),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            OffsetLeft = HudLayout.GaugeChannelInsetX,
            OffsetTop = HudLayout.GaugeChannelInsetY,
            OffsetRight = HudLayout.GaugeChannelInsetX,
            OffsetBottom = HudLayout.GaugeChannelInsetY + HudLayout.GaugeFillHeight,
            Visible = false,
        };
        AddChild(_fill);
    }

    /// <summary>填充现在画了多长，界面像素。</summary>
    public int Length => _chase?.Fill ?? 0;

    /// <summary>
    /// 按比例改长度。第一次直接画到那么长；之后回血时追上去，扣血当场落下去。比例先钳，取整在 <see cref="HudLayout.GaugeFillLength"/> 里。
    /// </summary>
    public void Set(double ratio)
    {
        var length = HudLayout.GaugeFillLength(ratio, _width);
        if (_chase is null)
        {
            _chase = new GaugeChase(_chaseSettings, length);
        }
        else
        {
            _chase.Retarget(length);
        }

        Show(_chase);
    }

    public override void _Process(double delta)
    {
        // 停在数值上就不再每帧走：多数时候条是不动的。
        if (_chase is null || _chase.Settled)
        {
            SetProcess(false);
            return;
        }

        _chase.Advance(delta);
        Show(_chase);
    }

    private void Show(GaugeChase chase)
    {
        _fill.OffsetRight = HudLayout.GaugeChannelInsetX + chase.Fill;
        _fill.Visible = chase.Fill > 0;
        SetProcess(!chase.Settled);
    }
}
