namespace Tinderhearth.Rules.UI;

/// <summary>
/// 按键提示的短记号：按物理位给，调用方拿绑定表里那一条的符号来问，不另抄一份键位。
/// </summary>
/// <remarks>
/// 必须从 <see cref="InputBindings"/> 那一条的符号来问。提示与实际绑定是两份数据的话，改了键位忘改提示不会
/// 报错，只会让屏幕上一直教玩家按错的键，而这种错玩家会当成自己记错了。
///
/// 这里是记号不是文案，所以不进文本表：方位字是键位符号，不是要翻译的句子。手柄的面键图标与按键提示跟设计仓
/// 台账 UI-54 走，在那之前用方位字顶。
///
/// 手柄面键刻意用方位字而不是 A／B／X／Y：任天堂手柄的 A 与 B 位置与 Xbox 相反，按字母写迟早在
/// 某个手柄上教错，引擎自己也用布局中立的叫法（见 <see cref="InputSymbol"/>）。
/// </remarks>
public static class InputHints
{
    /// <summary>一个物理位的短记号。</summary>
    public static string LabelOf(InputSymbol symbol) => symbol switch
    {
        // 用跟前的东西那个键：走到门、委托板、床跟前时按键提示上写它（InteractPrompt）。
        InputSymbol.KeyF => "F",

        // 对一格地做事那个键：点一下没开荒、没锄的格时，即时提示那一行写按住它（BaseNotices.ForHold）。
        // 按键提示不画它，理由见 KeyboardKeyOf。
        InputSymbol.MouseLeft => "左键",

        // 数字键：随身栏与技能栏每一格左上角写它那一个（SlotKeyLabel）。
        InputSymbol.Digit1 => "1",
        InputSymbol.Digit2 => "2",
        InputSymbol.Digit3 => "3",
        InputSymbol.Digit4 => "4",
        InputSymbol.Digit5 => "5",
        InputSymbol.Digit6 => "6",
        InputSymbol.Digit7 => "7",
        InputSymbol.Digit8 => "8",
        InputSymbol.Digit9 => "9",

        // 面键取方位，不取字母 —— 见类注释。
        InputSymbol.PadFaceBottom => "下",
        InputSymbol.PadFaceRight => "右",
        InputSymbol.PadFaceLeft => "左",
        InputSymbol.PadFaceTop => "上",

        // 其余位现在没有一处要显示它们。抛而不是返回空串 —— 静默返回空会让
        // 「忘了写记号」和「这个位故意不显示」长得一模一样。
        _ => throw new ArgumentOutOfRangeException(nameof(symbol),
            $"这个物理位还没有短记号：{symbol}（要显示它就在 InputHints 里补一条）"),
    };

    /// <summary>一个动作在键鼠上绑的第一个键盘键，鼠标键跳过：按键提示上画的就是它。</summary>
    /// <remarks>
    /// 鼠标键不画进提示：鼠标点的就是指着的那一处，用不着提示告诉玩家点哪里。键盘键一个都没绑的动作当场抛 ——
    /// 那样提示上没键可画，而那该在绑定表里写明，不该在屏上悄悄少一个键。
    /// </remarks>
    public static InputSymbol KeyboardKeyOf(string action) =>
        InputBindings.For(action, InputDeviceKind.KeyboardMouse)
            .Select(b => (InputSymbol?)b.Symbol)
            .FirstOrDefault(s => !IsMouseButton(s!.Value))
        ?? throw new InvalidOperationException($"动作「{action}」在键鼠上没绑键盘键，按键提示上没键可画");

    /// <summary>这一位是不是鼠标键。</summary>
    public static bool IsMouseButton(InputSymbol symbol) =>
        symbol is InputSymbol.MouseLeft or InputSymbol.MouseRight or InputSymbol.MouseMiddle;

    /// <summary>
    /// 随身栏或技能栏第 <paramref name="index"/> 格（从 0 数）左上角写的那个键：那一格的动作在键鼠上绑的键（<see cref="KeyboardKeyOf"/>）。
    /// 那一栏的格比动作多（技能多到要翻页的那几格）是 <c>null</c>，不写。
    /// </summary>
    /// <param name="slotActions">那一栏每一格的动作：<see cref="InputActions.CarrySlots"/> 或 <see cref="InputActions.SkillSlots"/>。</param>
    /// <param name="index">第几格，从 0 数。</param>
    public static string? SlotKeyLabel(IReadOnlyList<string> slotActions, int index)
    {
        ArgumentNullException.ThrowIfNull(slotActions);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return index < slotActions.Count ? LabelOf(KeyboardKeyOf(slotActions[index])) : null;
    }

    /// <summary>格子左上角写不写键：键鼠写；手柄不写，手柄上那几格没有对应的键。</summary>
    public static bool ShowsSlotKeys(InputDeviceKind device) => device == InputDeviceKind.KeyboardMouse;
}
