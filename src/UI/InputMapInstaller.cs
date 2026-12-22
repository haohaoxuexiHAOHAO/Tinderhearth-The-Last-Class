using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 把规则层的默认绑定表灌进引擎的 <c>InputMap</c>。物理位符号翻译成引擎事件只在这一处发生。
/// </summary>
/// <remarks>
/// 默认绑定写在代码里而不是 <c>project.godot</c> 的 <c>[input]</c> 段：两份来源迟早对不上。
///
/// 代价是编辑器里的 Input Map 面板会是空的。不要在那里手加动作：那等于造出第二份绑定来源，
/// 而两份对不上的时候引擎不报错。
///
/// <see cref="ToEvent"/> 写错枚举名编译器会拦住，但它翻译得对不对（摇杆的某个方向到底成了哪根轴）
/// 编译器管不了，所以改完绑定请实机按一遍。
/// </remarks>
public static class InputMapInstaller
{
    /// <summary>
    /// 建立本作的全部动作与默认绑定，再把引擎内置的那几个界面动作换成本作的绑定。已存在的同名动作会被先擦掉再建。
    /// </summary>
    /// <remarks>
    /// 先擦再建而不是「有就跳过」：跳过的话第二次调用会静默留着上一次的绑定，将来做「恢复默认」
    /// 时就得到两套叠在一起的绑定。
    /// </remarks>
    public static void Install()
    {
        foreach (var action in InputActions.All)
        {
            if (InputMap.HasAction(action))
            {
                InputMap.EraseAction(action);
            }

            // 死区用引擎默认值，不在这里再写一个 0.2 出来。
            InputMap.AddAction(action);

            foreach (var binding in InputBindings.Table[action])
            {
                InputMap.ActionAddEvent(action, ToEvent(binding.Symbol));
            }
        }

        InstallBuiltinUIActions();
    }

    /// <summary>
    /// 把引擎内置的那几个界面动作的键整条换掉：先擦掉引擎原有的，再照 <see cref="InputBindings.BuiltinUI"/> 绑。
    /// </summary>
    /// <remarks>
    /// 只擦键、不删动作：界面导航用的就是它们（<see cref="UIRoot"/> 收的返回是 <c>ui_cancel</c>），引擎的控件也按名字找它们，
    /// 死区照引擎原样。为什么要擦：引擎默认给确认绑了回车与空格、给四个方向绑了方向键与左摇杆，留着的话键鼠上那些键也管界面，
    /// 而一样操作只有一个键（理由与实测在 <see cref="InputBindings.BuiltinUI"/>）。
    /// </remarks>
    private static void InstallBuiltinUIActions()
    {
        foreach (var (action, bindings) in InputBindings.BuiltinUI)
        {
            if (!InputMap.HasAction(action))
            {
                throw new InvalidOperationException(
                    $"引擎里没有内置动作 {action}：要换绑定的那个动作不存在，这里宁可抛也不静默跳过");
            }

            InputMap.ActionEraseEvents(action);
            foreach (var binding in bindings)
            {
                InputMap.ActionAddEvent(action, ToEvent(binding.Symbol));
            }
        }
    }

