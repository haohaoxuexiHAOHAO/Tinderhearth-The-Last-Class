using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 战斗日志那一页：点左下角的「日志」打开。上面一行「战斗日志」，下面一块按整行滚的字，这一场记下的每一件事一条一行，
/// 最新的在最下面，打开时停在最下面。按返回关掉，点在框外也关掉。
/// </summary>
/// <remarks>
/// 每一条写成哪一句在 <see cref="BattleLogText"/>，怎么排在 <see cref="BattleLogLayout"/>，放不下时怎么滚在 <see cref="LineScrollText"/>；
/// 本类只把它们翻成节点，搭法与技能说明框（<see cref="SkillInfoDialog"/>）同一套：框是说明框那一件（<c>kit/frame_thin_light</c>），
/// 字取浅底上的正文色，技能与状态的名字取浅底上的强调色（<see cref="HudPalette.PaperEmphasis"/>）。没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
///
/// 由代码搭、登记到界面根上，经导航栈开关：挂在弹窗那一层，开着时世界停着（工作区根 desc/按键操作.md 的「规则」）。
/// 敌人出手播着的时候也打得开，播放跟着停：走路、冲过去、头顶冒的数都挂在跟着世界停的节点上。写的是打开那一刻交来的那几条，
/// 开着时世界停着，不会再多。它铺满一屏、吃掉鼠标，点在框外，左键按下去关上它，点在框里不关；返回键由界面根收。
/// 里面没有按钮，焦点不进来；滚轮滚得了字。
/// </remarks>
public sealed partial class BattleLogDialog : Control
{
    /// <summary>战斗日志那一页是哪一个界面：挂在弹窗那一层，只给人看，归查看类。</summary>
    public static readonly UISurface Surface = new("battle.log", UILayer.Dialog, SurfaceKind.View);

    private readonly UIRoot _ui;
    private readonly LineScrollText _body;

    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="art">素材资源：框与细滚动条从这里取。</param>
    /// <param name="theme">像素主题，与它压着的那一屏同一份。</param>
    /// <param name="title">最上面那一行写什么。</param>
    public BattleLogDialog(UIRoot ui, UIArt art, Theme theme, string title)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(title);
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "BattleLog";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        // 框挡鼠标：点在框里的落不到外面那一层，所以不会被当成点在框外。
        var box = new PanelContainer { Name = "Box", MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride(
            "panel", PixelTheme.Box(art.KitFrameThinLight, BattleLogLayout.Padding, BattleLogLayout.Padding));
        center.AddChild(box);

        var column = new VBoxContainer { Name = "Column", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", BattleLogLayout.GroupGap);
        box.AddChild(column);

        column.AddChild(new Label
        {
            Name = "Title",
            Text = title,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            CustomMinimumSize = new Vector2(BattleLogLayout.BodyWidth, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        });

        _body = new LineScrollText(
            art,
            BattleLogLayout.TextWidth,
            BattleLogLayout.VisibleLines,
            PixelTheme.ToColor(HudPalette.PaperInk),
            PixelTheme.ToColor(HudPalette.PaperEmphasis))
        {
            Name = "Body",
        };
        column.AddChild(_body);
    }

    /// <summary>写这几行、经导航栈打开，停在最下面。</summary>
    /// <param name="lines">这一场屏上已经播到的那几条，照先后，一条一行（<see cref="BattleLogText.Lines"/>）。</param>
    public void Open(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        _ui.Open(Surface);
        _body.ShowLinesFromEnd(lines);
    }

    /// <summary>点在框外：左键按下去关上。右键与滚轮不算点。</summary>
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            _ui.Close(Surface);
        }
    }
}
