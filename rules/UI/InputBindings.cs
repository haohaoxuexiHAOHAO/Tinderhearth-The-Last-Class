using System.Globalization;

namespace Tinderhearth.Rules.UI;

/// <summary>输入设备族。按族分而不是按具体设备：键盘和鼠标一起用，提示图标也一起换。</summary>
public enum InputDeviceKind
{
    /// <summary>键盘与鼠标。</summary>
    KeyboardMouse,

    /// <summary>手柄。</summary>
    Gamepad,
}

/// <summary>一个可绑定的物理位。规则层不认引擎的枚举值，只认这些名字。</summary>
/// <remarks>
/// 不直接存 Godot 的枚举整数，因为那些数字写错不报错，只表现为「绑到了别的键」。而规则层不许
/// 引用 GodotSharp，抄一份整数进来等于把编译器的帮助换成一串魔法数。用符号之后，翻译成引擎
/// 事件那一步在引擎层做，拼错当场编译失败。
///
/// 面键用引擎自己那套与布局无关的叫法（引擎自报的是 Bottom、Right、Left、Top Action），不用
/// A、B、X、Y。任天堂手柄的 A 和 B 位置与 Xbox 相反，按字母命名迟早绑反。
/// </remarks>
public enum InputSymbol
{
    // ── 键盘。取物理键位，见 InputBindings 的说明 ──
    KeyW, KeyA, KeyS, KeyD,
    KeyF,

    // 数字键那一排，随身栏每格一个：第 N 格是数字键 N，绑定表按名字找它（见 InputBindings.Table）。
    // 随身栏多一格，这里就要多一个数字键，不然载入绑定表时当场抛。
    //
    // 数字键要抬手才够得到，在这里付得起：换随身的那一格是低频动作，抬一次手就够。
    Digit1, Digit2, Digit3, Digit4, Digit5, Digit6,

    // 打开游戏菜单与直达它三个页签的键。这张表就是这几个键的家。
    // 它们接管输入、按下去世界就停，所以放得远一点也付得起：按完不用赶着把手放回去。
    KeyTab, KeyB, KeyM, KeyC,

    // 开发期调试键占的那几个位，登在 DebugKeys 里、不进绑定表。它们占的也是物理位，所以与绑定表用同一套符号，
    // 「同一个物理位不被两个动作抢」那条测试才比得了两边。
    KeyN, KeyG, KeyV, KeyP, KeyPeriod,

    // 鼠标左键：经营侧那些逐格动作用它执行（锄、播、浇、收，将来还有建造摆位）。当前操作格在
    // 键鼠上本来就取指针所在那一格，指针已经在指格子，执行也用鼠标才不用两只手换位。
    MouseLeft,

    // 鼠标右键：点一下建筑的门，进或出它的室内。
    //
    // 它不跟左键挤在一个动作里，因为左键已经是逐格动作的执行位，塞进同一次点击就要回答「这一格
    // 既是门又是一格地时点的是哪个」。于是经营侧两件最常做的事各占一个鼠标键：左键对格子、
    // 右键对门，两只手一次都不用换位。
    MouseRight,

    // ── 手柄按钮 ──
    // 左面键与上面键现在没有绑定：按键记号那张表（InputHints）按位置给四个面键各一个记号，
    // 手柄的面键分工随设计仓台账 UI-54 接上。
    PadFaceBottom, PadFaceRight, PadFaceLeft, PadFaceTop,
    PadShoulderRight,

    // Start：打开游戏菜单。手柄上开游戏菜单只有这一个新绑定，三个直达页签的键在手柄上没有对应，见豁免登记。
    PadStart,

    // D-pad 左右：挪随身栏的选中位。
    //
    // 这一对和一条还没落地的预定重叠：D-pad 原本留给队友的三条指令（集火、撤退、待命）。那三条
    // 现在一个动作名都没有、一条绑定都没有，所以今天不冲突；但它们落地时，四个方向装不下「三条
    // 指令加两个挪位」，必须有人让一步。那一天不会静默过去，绑定表有一条测试钉着「同一个物理位
    // 不被两个动作抢」。
    //
    // 上下两向不加符号：随身栏只要两个方向，加了就是留两个看起来可绑的位。
    PadDpadLeft, PadDpadRight,

