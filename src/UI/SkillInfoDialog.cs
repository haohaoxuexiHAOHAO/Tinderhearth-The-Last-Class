using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 技能说明框：右键技能栏上的一个技能时弹出来。上面写名字，这一回合放不了的再一行为什么；下面一块按整行滚的字，
/// 写效果、描述与距离、范围、冷却、消耗。按返回关掉，点在框外也关掉。
/// </summary>
/// <remarks>
/// 每一句写什么在 <see cref="SkillInfoBox"/>，怎么排在 <see cref="SkillInfoLayout"/>，放不下时怎么滚在 <see cref="LineScrollText"/>；
/// 本类只把它们翻成节点。框是说明框那一件（<c>kit/frame_thin_light</c>），字取浅底上的正文色。没有参考图，排法是先排的那一版，
/// 作者实机看了再改那边的数。
///
/// 由代码搭、登记到界面根上，经导航栈开关：挂在弹窗那一层，开着时世界停着（工作区根 desc/按键操作.md 的「规则」）。
/// 它铺满一屏、吃掉鼠标，开着时点不到下面那一屏；点在框外，左键按下去关上它，点在框里不关。右键是看说明那一键，不关它
/// （工作区根 desc/按键操作.md 的「讨伐时」）。返回键由界面根收。里面没有按钮，焦点不进来；滚轮滚得了字（<see cref="LineScrollText"/>）。
/// </remarks>
public sealed partial class SkillInfoDialog : Control
{
    /// <summary>技能说明框是哪一个界面：挂在弹窗那一层，只给人看，归查看类。</summary>
    public static readonly UISurface Surface = new("battle.skill_info", UILayer.Dialog, SurfaceKind.View);

    private readonly UIRoot _ui;
    private readonly Label _name;
    private readonly Label _unusable;
    private readonly LineScrollText _body;

    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="art">素材资源：框与细滚动条从这里取。</param>
    /// <param name="theme">像素主题，与它压着的那一屏同一份。</param>
    public SkillInfoDialog(UIRoot ui, UIArt art, Theme theme)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        ArgumentNullException.ThrowIfNull(art);
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "SkillInfo";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        // 框挡鼠标：点在框里的落不到外面那一层，所以不会被当成点在框外。
        var box = new PanelContainer { Name = "Box", MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride(
            "panel", PixelTheme.Box(art.KitFrameThinLight, SkillInfoLayout.Padding, SkillInfoLayout.Padding));
        center.AddChild(box);

        var column = new VBoxContainer { Name = "Column", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", SkillInfoLayout.GroupGap);
        box.AddChild(column);

        var header = new VBoxContainer { Name = "Header", MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", SkillInfoLayout.HeaderRowGap);
        column.AddChild(header);
        _name = Line("Name");
        header.AddChild(_name);
        _unusable = Line("Unusable");
        header.AddChild(_unusable);

        _body = new LineScrollText(
            art, SkillInfoLayout.TextWidth, SkillInfoLayout.VisibleLines, PixelTheme.ToColor(HudPalette.PaperInk))
        {
            Name = "Body",
        };
        column.AddChild(_body);
    }

    /// <summary>写这一份，经导航栈打开；字回到最上面。</summary>
    /// <param name="info">说明框里那几样。</param>
    /// <param name="unusable">这一回合放不了时那一行为什么；放得了，或者不是玩家操作的回合，给 <c>null</c>，那一行藏起来。</param>
    public void Open(SkillInfo info, string? unusable)
    {
        ArgumentNullException.ThrowIfNull(info);
        _name.Text = info.Name;
        _unusable.Text = unusable ?? "";
        _unusable.Visible = unusable is not null;
        _body.ShowParagraphs(info.Paragraphs);
        _ui.Open(Surface);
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

    /// <summary>上面那一组里的一行：浅底上的正文色，宽照下面那一块，放不下时折行。</summary>
    private static Label Line(string name) => new()
    {
        Name = name,
        ThemeTypeVariation = PixelTheme.PaperLabel,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(SkillInfoLayout.BodyWidth, 0),
        MouseFilter = MouseFilterEnum.Ignore,
    };
}
