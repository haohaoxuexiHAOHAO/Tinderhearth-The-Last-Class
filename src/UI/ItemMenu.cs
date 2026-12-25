using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>小菜单里的一项：写什么、点不点得了。</summary>
/// <param name="Text">按钮上的字。</param>
/// <param name="Enabled">点不点得了：点不了的那一项暗着，焦点也停得上去，按下去不算。</param>
public sealed record ItemMenuEntry(string Text, bool Enabled);

/// <summary>
/// 右键网格里一样东西弹出的小菜单：一圈外框里一项一个按钮，从上往下排，贴着点的那一格右边弹出来。
/// 压在面板上，经导航栈开关，按返回或点菜单外面就关上。
/// </summary>
/// <remarks>
/// 由代码搭、登记到界面根上（<see cref="UIRoot.Register"/>），不由作者摆，与挑一样的弹窗同一个做法：外框与每一项四态是作者画的
/// 主菜单那几件，排法在 <see cref="ItemMenuLayout"/>。它铺满一屏、吃掉鼠标，点到菜单外面就关上，那一下不再落到下面那一页。
/// 焦点关在这几项之间：上下照先后走、走到头绕回来。开的那一下焦点落在第一项上，是鼠标右键开的就不画出来，
/// 与鼠标点出来的焦点同一个做法。点了一项才交出去：先关菜单、再调点了那一下。
/// </remarks>
public sealed partial class ItemMenu : Control
{
    private readonly UIRoot _ui;
    private readonly PanelContainer _box;
    private readonly VBoxContainer _items;
    private Action<int>? _onChosen;

    /// <param name="surface">它是哪一个界面：挂在弹窗那一层。</param>
    /// <param name="ui">界面根：开关经它的导航栈。</param>
    /// <param name="theme">像素主题，与它压着的那一页同一份。</param>
    public ItemMenu(UISurface surface, UIRoot ui, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Layer != UILayer.Dialog)
        {
            throw new ArgumentException($"右键弹出的小菜单挂在弹窗那一层，「{surface.Id}」却在 {surface.Layer}", nameof(surface));
        }

        Surface = surface;
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
        Name = $"Menu_{surface.Id.Replace('.', '_')}";     // 节点名里不许有点
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsPreset(LayoutPreset.FullRect);

        _box = new PanelContainer { Name = "Box", ThemeTypeVariation = PixelTheme.MenuFrame };
        AddChild(_box);
        _items = new VBoxContainer { Name = "Items" };
        _items.AddThemeConstantOverride("separation", ItemMenuLayout.ItemGap);
        _box.AddChild(_items);

        VisibilityChanged += OnVisibilityChanged;
    }

    /// <summary>它是哪一个界面。</summary>
    public UISurface Surface { get; }

    /// <summary>关上了，不管是点了一项、按了返回还是点了外面。打开它的那一方在这里把焦点放回去。</summary>
    public event Action? Closed;

    /// <summary>这一回是不是鼠标关上的（点了一项，或者点了菜单外面）：是的话回去的焦点不画，与鼠标点出来的焦点同一个做法。</summary>
    public bool ClosedByPointer { get; private set; }

    /// <summary>
    /// 弹出来：照给的几项重搭按钮，贴着 <paramref name="cell"/> 右边摆、出屏就往里挪，经导航栈打开。点了一项才调
    /// <paramref name="onChosen"/>，给的是第几项（从 0 数），只调一次；点不了的那一项按下去不算。
    /// </summary>
    /// <param name="cell">点的那一格在屏幕上的那一块。</param>
    /// <param name="entries">一项一个按钮，照给的先后排，至少一项。</param>
    /// <param name="byPointer">是鼠标右键开的：开的那一下焦点不画。</param>
    /// <param name="onChosen">点了一项。</param>
    public void Show(Rect2 cell, IReadOnlyList<ItemMenuEntry> entries, bool byPointer, Action<int> onChosen)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            throw new ArgumentException("一项都没有，弹不出来", nameof(entries));
        }

        _onChosen = onChosen ?? throw new ArgumentNullException(nameof(onChosen));
        ClosedByPointer = false;
        foreach (var old in _items.GetChildren())
        {
            _items.RemoveChild(old);
            old.QueueFree();
        }

        var ring = new List<Button>();
        for (var i = 0; i < entries.Count; i++)
        {
            var index = i;
            var item = new Button
            {
                Name = $"Item{i}",
                Text = entries[i].Text,
                ThemeTypeVariation = PixelTheme.MenuItem,
                Disabled = !entries[i].Enabled,
                FocusMode = FocusModeEnum.All,
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(ItemMenuLayout.ItemMinWidth, ItemMenuLayout.ItemHeight),
            };
            CursorSkin.ApplyButtonShape(item);
            item.Pressed += () => Choose(index, item);
            _items.AddChild(item);
            ring.Add(item);
        }

        KeepFocusIn(ring);
        _box.Position = new Vector2(cell.End.X + ItemMenuLayout.OffsetFromCell, cell.Position.Y);
        _ui.Open(Surface);

        // 推迟到这一帧末尾：菜单刚由导航栈显出来，这一刻排版还没跟上，量不出多大，抢焦点也可能被当成看不见。
        var first = ring[0];
        Callable.From(() =>
        {
            _box.Size = _box.GetCombinedMinimumSize();
            var room = GetViewportRect().Size - _box.Size;
            _box.Position = new Vector2(Mathf.Clamp(_box.Position.X, 0, Mathf.Max(0, room.X)), Mathf.Clamp(_box.Position.Y, 0, Mathf.Max(0, room.Y)));
            first.GrabFocus(hideFocus: byPointer);
        }).CallDeferred();
    }

    /// <summary>点到菜单外面：关上，这一下不再往下落。</summary>
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle }
            && !_box.GetGlobalRect().HasPoint(GetGlobalMousePosition()))
        {
            AcceptEvent();
            ClosedByPointer = true;
            _ui.Close(Surface);
        }
    }

    /// <summary>点了一项：焦点没画在它上面，就是鼠标点的（与确认窗同一个判法）。</summary>
    private void Choose(int index, Button item)
    {
        var onChosen = _onChosen;
        ClosedByPointer = !item.HasFocus(ignoreHiddenFocus: true);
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

    /// <summary>上下与前后照先后连成一圈、左右指着自己：焦点在这几项之间走，走不到下面那一页去。</summary>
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