    // ── 手柄轴。左摇杆四向 ──
    PadStickLeftXMinus, PadStickLeftXPlus,
    PadStickLeftYMinus, PadStickLeftYPlus,
}

/// <summary>
/// 一条默认绑定。
/// </summary>
/// <param name="Symbol">绑到哪个物理位。</param>
/// <param name="EngineText">
/// 引擎为这个位自报的名字全文，例如 <c>Joypad Button 10 (Right Shoulder, Sony R1, Xbox RB)</c>。
/// </param>
/// <remarks>
/// <paramref name="EngineText"/> 是一把对照用的尺：拿引擎读回的名字与这里逐条全等比对，就能查出
/// 「符号翻译成了错的引擎枚举」这种错。光看代码看不出 <c>PadStickLeftYMinus</c> 成了轴 0 还是轴 1。
/// 现在没有自动核对它的入口，所以按键绑错的验法是作者实机按一遍，按下去没反应或触发了别的动作
/// 是立刻能发现的。
///
/// 要全文而不是片段，因为片段太弱：「A」这种片段会在同一个动作的另一条事件文本里蒙对
/// （<c>Left Stick X-Axis</c> 里就有 A），绑错了也照样通过。全等比对还顺带钉住两件事：键盘绑的是
/// 物理键位（文本带 <c>- Physical</c>），以及摇杆的方向（文本带 <c>Value -1.00</c>）。
///
/// 这一列是从 Godot 4.7.2 自报的名字抄回来的，不是照文档写的。升引擎时引擎若改了措辞，这一列
/// 就会与实际对不上，而现在没有东西会提醒，所以升引擎之后请按一遍手柄。
/// </remarks>
public sealed record InputBinding(InputSymbol Symbol, string EngineText)
{
    /// <summary>这条绑定属于哪个设备族。由符号推出，不单独存，存了就可能与符号对不上。</summary>
    public InputDeviceKind Device => Symbol < InputSymbol.PadFaceBottom
        ? InputDeviceKind.KeyboardMouse
        : InputDeviceKind.Gamepad;
}

/// <summary>默认输入绑定表。这里是唯一的来源，引擎层照它灌输入映射。</summary>
/// <remarks>
/// 它不写进 <c>project.godot</c> 的 <c>[input]</c> 段：两份来源必然漂移。代价是编辑器的 Input Map 面板会是
/// 空的，而现在没有东西拦着往那里手加动作，所以这里剩一条纪律：不要在那个面板里加动作，那会造出第二份来源。
///
/// 键盘绑的是物理键位而不是字符键位。AZERTY 键盘上 WASD 的物理位置是 ZQSD，按字符绑会让那批
/// 玩家的移动键散开；物理位在任何布局下都是同四个键。
///
/// 将来玩家改键覆盖的就是本表。这里只有默认值、没有持久化：改过的键是一项跨存档位的玩家偏好
/// （设计仓 design/存档系统.md 的「玩家级偏好」一节），现在定持久化格式就是
/// 猜一套将来要改的格式。
/// </remarks>
public static class InputBindings
{
    // 摇杆两轴的自报名前缀，四个方向共用，抄四遍必然有一遍抄错。
    private const string StickLeftX = "Joypad Motion on Axis 0 (Left Stick X-Axis, Joystick 0 X-Axis)";
    private const string StickLeftY = "Joypad Motion on Axis 1 (Left Stick Y-Axis, Joystick 0 Y-Axis)";

