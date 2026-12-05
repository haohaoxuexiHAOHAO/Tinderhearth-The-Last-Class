using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 一道列几样、挑一样的弹窗：上面一句问话，下面一样一个按钮、现在那一样打着勾，最下面一个不换的按钮。
/// 压在面板上，经导航栈开关，按返回等于不换。
/// </summary>
/// <remarks>
/// 由代码搭、登记到界面根上（<see cref="UIRoot.Register"/>），不由作者摆，与确认窗同一个做法：排版从排版单位与主题来，
/// 勾选框是作者画的那两张。
///
/// 它铺满一屏、吃掉鼠标，开着时点不到下面那一页。焦点关在这几个按钮之间：上下照先后走、走到头绕回来，左右不动，
/// 走不到下面那一页去。开的那一下焦点落在现在那一样上，确认键按下去等于不换。
///
/// 挑了才交出去：先关窗、再调挑了那一下。几样排成一列、不滚：现在列的是几个兵器攻击技能，一屏放得下；
/// 多到放不下时要换成能滚的。
/// </remarks>
public sealed partial class ChoiceDialog : Control
{
    private readonly UIRoot _ui;
    private readonly UIArt _art;
    private readonly Label _question;
    private readonly VBoxContainer _options;
    private readonly Button _keep;
    private Action<int>? _onChosen;

    /// <param name="surface">它是哪一个界面：挂在弹窗那一层。</param>
    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="art">素材资源：勾选框从这里取。</param>
    /// <param name="theme">像素主题，与它压着的那一页同一份。</param>
    public ChoiceDialog(UISurface surface, UIRoot ui, UIArt art, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Layer != UILayer.Dialog)
        {
            throw new ArgumentException($"挑一样的弹窗挂在弹窗那一层，「{surface.Id}」却在 {surface.Layer}", nameof(surface));
        }

        Surface = surface;
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _art = art ?? throw new ArgumentNullException(nameof(art));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = $"Choice_{surface.Id.Replace('.', '_')}";     // 节点名里不许有点
        MouseFilter = MouseFilterEnum.Stop;

        var center = new CenterContainer { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var box = new PanelContainer
        {
            Name = "Box",
            ThemeTypeVariation = PixelTheme.DialogFrame,
            CustomMinimumSize = new Vector2(BagPageLayout.ConfirmWidth, 0),
        };
        center.AddChild(box);

        var column = new VBoxContainer { Name = "Column" };
        column.AddThemeConstantOverride("separation", UIMetrics.Grid);
        box.AddChild(column);

        _question = new Label
        {
            Name = "Question",
            ThemeTypeVariation = PixelTheme.PaperLabel,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        column.AddChild(_question);

        _options = new VBoxContainer { Name = "Options" };
        _options.AddThemeConstantOverride("separation", UIMetrics.ItemGap);
        column.AddChild(_options);

        var buttons = new HBoxContainer { Name = "Buttons", Alignment = BoxContainer.AlignmentMode.End };
        column.AddChild(buttons);
        _keep = new Button { Name = "Keep", FocusMode = FocusModeEnum.All };
        CursorSkin.ApplyButtonShape(_keep);
        _keep.Pressed += () => _ui.Close(Surface);
        buttons.AddChild(_keep);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>它是哪一个界面。</summary>
    public UISurface Surface { get; }

    /// <summary>关上了，不管是挑了一样、点了不换还是按了返回。打开它的那一方在这里把焦点放回去。</summary>
    public event Action? Closed;

    /// <summary>
    /// 问一句：照给的几样重搭按钮，经导航栈打开，焦点落在现在那一样上。挑了一样才调 <paramref name="onChosen"/>，
    /// 给的是第几样（从 0 数），而且只调一次；挑的是现在那一样也调。
    /// </summary>
    /// <param name="question">上面那一句。</param>
    /// <param name="options">一样一个按钮上写的字，照给的先后排。</param>
    /// <param name="current">现在是第几样：它打着勾，开的那一下焦点在它上面。</param>
    /// <param name="keep">不换那个按钮上写的字。</param>
    /// <param name="onChosen">挑了一样。</param>
    public void Ask(string question, IReadOnlyList<string> options, int current, string keep, Action<int> onChosen)
    {
        _question.Text = question ?? throw new ArgumentNullException(nameof(question));
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            throw new ArgumentException("一样都没有，挑不了", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(current);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(current, options.Count);
        _keep.Text = keep ?? throw new ArgumentNullException(nameof(keep));
        _onChosen = onChosen ?? throw new ArgumentNullException(nameof(onChosen));

        foreach (var old in _options.GetChildren())
        {
            _options.RemoveChild(old);
            old.QueueFree();
        }

        var on = HudPlace.Piece(_art.KitCheckOn, "kit/check_on");
        var off = HudPlace.Piece(_art.KitCheckOff, "kit/check_off");
        var ring = new List<Button>();
        for (var i = 0; i < options.Count; i++)
        {
            var index = i;
            var option = new Button
            {
                Name = $"Option{i}",
                Text = options[i],
                Icon = i == current ? on : off,
                Alignment = HorizontalAlignment.Left,
                FocusMode = FocusModeEnum.All,
            };
            CursorSkin.ApplyButtonShape(option);
            option.Pressed += () => Choose(index);
            _options.AddChild(option);
            ring.Add(option);
        }

        ring.Add(_keep);
        KeepFocusIn(ring);
        _ui.Open(Surface);

        // 推迟到这一帧末尾：窗刚由导航栈显出来，这一刻排版还没跟上，抢焦点也可能被当成看不见（与确认窗同一个做法）。
        var focus = ring[current];
        Callable.From(() => focus.GrabFocus()).CallDeferred();
    }

    private void Choose(int index)
    {
        var onChosen = _onChosen;
        _ui.Close(Surface);
        onChosen?.Invoke(index);
    }

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree())
        {
            return;
        }

        _onChosen = null;
        Closed?.Invoke();
    }

    /// <summary>上下与前后照先后连成一圈、左右指着自己：焦点在这几个按钮之间走，走不到下面那一页去。</summary>
    private static void KeepFocusIn(IReadOnlyList<Button> ring)
    {
        for (var i = 0; i < ring.Count; i++)
        {
            var button = ring[i];
            var previous = button.GetPathTo(ring[(i + ring.Count - 1) % ring.Count]);
            var next = button.GetPathTo(ring[(i + 1) % ring.Count]);
            var self = new NodePath(".");
            button.FocusNeighborTop = previous;
            button.FocusNeighborBottom = next;
            button.FocusPrevious = previous;
            button.FocusNext = next;
            button.FocusNeighborLeft = self;
            button.FocusNeighborRight = self;
        }
    }
}
