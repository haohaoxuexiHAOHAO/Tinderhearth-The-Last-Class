using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 角色信息面板：讨伐时右键格子上的一个人弹出来。左上是他的小头像，直接放在框上、不加框，右边写名字；下一行 HP 与 MP；
/// 再下面是他会的技能，一个图标加名字，没见过的画未知那一张；最下面一块按整行滚的字，写状态、属性与面板上的数。
/// 按返回关掉，点在框外也关掉。
/// </summary>
/// <remarks>
/// 每一句写什么在 <see cref="CharacterInfoBox"/>，怎么排在 <see cref="CharacterInfoLayout"/>，放不下时怎么滚在 <see cref="LineScrollText"/>；
/// 本类只把它们翻成节点，搭法与技能说明框（<see cref="SkillInfoDialog"/>）同一套：框是说明框那一件（<c>kit/frame_thin_light</c>），
/// 字取浅底上的正文色。没有参考图，排法是先排的那一版，作者实机看了再改那边的数。
///
/// 认得的技能右键那一格，弹它的说明框（<see cref="SkillInfoRequested"/>），数照这个人的属性算；说明框叠在本面板上面，
/// 返回先关它。没见过的那一格右键不弹：说明框会把没见过的技能写出来。
///
/// 由代码搭、登记到界面根上，经导航栈开关：挂在弹窗那一层，开着时世界停着。它铺满一屏、吃掉鼠标，开着时点不到下面那一屏；
/// 点在框外，左键按下去关上它，点在框里不关。返回键由界面根收。里面没有按钮，焦点不进来；滚轮滚得了字。
/// </remarks>
public sealed partial class CharacterInfoDialog : Control
{
    /// <summary>角色信息面板是哪一个界面：挂在弹窗那一层，只给人看，归查看类。</summary>
    public static readonly UISurface Surface = new("battle.character_info", UILayer.Dialog, SurfaceKind.View);

