using Godot;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>属性那一页从哪读、加完时找谁说。基地那片地在就绪时交给游戏菜单。</summary>
/// <param name="World">现在那一份世界：每个人练到了哪在它里面（<see cref="WorldState.Growth"/>）。每次打开现读：睡一觉之后世界状态换了一份。</param>
/// <param name="Combat">讨伐要读的内容：升级那一份配置与属性怎么换算成面板。</param>
/// <param name="People">这一页换着看的那几个人，照先后：主角在第一个，后面是名册里的学生。</param>
/// <param name="Context">现在是什么场合：只在基地里加得了点（<see cref="AttributesPage.CanAllocateIn"/>）。</param>
/// <param name="Notify">加完那一下屏上出一行字（即时提示）。</param>
public sealed record AttributesPageSource(
    Func<WorldState> World,
    CombatContent Combat,
    IReadOnlyList<CharacterDefinition> People,
    Func<UIContext> Context,
    Action<string> Notify);

/// <summary>
/// 游戏菜单角色面板的属性那一页：左边换人那两个按钮、这个人几级、经验条与点数、四项属性一项一行（后面一个加一点的按钮）、重置与确认加点；
/// 右边是面板上的数，一行一两项，放不下按整行滚。
/// </summary>
/// <remarks>
/// 写什么判在规则层（<see cref="AttributesPage"/>），加不加得了判在 <see cref="AllocationDraft"/>，怎么排在 <see cref="AttributesPageLayout"/>；
/// 本类只把它们翻成节点，不设一个颜色，按钮与字的样子从主题取。这一页照紫色晶石的角色页先拼的临时那一版，作者画好界面图之后整体换掉。
///
/// 经验条只画露出多少，不写数：鼠标指着它停一会儿（项目设置里提示框那一项），下面弹一个小窗写这一级攒了多少与升下一级要多少。
/// 键盘与手柄的焦点不停在条上。
///
/// 点「+」只记在这一页上，面板上那几项照加了之后的数写；点「确认加点」先弹一道确认，点了加点才分进去，屏上一行字说加了什么。
/// 换人、离开这一页，还没确认的就不要了。关卡里这一页只看：那几个按钮都灰着。
///
/// 每次 <see cref="Refresh"/> 都照世界的当前值重画：游戏菜单开着时世界停着，点数只在这一页自己手里变。
/// </remarks>
public sealed partial class AttributesPageView : HBoxContainer, IGameMenuPage
{
    /// <summary>确认加点之前那一问是哪一个界面：挂在弹窗那一层，动的是这个人练到的那一份，归操作类。</summary>
    public static readonly UISurface AskSurface = new("attributes.ask", UILayer.Dialog, SurfaceKind.Manage);

    private static readonly AttributeKind[] Kinds = Enum.GetValues<AttributeKind>();

    private readonly TextCatalog _text;
    private readonly AttributesPageSource _source;
    private readonly UIRoot _ui;
    private readonly Theme _theme;
    private readonly AllocationDraft _draft = new();
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Label _title;
    private readonly Control _experience;
    private readonly TextureRect _experienceFill;
    private readonly PanelContainer _experienceTip;
    private readonly Label _experienceTipText;
    private readonly Godot.Timer _experienceTipDelay;
    private readonly Label _points;
    private readonly Label[] _attributes;
    private readonly Button[] _adds;
    private readonly Button _reset;
    private readonly Button _confirm;
    private readonly LineScrollText _panel;
    private ConfirmDialog? _ask;
    private int _person;

