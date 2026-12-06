using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 下拉框按下去之后列出来的那几样：一样一行，排在那个按钮正下方、与它一样宽。挑一样就收起；按返回或点在外面也收起，什么都不换。
/// </summary>
/// <remarks>
/// 由下拉框搭、登记到界面根上（<see cref="UIRoot.Register"/>），挂在弹窗那一层、经导航栈开关，与确认窗同一个做法：
/// 返回键由界面根收。它铺满一屏、吃掉鼠标，开着时点不到下面那一页；点在那一小块外面，左键右键按下去都收起
/// （与技能说明框同一个做法），那一下不落到下面去。
///
/// 焦点关在那几行之间：上下照先后走、走到头绕回来，左右不动。鼠标指到一行上焦点就挪过去，指着与停着是同一个样子。
/// 开的那一下焦点落在现在那一样上；收起之后焦点回到按钮上。是鼠标点开的、鼠标挑的，那一下的焦点都不画
/// （<see cref="Control.HasFocus(bool)"/>：引擎对鼠标点出来的焦点也是这样），按方向键才亮。
///
/// 挑了才交出去：先收起、再调挑了那一下。排法在 <see cref="DropdownLayout"/>，框与行的样子在像素主题里。
/// </remarks>
public sealed partial class ChoiceDropdownList : Control
{
    private readonly UIRoot _ui;
    private readonly PanelContainer _box;
    private readonly VBoxContainer _rows;
    private Action<int>? _onChosen;
    private Control? _owner;
    private bool _byPointer;

    /// <param name="surface">它是哪一个界面：挂在弹窗那一层。</param>
    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="art">素材资源：框从这里取。</param>
    /// <param name="theme">像素主题，与它压着的那一页同一份。</param>
    public ChoiceDropdownList(UISurface surface, UIRoot ui, UIArt art, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Layer != UILayer.Dialog)
        {
            throw new ArgumentException($"下拉框的列表挂在弹窗那一层，「{surface.Id}」却在 {surface.Layer}", nameof(surface));
        }

        ArgumentNullException.ThrowIfNull(art);
        Surface = surface;
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = $"Dropdown_{surface.Id.Replace('.', '_')}";     // 节点名里不许有点
        MouseFilter = MouseFilterEnum.Stop;

        // 框挡鼠标：点在框里的落不到外面那一层，所以不会被当成点在外面。
        _box = new PanelContainer { Name = "Box", MouseFilter = MouseFilterEnum.Stop };
        _box.AddThemeStyleboxOverride(
            "panel", PixelTheme.Box(art.KitFrameThinDark, DropdownLayout.ListPadding, DropdownLayout.ListPadding));
        AddChild(_box);

        _rows = new VBoxContainer { Name = "Rows", MouseFilter = MouseFilterEnum.Ignore };
        _rows.AddThemeConstantOverride("separation", 0);
        _box.AddChild(_rows);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>它是哪一个界面。</summary>
    public UISurface Surface { get; }

    /// <summary>
    /// 在 <paramref name="owner"/> 正下方列出这几样，经导航栈打开，焦点落在现在那一样上。挑了一样才调
    /// <paramref name="onChosen"/>，给的是第几样（从 0 数），而且只调一次；挑的是现在那一样也调。
    /// </summary>
    /// <param name="owner">那个下拉框按钮：列表排在它下面、与它一样宽，收起之后焦点回到它上面。</param>
    /// <param name="options">一样一行，照给的先后排。</param>
    /// <param name="current">现在是第几样。</param>
    /// <param name="showFocus">开的那一下画不画焦点：键盘与手柄打开的画，鼠标点开的不画。</param>
    /// <param name="onChosen">挑了一样。</param>
    public void Open(Control owner, IReadOnlyList<string> options, int current, bool showFocus, Action<int> onChosen)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            throw new ArgumentException("一样都没有，挑不了", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(current);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(current, options.Count);
        _onChosen = onChosen ?? throw new ArgumentNullException(nameof(onChosen));
        _byPointer = false;

        foreach (var old in _rows.GetChildren())
        {
            _rows.RemoveChild(old);
            old.QueueFree();
        }

        var rows = new List<Button>();
        for (var i = 0; i < options.Count; i++)
        {
            var index = i;
            var row = new Button
            {
                Name = $"Option{i}",
                Text = options[i],
                ThemeTypeVariation = i == current ? PixelTheme.ListRowCurrent : PixelTheme.ListRow,
                Alignment = HorizontalAlignment.Left,
                FocusMode = FocusModeEnum.All,
                CustomMinimumSize = new Vector2(0, DropdownLayout.RowHeight),
            };
            CursorSkin.ApplyButtonShape(row);
            row.MouseEntered += () => row.GrabFocus();
            row.Pressed += () => Choose(index, row);
            _rows.AddChild(row);
            rows.Add(row);
        }

        KeepFocusIn(rows);

        // 按钮与这一层都在屏幕空间里、没有缩放与偏移，按钮在它那一层的位置就是在这一层的位置。
        var below = owner.GetGlobalRect();
        _box.CustomMinimumSize = new Vector2(below.Size.X, 0);
        _box.Position = new Vector2(below.Position.X, below.End.Y + DropdownLayout.ListGap);
        _box.Size = Vector2.Zero;
        _ui.Open(Surface);

        // 推迟到这一帧末尾：列表刚由导航栈显出来，这一刻排版还没跟上，抢焦点也可能被当成看不见（与确认窗同一个做法）。
        var focus = rows[current];
        Callable.From(() => focus.GrabFocus(hideFocus: !showFocus)).CallDeferred();
    }

    /// <summary>点在那一小块外面：左键右键按下去都收起、什么都不换。滚轮不算点。</summary>
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
        {
            AcceptEvent();
            _byPointer = true;
            _ui.Close(Surface);
        }
    }

    /// <summary>挑了一样：那一行的焦点没画出来，就是鼠标点的（鼠标点出来的焦点引擎不画）。</summary>
    private void Choose(int index, Button row)
    {
        var onChosen = _onChosen;
        _byPointer = !row.HasFocus(ignoreHiddenFocus: true);
        _ui.Close(Surface);
        onChosen?.Invoke(index);
    }

    /// <summary>收起了，不管是挑了一样、点了外面还是按了返回：焦点回到按钮上，鼠标收起的不画。</summary>
    /// <remarks>推迟到这一帧末尾：列表刚藏起来，焦点这一刻还在它的某一行上，引擎随后才放掉。</remarks>
    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree())
        {
            return;
        }

        _onChosen = null;
        var owner = _owner;
        var hide = _byPointer;
        _owner = null;
        if (owner is null)
        {
            return;
        }

        Callable.From(() =>
        {
            if (owner.IsVisibleInTree())
            {
                owner.GrabFocus(hideFocus: hide);
            }
        }).CallDeferred();
    }

    /// <summary>上下与前后照先后连成一圈、左右指着自己：焦点在这几行之间走，走不到下面那一页去。</summary>
    private static void KeepFocusIn(IReadOnlyList<Button> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var previous = row.GetPathTo(rows[(i + rows.Count - 1) % rows.Count]);
            var next = row.GetPathTo(rows[(i + 1) % rows.Count]);
            var self = new NodePath(".");
            row.FocusNeighborTop = previous;
            row.FocusNeighborBottom = next;
            row.FocusPrevious = previous;
            row.FocusNext = next;
            row.FocusNeighborLeft = self;
            row.FocusNeighborRight = self;
        }
    }
}