    /// <summary>默认绑定。一个动作可以有多条，同一动作的多条必须属于不同设备族或不同物理位。</summary>
    /// <remarks>随身栏那几格的绑定照格数推出来（<see cref="CarrySlotKeys"/>），不在下面逐条列。</remarks>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<InputBinding>> Table =
        new Dictionary<string, IReadOnlyList<InputBinding>>(CarrySlotKeys())
        {
            // ── 移动。手柄只绑左摇杆：D-pad 要留给队友指令（指令在工作区根 desc/战斗规则.md 的「指令」）──
            [InputActions.MoveLeft] =
            [
                new(InputSymbol.KeyA, "A - Physical"),
                new(InputSymbol.PadStickLeftXMinus, StickLeftX + " with Value -1.00"),
            ],
            [InputActions.MoveRight] =
            [
                new(InputSymbol.KeyD, "D - Physical"),
                new(InputSymbol.PadStickLeftXPlus, StickLeftX + " with Value 1.00"),
            ],
            [InputActions.MoveUp] =
            [
                new(InputSymbol.KeyW, "W - Physical"),
                new(InputSymbol.PadStickLeftYMinus, StickLeftY + " with Value -1.00"),
            ],
            [InputActions.MoveDown] =
            [
                new(InputSymbol.KeyS, "S - Physical"),
                new(InputSymbol.PadStickLeftYPlus, StickLeftY + " with Value 1.00"),
            ],

            // 交互以鼠标左键为主，所以它排在前面，按键提示优先显示它；键盘 F 仍然可用。
            [InputActions.Interact] =
            [
                new(InputSymbol.MouseLeft, "Left Mouse Button"),
                new(InputSymbol.KeyF, "F - Physical"),
                new(InputSymbol.PadShoulderRight,
                    "Joypad Button 10 (Right Shoulder, Sony R1, Xbox RB)"),
            ],
            // 进出建筑室内：键鼠上只有鼠标右键。手柄那一侧故意不绑，理由在下面的豁免登记里，
            // 它没有指针，一个交互键就够，对象靠站位与朝向区分。
            [InputActions.EnterInterior] =
            [
                new(InputSymbol.MouseRight, "Right Mouse Button"),
            ],

            // ── 挪随身栏的选中位：只有手柄需要，键鼠那边数字键直接对应。走到头绕回而不是钳住，所以两个键
            // 就够遍历全部格子（规则在 <c>CarrySlotBar.SelectNext</c>）──
            [InputActions.CarryPrev] =
            [
                new(InputSymbol.PadDpadLeft, "Joypad Button 13 (D-pad Left)"),
            ],
            [InputActions.CarryNext] =
            [
                new(InputSymbol.PadDpadRight, "Joypad Button 14 (D-pad Right)"),
            ],

            // ── 打开游戏菜单与直达三个页签。手柄上只有 Start 开游戏菜单，三个直达键见豁免登记 ──
            // Tab 的自报名没有 - Physical 后缀，引擎就是这么打的（实测）。
            [InputActions.OpenGameMenu] =
            [
                new(InputSymbol.KeyTab, "Tab"),
                new(InputSymbol.PadStart, "Joypad Button 6 (Start, Xbox Menu, Nintendo +)"),
            ],
            [InputActions.OpenBag] = [new(InputSymbol.KeyB, "B - Physical")],
            [InputActions.OpenMap] = [new(InputSymbol.KeyM, "M - Physical")],
            [InputActions.OpenCharacter] = [new(InputSymbol.KeyC, "C - Physical")],
        };

    /// <summary>补给引擎内置界面动作的手柄绑定。不是重定义，是补齐引擎默认值缺的那一半。</summary>
    /// <remarks>
    /// 实测 Godot 4.7.2 的默认输入映射：<c>ui_up</c> 这四个方向各有两条手柄事件（D-pad 加左摇杆），
    /// 但 <c>ui_accept</c> 只有回车和空格、<c>ui_cancel</c> 只有 Escape，手柄上一条都没有。后果很
    /// 具体：手柄能把焦点挪来挪去，却按不下去也退不出来。
    ///
    /// 取下面键确认、右面键返回，是三大平台手柄的共同约定（引擎自报名里 0 号是 Bottom Action、
    /// 1 号是 Right Action，正是与布局无关的那两个位）。
    /// </remarks>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<InputBinding>> BuiltinUIPatches =
        new Dictionary<string, IReadOnlyList<InputBinding>>
        {
            ["ui_accept"] =
            [
                new(InputSymbol.PadFaceBottom,
                    "Joypad Button 0 (Bottom Action, Sony Cross, Xbox A, Nintendo B)"),
            ],
            ["ui_cancel"] =
            [
                new(InputSymbol.PadFaceRight,
                    "Joypad Button 1 (Right Action, Sony Circle, Xbox B, Nintendo A)"),
            ],
        };

