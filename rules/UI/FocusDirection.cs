namespace Tinderhearth.Rules.UI;

/// <summary>十字键往哪边挪焦点。引擎内置的四个方向动作落到这四个上，它们绑哪几个键在 <see cref="InputBindings.BuiltinUI"/>。</summary>
public enum FocusDirection
{
    /// <summary>往左。</summary>
    Left,

    /// <summary>往上。</summary>
    Up,

    /// <summary>往右。</summary>
    Right,

    /// <summary>往下。</summary>
    Down,
}
