using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 一个下拉框：按钮上写现在挑的那一样、右边一个朝下的迷你记号；按下去，按钮正下方列出能挑的几样，挑一样就收起。
/// </summary>
/// <remarks>
/// 列出来的那一块是 <see cref="ChoiceDropdownList"/>：第一次按下去时才搭、才登记到界面根上，与确认窗同一个理由 ——
/// 搭这个按钮的那一页可能在界面根就绪之前就搭好了，那时弹窗那一层还没建。
///
/// 不用引擎自带的下拉按钮（OptionButton）：它的列表是另一个窗口，返回键不走界面根的导航栈，样子也要另配一整套主题项；
/// 这一个用画好的件拼（按钮、给小弹层的深色细框、列表行那两张），开关与确认窗走同一条路。
///
/// 按钮的宽照最长的那一样定（<see cref="DropdownLayout.ButtonWidth"/>）：挑了哪一样都不变宽窄，同一行后面的按钮不跟着挪。
/// </remarks>
public sealed partial class ChoiceDropdown : Button
{
    private readonly UISurface _surface;
    private readonly UIRoot _ui;
    private readonly UIArt _art;
    private readonly Theme _theme;
    private ChoiceDropdownList? _list;
    private IReadOnlyList<string> _options = [];
    private int _current;

    /// <param name="surface">列出来的那一块是哪一个界面：挂在弹窗那一层。</param>
    /// <param name="ui">界面根：那一块登记在它上面、经它的导航栈开关。</param>
    /// <param name="art">素材资源：朝下的记号与那一块的框从这里取。</param>
    /// <param name="theme">像素主题：那一块不在这个按钮下面，接不到这一页那一份，由这里转交。</param>
    public ChoiceDropdown(UISurface surface, UIRoot ui, UIArt art, Theme theme)
    {
        _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _art = art ?? throw new ArgumentNullException(nameof(art));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        ThemeTypeVariation = PixelTheme.ChoiceButton;
        Icon = HudPlace.Piece(art.KitMiniDown, "kit/mini_down");
        IconAlignment = HorizontalAlignment.Right;
        Alignment = HorizontalAlignment.Left;
        FocusMode = FocusModeEnum.All;
        CursorSkin.ApplyButtonShape(this);
        Pressed += Open;
    }

    /// <summary>挑了一样：第几样（从 0 数），照 <see cref="SetChoices"/> 给的先后；挑的是现在那一样也报。</summary>
    public event Action<int>? Chosen;

    /// <summary>照这几样重写：按钮上写现在那一样，宽照最长的那一样。</summary>
    /// <param name="options">能挑的几样，一样一行，照给的先后列。</param>
    /// <param name="current">现在是第几样（从 0 数）。</param>
    public void SetChoices(IReadOnlyList<string> options, int current)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            throw new ArgumentException($"下拉框「{Name}」一样都没有，挑不了", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(current);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(current, options.Count);
        _options = options;
        _current = current;
        Text = options[current];
        CustomMinimumSize = new Vector2(DropdownLayout.ButtonWidth(options.Max(o => o.Length)), 0);
    }

    /// <summary>
    /// 按下去：列出来。键盘与手柄按下去时焦点是亮着的，列表里那一行也亮；鼠标点下去的焦点引擎不画，列表里也先不画。
    /// </summary>
    private void Open()
    {
        if (_options.Count == 0)
        {
            throw new InvalidOperationException($"下拉框「{Name}」还没给过能挑的几样就被按了 —— 搭它的那一页先调 {nameof(SetChoices)}");
        }

        List().Open(this, _options, _current, HasFocus(ignoreHiddenFocus: true), index => Chosen?.Invoke(index));
    }

    private ChoiceDropdownList List()
    {
        if (_list is null)
        {
            _list = new ChoiceDropdownList(_surface, _ui, _art, _theme);
            _ui.Register(_surface, _list);
        }

        return _list;
    }
}