    /// <summary>故意没有某个设备族绑定的动作，连理由一起登记。</summary>
    /// <remarks>
    /// 不登记的话，「忘了绑手柄」和「手柄上故意不绑」长得一模一样，而前者是缺陷、后者是设计。
    /// 有了它，缺绑定就是失败，故意不绑要写出理由，这条由测试盯着。
    ///
    /// 随身栏那几格在手柄上的豁免照格数推出来，与绑定同一条路。
    /// </remarks>
    public static readonly IReadOnlyDictionary<(string Action, InputDeviceKind Device), string> Exemptions =
        new Dictionary<(string, InputDeviceKind), string>(
            InputActions.CarrySlots.Select(action =>
                KeyValuePair.Create<(string, InputDeviceKind), string>((action, InputDeviceKind.Gamepad), CarryPadWhy)))
        {
            [(InputActions.EnterInterior, InputDeviceKind.Gamepad)] =
                "手柄没有指针，进门与其余交互点共用交互键，对象靠站位与朝向区分",

            // 随身栏两侧各缺一半，理由相反：键鼠有一排空键所以直选，手柄没有所以挪位。
            [(InputActions.CarryPrev, InputDeviceKind.KeyboardMouse)] = CarryKeyWhy,
            [(InputActions.CarryNext, InputDeviceKind.KeyboardMouse)] = CarryKeyWhy,

            // 直达三个页签只在键鼠上有。手柄上进了游戏菜单再换页签：现在靠焦点走过去，
            // 用肩键换页与手柄的按键提示一起后置（设计仓台账 UI-54）。
            [(InputActions.OpenBag, InputDeviceKind.Gamepad)] = GameMenuPadWhy,
            [(InputActions.OpenMap, InputDeviceKind.Gamepad)] = GameMenuPadWhy,
            [(InputActions.OpenCharacter, InputDeviceKind.Gamepad)] = GameMenuPadWhy,
        };

    /// <summary>手柄上为什么没有直达三个页签的键。</summary>
    private const string GameMenuPadWhy =
        "手柄的键位紧，开游戏菜单只给 Start 一个新绑定，三个页签进了游戏菜单再换";

    /// <summary>手柄上随身栏各格为什么没有直选键。</summary>
    private const string CarryPadWhy =
        "手柄上凑不出那么多空位，改用 D-pad 左右挪选中位";

    /// <summary>键鼠上为什么不需要挪位键。</summary>
    private const string CarryKeyWhy = "键鼠上数字键直接对应每一格，不需要挪";

    /// <summary>取某个动作在某个设备族上的绑定。</summary>
    public static IReadOnlyList<InputBinding> For(string action, InputDeviceKind device) =>
        Table.TryGetValue(action, out var list)
            ? [.. list.Where(b => b.Device == device)]
            : throw new KeyNotFoundException($"绑定表里没有这个动作：{action}");

    /// <summary>随身栏每一格一条键鼠绑定：第 N 格是数字键 N。</summary>
    /// <remarks>
    /// 按名字找那个键（<c>DigitN</c>），不在枚举上往后数：往后数的话格数一多就数到别的键上去，绑错了也不报错。
    /// 随身栏多一格而 <see cref="InputSymbol"/> 里没有那个数字键时，载入绑定表当场抛。
    /// </remarks>
    private static IEnumerable<KeyValuePair<string, IReadOnlyList<InputBinding>>> CarrySlotKeys() =>
        InputActions.CarrySlots.Select((action, index) =>
            KeyValuePair.Create<string, IReadOnlyList<InputBinding>>(action, [DigitKey(index + 1)]));

    /// <summary>数字键 <paramref name="digit"/> 那一条键鼠绑定，引擎自报名是「数字 - Physical」。</summary>
    private static InputBinding DigitKey(int digit)
    {
        var text = digit.ToString(CultureInfo.InvariantCulture);
        return Enum.TryParse<InputSymbol>("Digit" + text, out var symbol)
            ? new InputBinding(symbol, text + " - Physical")
            : throw new InvalidOperationException(
                $"随身栏第 {text} 格没有数字键可绑：{nameof(InputSymbol)} 里没有 Digit{text}，要在那里补一个，"
                    + "再在引擎层的 InputMapInstaller 里写它的翻译");
    }
}