    /// <summary>
    /// 把一个物理位符号翻译成引擎事件。
    /// </summary>
    /// <remarks>
    /// 键盘一律绑物理键位（<c>PhysicalKeycode</c>）而不是字符键位：AZERTY 键盘上 WASD 的物理位置
    /// 是 ZQSD，按字符绑会让那批玩家的移动键散开成四个不相邻的键，而按物理位在任何布局下都是同
    /// 一组键。顺带的好处是将来的改键界面显示的是玩家键盘上实际印着的字。
    ///
    /// 摇杆四向用同一根轴的正负两个方向各一条事件。
    /// </remarks>
    public static InputEvent ToEvent(InputSymbol symbol) => symbol switch
    {
        InputSymbol.KeyW => Key(Godot.Key.W),
        InputSymbol.KeyA => Key(Godot.Key.A),
        InputSymbol.KeyS => Key(Godot.Key.S),
        InputSymbol.KeyD => Key(Godot.Key.D),
        InputSymbol.KeyF => Key(Godot.Key.F),

        // 数字键那一排：随身栏每个格子各一个，讨伐时技能栏一页每格各一个。
        InputSymbol.Digit1 => Key(Godot.Key.Key1),
        InputSymbol.Digit2 => Key(Godot.Key.Key2),
        InputSymbol.Digit3 => Key(Godot.Key.Key3),
        InputSymbol.Digit4 => Key(Godot.Key.Key4),
        InputSymbol.Digit5 => Key(Godot.Key.Key5),
        InputSymbol.Digit6 => Key(Godot.Key.Key6),
        InputSymbol.Digit7 => Key(Godot.Key.Key7),
        InputSymbol.Digit8 => Key(Godot.Key.Key8),
        InputSymbol.Digit9 => Key(Godot.Key.Key9),

        // 直达游戏菜单的三个页签。
        InputSymbol.KeyB => Key(Godot.Key.B),
        InputSymbol.KeyM => Key(Godot.Key.M),
        InputSymbol.KeyC => Key(Godot.Key.C),

        // 技能说明框开着时按住它看式子。
        InputSymbol.KeyShift => Key(Godot.Key.Shift),

        // 讨伐时镜头回到正轮到的那个人。
        InputSymbol.KeySpace => Key(Godot.Key.Space),

        // 返回：引擎内置的 ui_cancel 照它绑。
        InputSymbol.KeyEscape => Key(Godot.Key.Escape),

        // 开发期调试键那几个位：不进输入映射，只给 IsDebugKey 比物理键位。
        InputSymbol.KeyN => Key(Godot.Key.N),
        InputSymbol.KeyG => Key(Godot.Key.G),
        InputSymbol.KeyV => Key(Godot.Key.V),
        InputSymbol.KeyP => Key(Godot.Key.P),
        InputSymbol.KeyPeriod => Key(Godot.Key.Period),

        // 鼠标键走另一种事件类型，所以不经 Key()。鼠标也没有「物理位」这回事：键盘那条讲究是
        // 为了 AZERTY 之类的布局，而左键在任何布局下都是左键。
        InputSymbol.MouseLeft => Mouse(MouseButton.Left),
        InputSymbol.MouseRight => Mouse(MouseButton.Right),
        InputSymbol.MouseMiddle => Mouse(MouseButton.Middle),

        // 面键按引擎那套与手柄品牌无关的编号：0 是下、1 是右、2 是左、3 是上（实测读回的顺序）。
        InputSymbol.PadFaceBottom => Pad(JoyButton.A),
        InputSymbol.PadFaceRight => Pad(JoyButton.B),
        InputSymbol.PadFaceLeft => Pad(JoyButton.X),
        InputSymbol.PadFaceTop => Pad(JoyButton.Y),
        InputSymbol.PadStart => Pad(JoyButton.Start),
        InputSymbol.PadDpadLeft => Pad(JoyButton.DpadLeft),
        InputSymbol.PadDpadRight => Pad(JoyButton.DpadRight),
        InputSymbol.PadDpadUp => Pad(JoyButton.DpadUp),
        InputSymbol.PadDpadDown => Pad(JoyButton.DpadDown),

        InputSymbol.PadStickLeftXMinus => Axis(JoyAxis.LeftX, -1f),
        InputSymbol.PadStickLeftXPlus => Axis(JoyAxis.LeftX, 1f),
        InputSymbol.PadStickLeftYMinus => Axis(JoyAxis.LeftY, -1f),
        InputSymbol.PadStickLeftYPlus => Axis(JoyAxis.LeftY, 1f),

        // 加了新符号却忘了在这里翻译时当场抛，不静默漏一条绑定 —— 漏掉的表现是「这个键没反应」。
        _ => throw new ArgumentOutOfRangeException(
            nameof(symbol), $"没有给这个物理位写翻译：{symbol}"),
    };

    /// <summary>这一下按键是不是那个调试键。比的是物理键位，翻译走 <see cref="ToEvent"/> 这同一处。</summary>
    /// <remarks>
    /// 调试键不进输入映射（理由在 <see cref="DebugKeys"/>），所以按下去要自己比。比物理键位而不比字符，
    /// 与绑定表同一条理由：冲突测试比的是物理位，这里比的也必须是物理位，两边才说的是同一个键。
    /// </remarks>
    public static bool IsDebugKey(InputEventKey key, DebugKey debugKey)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(debugKey);

        return ToEvent(debugKey.Symbol) is InputEventKey expected && key.PhysicalKeycode == expected.PhysicalKeycode;
    }

    private static InputEventKey Key(Key key) => new() { PhysicalKeycode = key };

    private static InputEventMouseButton Mouse(MouseButton button) => new() { ButtonIndex = button };

    private static InputEventJoypadButton Pad(JoyButton button) => new() { ButtonIndex = button };

    private static InputEventJoypadMotion Axis(JoyAxis axis, float value) =>
        new() { Axis = axis, AxisValue = value };
}