    private readonly UIRoot _ui;
    private readonly TextureRect _head;
    private readonly Label _headPlaceholder;
    private readonly Label _name;
    private readonly Label _vitals;
    private readonly GridContainer _skills;
    private readonly LineScrollText _body;

    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="art">素材资源：框与细滚动条从这里取。</param>
    /// <param name="theme">像素主题，与它压着的那一屏同一份。</param>
    public CharacterInfoDialog(UIRoot ui, UIArt art, Theme theme)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        ArgumentNullException.ThrowIfNull(art);
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = "CharacterInfo";
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        // 框挡鼠标：点在框里的落不到外面那一层，所以不会被当成点在框外。
        var box = new PanelContainer { Name = "Box", MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride(
            "panel", PixelTheme.Box(art.KitFrameThinLight, CharacterInfoLayout.Padding, CharacterInfoLayout.Padding));
        center.AddChild(box);

        var column = new VBoxContainer { Name = "Column", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", CharacterInfoLayout.GroupGap);
        box.AddChild(column);

        var header = new VBoxContainer { Name = "Header", MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", CharacterInfoLayout.HeaderRowGap);
        column.AddChild(header);

        // 第一行：小头像与名字。小头像那一格一个小图标大，还没画的写名字的第一个字。
        var title = new HBoxContainer { Name = "Title", MouseFilter = MouseFilterEnum.Ignore };
        title.AddThemeConstantOverride("separation", CharacterInfoLayout.IconGap);
        header.AddChild(title);
        _head = Icon("Head");
        title.AddChild(_head);
        _headPlaceholder = Placeholder("HeadPlaceholder");
        title.AddChild(_headPlaceholder);
        _name = Line("Name", CharacterInfoLayout.NameWidth);
        title.AddChild(_name);

        _vitals = Line("Vitals", CharacterInfoLayout.BodyWidth);
        header.AddChild(_vitals);

        _skills = new GridContainer
        {
            Name = "Skills",
            Columns = CharacterInfoLayout.SkillColumns,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _skills.AddThemeConstantOverride("h_separation", CharacterInfoLayout.SkillColumnGap);
        _skills.AddThemeConstantOverride("v_separation", CharacterInfoLayout.SkillRowGap);
        header.AddChild(_skills);

        _body = new LineScrollText(
            art,
            CharacterInfoLayout.TextWidth,
            CharacterInfoLayout.VisibleLines,
            PixelTheme.ToColor(HudPalette.PaperInk),
            PixelTheme.ToColor(HudPalette.PaperEmphasis))
        {
            Name = "Body",
        };
        column.AddChild(_body);
    }

    /// <summary>右键了面板上一个认得的技能（交它的标识）：要看它的说明，数照这个人的属性算。</summary>
    public event Action<string>? SkillInfoRequested;

    /// <summary>写这一个人，经导航栈打开；字回到最上面。</summary>
    /// <param name="info">面板上那几样。</param>
    /// <param name="head">他的小头像，或者还没画时写的那一个字。</param>
    /// <param name="skills">每个技能那一格画什么，与 <see cref="CharacterInfo.Skills"/> 一一对应：认得的是那个技能的图标，没见过的是未知那一张。</param>
    public void Open(CharacterInfo info, ItemPicture head, IReadOnlyList<ItemPicture> skills)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(head);
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Count != info.Skills.Count)
        {
            throw new ArgumentException($"技能有 {info.Skills.Count} 个，交来的图是 {skills.Count} 张", nameof(skills));
        }

        _head.Texture = head.Texture;
        _head.Visible = head.Texture is not null;
        _headPlaceholder.Text = head.Placeholder ?? "";
        _headPlaceholder.Visible = head.Texture is null;
        _name.Text = info.Title;
        _vitals.Text = info.Vitals;

        foreach (var old in _skills.GetChildren())
        {
            _skills.RemoveChild(old);
            old.QueueFree();
        }

        for (var i = 0; i < skills.Count; i++)
        {
            _skills.AddChild(SkillCell(i, info.Skills[i], skills[i]));
        }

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

    /// <summary>
    /// 一个技能那一格：图标加名字，照 <see cref="CharacterInfoLayout.SkillWidth"/> 留宽。认得的那一格接右键，右键弹它的说明。
    /// </summary>
    private HBoxContainer SkillCell(int index, InfoSkill skill, ItemPicture picture)
    {
        var cell = new HBoxContainer
        {
            Name = $"Skill{index}",
            CustomMinimumSize = new Vector2(CharacterInfoLayout.SkillWidth, CharacterInfoLayout.SkillHeight),
            MouseFilter = skill.SkillId is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop,
        };
        cell.AddThemeConstantOverride("separation", CharacterInfoLayout.IconGap);
        if (picture.Texture is { } texture)
        {
            var icon = Icon("Icon");
            icon.Texture = texture;
            cell.AddChild(icon);
        }
        else
        {
            var placeholder = Placeholder("Placeholder");
            placeholder.Text = picture.Placeholder ?? "";
            cell.AddChild(placeholder);
        }

        cell.AddChild(new Label
        {
            Name = "Name",
            Text = skill.Name,
            ThemeTypeVariation = PixelTheme.PaperLabel,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        });

        if (skill.SkillId is { } id)
        {
            cell.GuiInput += input =>
            {
                if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                {
                    cell.AcceptEvent();
                    SkillInfoRequested?.Invoke(id);
                }
            };
        }

        return cell;
    }

    /// <summary>一个小图标那么大的一格图，原尺寸放、不拉伸。</summary>
    private static TextureRect Icon(string name) => new()
    {
        Name = name,
        CustomMinimumSize = Vector2.One * UIMetrics.IconSmall,
        StretchMode = TextureRect.StretchModeEnum.Keep,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>还没画的那一格写的那一个字：一个小图标那么大，居中，浅底上的正文色。</summary>
    private static Label Placeholder(string name) => new()
    {
        Name = name,
        ThemeTypeVariation = PixelTheme.PaperLabel,
        CustomMinimumSize = Vector2.One * UIMetrics.IconSmall,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>上面那一组里的一行：浅底上的正文色，照给的宽折行。</summary>
    private static Label Line(string name, int width) => new()
    {
        Name = name,
        ThemeTypeVariation = PixelTheme.PaperLabel,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(width, 0),
        MouseFilter = MouseFilterEnum.Ignore,
    };
}