    /// <summary>搭一页。素材资源、文本表、界面根与主题由游戏菜单给，从哪读由基地那片地给。</summary>
    /// <param name="art">素材资源：经验条与细滚动条从这里取。</param>
    /// <param name="text">文本表。</param>
    /// <param name="source">从哪读、加完时找谁说。</param>
    /// <param name="ui">界面根：确认之前那一问登记在它上面、经它的导航栈开关。</param>
    /// <param name="theme">像素主题：那一问不在游戏菜单下面，接不到游戏菜单那一份，由这里转交。</param>
    public AttributesPageView(UIArt art, TextCatalog text, AttributesPageSource source, UIRoot ui, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(art);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        if (_source.People.Count == 0)
        {
            throw new ArgumentException("属性那一页一个人都没有可看的：至少要有主角", nameof(source));
        }

        Name = "AttributesPage";
        AddThemeConstantOverride("separation", AttributesPageLayout.ColumnGap);

        // 左边：这几块的高与间距跟 AttributesPageLayout.LeftHeight 逐项对应；三组之间隔两组那一档。
        var left = new VBoxContainer
        {
            Name = "Left",
            CustomMinimumSize = new Vector2(AttributesPageLayout.LeftWidth, 0),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        left.AddThemeConstantOverride("separation", AttributesPageLayout.GroupGap);
        AddChild(left);

        // 换人那一排与下面写着是谁的那几行是一组。
        var head = new VBoxContainer { Name = "Head", MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", AttributesPageLayout.SwitchGap);
        left.AddChild(head);
        var switcher = Row(head, "Switch");
        _previous = Button(switcher, "Previous", AttributesPage.PreviousKey, 3);
        _previous.Pressed += () => Switch(-1);
        _next = Button(switcher, "Next", AttributesPage.NextKey, 3);
        _next.Pressed += () => Switch(1);

        var summary = new VBoxContainer { Name = "Summary", MouseFilter = MouseFilterEnum.Ignore };
        summary.AddThemeConstantOverride("separation", 0);
        head.AddChild(summary);
        _title = Text(summary, "Title");
        (_experience, _experienceFill) = ExperienceBar(summary, art);
        (_experienceTip, _experienceTipText) = ExperienceTipBox(_experience);
        _experience.MouseEntered += ArmExperienceTip;
        _experience.MouseExited += HideExperienceTip;
        _points = Text(summary, "Points");

        var attributes = new VBoxContainer { Name = "Attributes", MouseFilter = MouseFilterEnum.Ignore };
        attributes.AddThemeConstantOverride("separation", 0);
        left.AddChild(attributes);
        _attributes = new Label[Kinds.Length];
        _adds = new Button[Kinds.Length];
        for (var i = 0; i < Kinds.Length; i++)
        {
            var row = Row(attributes, Kinds[i].ToString());
            var label = Text(row, "Value");
            label.CustomMinimumSize = new Vector2(AttributesPageLayout.AttributeLabelWidth, 0);
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            _attributes[i] = label;
            var kind = Kinds[i];
            _adds[i] = Button(row, "Add", AttributesPage.AddKey, 1);
            _adds[i].Pressed += () => Add(kind);
        }

        var actions = Row(left, "Actions");
        _reset = Button(actions, "Reset", AttributesPage.ResetKey, 2);
        _reset.Pressed += Reset;
        _confirm = Button(actions, "Confirm", AttributesPage.ConfirmKey, 4);
        _confirm.Pressed += AskConfirm;

        // 右边：面板上的数，放不下按整行滚。
        _panel = new LineScrollText(
            art,
            AttributesPageLayout.PanelTextWidth,
            AttributesPageLayout.PanelLines,
            PixelTheme.ToColor(HudPalette.PaperInk),
            PixelTheme.ToColor(HudPalette.PaperEmphasis))
        {
            Name = "Panel",
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        AddChild(_panel);

        // 计时器不是控件，左右排的时候不占位置。
        _experienceTipDelay = new Godot.Timer { Name = "ExperienceTipDelay", OneShot = true, WaitTime = TipDelaySeconds() };
        _experienceTipDelay.Timeout += ShowExperienceTip;
        AddChild(_experienceTipDelay);
    }

    /// <summary>照世界的当前值重画，还没确认的不要了，经验条上的小窗收起：游戏菜单每次切到这一页时调。</summary>
    public void Refresh()
    {
        _person = Math.Clamp(_person, 0, _source.People.Count - 1);
        _draft.Clear();
        HideExperienceTip();
        Redraw();
    }

    /// <summary>照现在这个人、他练到的那一份与还没确认的那几点重画；按钮灰不灰一起重算。</summary>
    private void Redraw()
    {
        var who = _source.People[_person];
        var config = _source.Combat.Config.Growth;
        var growth = _source.World().Growth.Of(who);
        var now = growth.AttributesOn(who);
        var canAllocate = AttributesPage.CanAllocateIn(_source.Context());

        _previous.Disabled = _source.People.Count < 2;
        _next.Disabled = _source.People.Count < 2;
        _title.Text = AttributesPage.TitleLine(who, growth, _text);
        var length = HudLayout.GaugeFillLength(AttributesPage.ExperienceRatio(growth, config), AttributesPageLayout.ExperienceBarWidth);
        _experienceFill.OffsetRight = HudLayout.GaugeChannelInsetX + length;
        _experienceFill.Visible = length > 0;
        _experienceTipText.Text = AttributesPage.ExperienceTip(growth, config, _text);
        if (_experienceTip.Visible)
        {
            _experienceTip.ResetSize();     // 小窗开着时用键盘换了人：字变了，框跟着变
        }

        _points.Text = AttributesPage.PointsLine(growth, _text);
        for (var i = 0; i < Kinds.Length; i++)
        {
            _attributes[i].Text = AttributesPage.AttributeLine(Kinds[i], now, _draft, _text);
            _adds[i].Disabled = !canAllocate || _draft.RefusalToAdd(Kinds[i], growth, who, config) is not null;
        }

        _reset.Disabled = _draft.IsEmpty;
        _confirm.Disabled = !canAllocate || _draft.IsEmpty;

        // 加了一点就重写右边：滚到哪照旧，不跳回最上面。
        var top = _panel.Top;
        _panel.ShowParagraphs([AttributesPage.PanelLines(who, AttributesPage.Preview(now, _draft), _source.Combat, _text)]);
        _panel.ScrollTo(top);
    }

    /// <summary>换人：前后绕一圈，还没确认的不要了。</summary>
    private void Switch(int step)
    {
        var count = _source.People.Count;
        _person = (((_person + step) % count) + count) % count;
        _draft.Clear();
        Redraw();
    }

    /// <summary>往这一项加一点，只记在这一页上。加不了时那个按钮是灰的，按不到这里；这里再核一次，加不了就什么都不动。</summary>
    private void Add(AttributeKind kind)
    {
        var who = _source.People[_person];
        if (!AttributesPage.CanAllocateIn(_source.Context())
            || !_draft.TryAdd(kind, _source.World().Growth.Of(who), who, _source.Combat.Config.Growth))
        {
            return;
        }

        Redraw();
    }

    /// <summary>加的都不要了。</summary>
    private void Reset()
    {
        _draft.Clear();
        Redraw();
    }

    /// <summary>点了确认加点：先问一句，点了加点才分进去。</summary>
    private void AskConfirm()
    {
        if (_draft.IsEmpty || !AttributesPage.CanAllocateIn(_source.Context()))
        {
            return;
        }

        var who = _source.People[_person];
        Ask().Ask(AttributesPage.AskLine(who, _draft, _text), _text[AttributesPage.AskYesKey], _text[AttributesPage.AskNoKey], Commit);
    }

    /// <summary>分进去：一次全分，屏上一行字说加了什么。那一问开着时世界停着，点数不会在问之后变。</summary>
    private void Commit()
    {
        var who = _source.People[_person];
        var line = AttributesPage.AllocatedLine(who, _draft, _text);
        var growth = _source.World().Growth;
        growth.Allocate(who, _draft.Parts, _source.Combat.Config.Growth);
        _source.Notify(line);
        var after = growth.Of(who);
        GD.Print("[加点] ", who.Id, "：", line, "；现在 ", string.Join("、", Kinds.Select(k => $"{k} {after.AttributesOn(who).Of(k)}")),
                 "，还剩 ", after.UnspentAttributePoints, " 点");
        _draft.Clear();
        Redraw();
    }

    /// <summary>确认之前那一问：第一次要确认时才搭、才登记，理由与债务页那一问相同（界面根可能还没就绪）。</summary>
    private ConfirmDialog Ask()
    {
        if (_ask is null)
        {
            _ask = new ConfirmDialog(AskSurface, _ui, _theme);
            _ui.Register(AskSurface, _ask);
            _ask.Closed += OnAskClosed;
        }

        return _ask;
    }

    /// <summary>那一问关上了：焦点回到确认加点；它灰了（加进去了）就给第一个还亮着的加点按钮，都灰了给下一个人那个按钮。</summary>
    private void OnAskClosed()
    {
        var hide = _ask!.ClosedByPointer;
        Callable.From(() =>
        {
            if (!IsVisibleInTree())
            {
                return;
            }

            var target = !_confirm.Disabled ? _confirm : _adds.FirstOrDefault(b => !b.Disabled) ?? _next;
            target.GrabFocus(hideFocus: hide);
        }).CallDeferred();
    }

    /// <summary>鼠标停到经验条上：计时，停满了再弹（<see cref="ShowExperienceTip"/>）。</summary>
    private void ArmExperienceTip()
    {
        _experienceTip.Visible = false;
        _experienceTipDelay.Start();
    }

    /// <summary>鼠标离开经验条，或者这一页又露面了：小窗收起，计时作废。</summary>
    private void HideExperienceTip()
    {
        _experienceTipDelay.Stop();
        _experienceTip.Visible = false;
    }

    /// <summary>停满了：小窗贴着经验条的下面，左边与它对齐。字在 <see cref="Redraw"/> 里写好了。</summary>
    private void ShowExperienceTip()
    {
        if (!_experience.IsVisibleInTree())
        {
            return;
        }

        _experienceTip.Visible = true;
        _experienceTip.ResetSize();
        _experienceTip.Position = new Vector2(0, _experience.Size.Y + UIMetrics.ItemGap);
    }

    /// <summary>停多久才弹：读项目设置里提示框那一项（<c>gui/timers/tooltip_delay_sec</c>），与游戏菜单的页签一样长。</summary>
    private static double TipDelaySeconds() =>
        ProjectSettings.GetSetting("gui/timers/tooltip_delay_sec").AsDouble();

    /// <summary>
    /// 经验条：作者画的 16 高那一档，槽 <c>hud/gauge_track</c> 横着拉开，填充 <c>hud/gauge_fill_xp</c> 摆在槽里那一片上，
    /// 从左往右露出，不染色。槽里那一片在不在那里，搭的时候认一遍（<see cref="HudPlace.RequireChannel"/>）。条接鼠标，好弹小窗。
    /// </summary>
    private static (Control Bar, TextureRect Fill) ExperienceBar(Container parent, UIArt art)
    {
        var bar = new Control
        {
            Name = "Experience",
            CustomMinimumSize = new Vector2(AttributesPageLayout.ExperienceBarWidth, AttributesPageLayout.ExperienceBarHeight),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Stop,
        };
        parent.AddChild(bar);

        // 槽中段每一列都一样，拉伸与平铺画出来一样。
        var track = HudPlace.Stretch(art.HudGaugeTrack, "hud/gauge_track", NinePatchRect.AxisStretchMode.Stretch);
        track.Name = "Track";
        track.SetAnchorsPreset(LayoutPreset.FullRect);
        bar.AddChild(track);
        HudPlace.RequireChannel(track.Texture, "hud/gauge_track");

        // 填充每一列一样，拉多长都是那几道色带；长度在 Redraw 里给。
        var fill = new TextureRect
        {
            Name = "Fill",
            Texture = HudPlace.Piece(art.HudGaugeFillXp, "hud/gauge_fill_xp"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            OffsetLeft = HudLayout.GaugeChannelInsetX,
            OffsetTop = HudLayout.GaugeChannelInsetY,
            OffsetRight = HudLayout.GaugeChannelInsetX,
            OffsetBottom = HudLayout.GaugeChannelInsetY + HudLayout.LargeGaugeFillHeight,
            Visible = false,
        };
        bar.AddChild(fill);
        return (bar, fill);
    }

    /// <summary>经验条上弹的小窗：深色小弹层，一行字，与游戏菜单页签名字那个小窗一个样子。它不接鼠标。</summary>
    /// <remarks>
    /// 这一页的根是左右排的容器，小窗加在根下面会被排成第三栏；所以挂在经验条下面，抬高一层（<see cref="CanvasItem.ZIndex"/>），
    /// 画在下面那几行上面。
    /// </remarks>
    private static (PanelContainer Tip, Label Text) ExperienceTipBox(Control bar)
    {
        var tip = new PanelContainer
        {
            Name = "Tip",
            ThemeTypeVariation = PixelTheme.GameMenuTabName,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 1,
        };
        var text = new Label { Name = "Text", ThemeTypeVariation = PixelTheme.PopupLabel, MouseFilter = MouseFilterEnum.Ignore };
        tip.AddChild(text);
        bar.AddChild(tip);
        return (tip, text);
    }

    /// <summary>一排按钮或一项属性：左右排，组里那一档间距。</summary>
    private static HBoxContainer Row(Container parent, string name)
    {
        var row = new HBoxContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", AttributesPageLayout.ButtonGap);
        parent.AddChild(row);
        return row;
    }

    /// <summary>一个按钮：照写的字有几个定宽。</summary>
    private Button Button(Container parent, string name, string key, int chars)
    {
        var button = new Button
        {
            Name = name,
            Text = _text[key],
            FocusMode = FocusModeEnum.All,
            CustomMinimumSize = new Vector2(AttributesPageLayout.ButtonWidthFor(chars), AttributesPageLayout.ButtonHeight),
        };
        CursorSkin.ApplyButtonShape(button);
        parent.AddChild(button);
        return button;
    }

    private static Label Text(Container parent, string name)
    {
        var label = new Label { Name = name, ThemeTypeVariation = PixelTheme.PaperLabel, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(label);
        return label;
    }
}
