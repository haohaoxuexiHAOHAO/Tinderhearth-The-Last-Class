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
}
