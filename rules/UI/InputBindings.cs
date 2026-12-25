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
///
/// 哪个键归谁照工作区根 desc/按键操作.md，那里每样操作只有一个默认键。下面各段写的是这个位在哪个场合里做什么，
/// 场合见 <see cref="InputScenes"/>。
/// </remarks>
public enum InputSymbol
{
    // ── 键盘。取物理键位，见 InputBindings 的说明 ──
    KeyW, KeyA, KeyS, KeyD,

    // F：基地和城区里用跟前的东西（门、委托板、床）。它不对地做事，跟前一样都没有时按了什么都不发生。
    KeyF,

    // 数字键那一排：基地和城区里随身栏每格一个，讨伐时技能栏一页每格一个，第 N 格是数字键 N，绑定表按名字找它（见 InputBindings.Table）。
    // 随身栏或技能栏一页多一格，这里就要多一个数字键，不然载入绑定表时当场抛。
    //
    // 数字键要抬手才够得到，在这里付得起：换随身的那一格是低频动作，抬一次手就够；讨伐是回合制，不赶时间。
    Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,

    // 直达游戏菜单三个页签的键。这张表就是这几个键的家。
    // 它们接管输入、按下去世界就停，所以放得远一点也付得起：按完不用赶着把手放回去。
    KeyB, KeyM, KeyC,

    // Shift：技能说明框开着时按住它看式子，松开看数。
    KeyShift,

    // 空格：讨伐时镜头回到正轮到的那个人。键鼠上界面里它不管确认（见 InputBindings.BuiltinUI），所以不抢。
    KeySpace,

    // Esc：返回、关掉最上面那一层，归引擎内置的返回（ui_cancel）。三个场合里都是它：什么界面都没开时按它打开游戏菜单，
    // 讨伐时按它取消瞄准。引擎给它的自报名不带 - Physical，见 InputBindings.BuiltinUI。
    KeyEscape,

    // 开发期调试键占的那几个位，登在 DebugKeys 里、不进绑定表。它们占的也是物理位，所以与绑定表用同一套符号，
    // 「同一个场合里一个物理位不被两个动作抢」那条测试才比得了两边。
    KeyN, KeyG, KeyV, KeyP, KeyPeriod,

    // 鼠标左键：基地和城区里只对一格地做事（开荒、锄、播、浇、收；哪一格见当前操作格），讨伐时点格子。门、委托板、床不用它，用 F。
    // 界面里点按钮是控件自己收的那一下，不经输入映射。
    MouseLeft,

    // 鼠标右键：讨伐时右键格子上的人看他的角色信息面板。技能栏上的技能右键看说明是技能栏自己接的，不经输入映射；
    // 基地与城区里不绑。
    MouseRight,

    // 鼠标中键：讨伐时按住拖镜头。基地与城区里不绑。
    MouseMiddle,

    // ── 手柄按钮 ──
    // 下面键：基地和城区里用跟前的东西，界面里确认。左面键：基地和城区里对面前那一格地做事。右面键：返回。
    // 上面键现在没有绑定：按键记号那张表（InputHints）按位置给四个面键各一个记号。
    PadFaceBottom, PadFaceRight, PadFaceLeft, PadFaceTop,

    // Start：打开游戏菜单。手柄上开游戏菜单只有这一个，三个直达页签的键在手柄上没有对应，见豁免登记。
    PadStart,

    // 十字键：基地和城区里左、右挪随身栏的选中位；界面里四向挪焦点。讨伐时挪格子光标，跟设计仓台账 UI-71。
    PadDpadLeft, PadDpadRight, PadDpadUp, PadDpadDown,

    // ── 手柄轴。左摇杆四向，只管走 ──
    PadStickLeftXMinus, PadStickLeftXPlus,
    PadStickLeftYMinus, PadStickLeftYPlus,
}

/// <summary>
/// 一条默认绑定。
/// </summary>
/// <param name="Symbol">绑到哪个物理位。</param>
/// <param name="EngineText">
/// 引擎为这个位自报的名字全文，例如 <c>Joypad Button 6 (Start, Xbox Menu, Nintendo +)</c>。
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
/// 每个动作在每种设备上只绑一个键，同一个场合里一个键只归一个动作（工作区根 desc/按键操作.md 的「规则」），
/// 两条都有测试盯着。场合见 <see cref="InputScenes"/>。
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

    // 下面几个位在两张表里各绑一次（本作的动作一次、引擎内置的界面动作一次），自报名只写一处。
    private const string MouseLeftText = "Left Mouse Button";
    private const string FaceBottomText = "Joypad Button 0 (Bottom Action, Sony Cross, Xbox A, Nintendo B)";
    private const string DpadLeftText = "Joypad Button 13 (D-pad Left)";
    private const string DpadRightText = "Joypad Button 14 (D-pad Right)";

    /// <summary>默认绑定。一个动作在每种设备上至多一条。</summary>
    /// <remarks>随身栏与技能栏那几格的绑定照格数推出来（<see cref="SlotKeys"/>），不在下面逐条列。</remarks>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<InputBinding>> Table =
        new Dictionary<string, IReadOnlyList<InputBinding>>(
            SlotKeys(InputActions.CarrySlots, "随身栏").Concat(SlotKeys(InputActions.SkillSlots, "技能栏")))
        {
            // ── 移动。手柄只绑左摇杆：十字键另有用处，见 InputSymbol 那一段 ──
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

            // ── 用跟前的东西与对一格地做事：两样两个键，手柄上下面键是跟前的东西、左面键是地（星露谷与 Fields of Mistria 都这么分，
            // 设计仓 reference/同类游戏怎么锄地播种浇水.md）──
            [InputActions.Interact] =
            [
                new(InputSymbol.KeyF, "F - Physical"),
                new(InputSymbol.PadFaceBottom, FaceBottomText),
            ],
            [InputActions.ActOnCell] =
            [
                new(InputSymbol.MouseLeft, MouseLeftText),
                new(InputSymbol.PadFaceLeft, "Joypad Button 2 (Left Action, Sony Square, Xbox X, Nintendo Y)"),
            ],

            // ── 讨伐时点格子、右键格子上的人看说明。手柄见豁免登记 ──
            [InputActions.BattleSelect] = [new(InputSymbol.MouseLeft, MouseLeftText)],
            [InputActions.BattleInspect] = [new(InputSymbol.MouseRight, "Right Mouse Button")],
            [InputActions.BattleCameraDrag] = [new(InputSymbol.MouseMiddle, "Middle Mouse Button")],
            [InputActions.BattleCameraHome] = [new(InputSymbol.KeySpace, "Space - Physical")],
            [InputActions.SkillInfoFormula] = [new(InputSymbol.KeyShift, "Shift - Physical")],

            // ── 界面里右键网格里的一样东西弹出能做的那几项：手柄上是左面键（工作区根 desc/按键操作.md 的「界面里」）──
            [InputActions.ItemMenu] =
            [
                new(InputSymbol.MouseRight, "Right Mouse Button"),
                new(InputSymbol.PadFaceLeft, "Joypad Button 2 (Left Action, Sony Square, Xbox X, Nintendo Y)"),
            ],

            // ── 挪随身栏的选中位：只有手柄需要，键鼠那边数字键直接对应。走到头绕回而不是钳住，所以两个键
            // 就够遍历全部格子（规则在 <c>CarrySlotBar.SelectNext</c>）──
            [InputActions.CarryPrev] = [new(InputSymbol.PadDpadLeft, DpadLeftText)],
            [InputActions.CarryNext] = [new(InputSymbol.PadDpadRight, DpadRightText)],

            // ── 打开游戏菜单与直达三个页签。键鼠上开游戏菜单的是 Esc、手柄上三个直达键没有，都见豁免登记 ──
            [InputActions.OpenGameMenu] = [new(InputSymbol.PadStart, "Joypad Button 6 (Start, Xbox Menu, Nintendo +)")],
            [InputActions.OpenBag] = [new(InputSymbol.KeyB, "B - Physical")],
            [InputActions.OpenMap] = [new(InputSymbol.KeyM, "M - Physical")],
            [InputActions.OpenCharacter] = [new(InputSymbol.KeyC, "C - Physical")],
        };

    /// <summary>引擎内置的界面动作绑哪几个键。整条换掉，不是补：引擎层先擦掉它们原有的键，再照这里绑。</summary>
    /// <remarks>
    /// 工作区根 desc/按键操作.md 的「界面里」：键鼠上界面只用鼠标，方向键、回车与空格不管界面；手柄上下面键确认、
    /// 右面键返回、十字键在选项之间挪。实测 Godot 4.7.2 的默认值里，确认绑着回车与空格，四个方向绑着方向键、十字键与左摇杆，
    /// Tab 与 Shift+Tab 挪焦点，PageUp、PageDown 翻页，空格还绑在选中上。照默认值留着的话，这些键都管界面，
    /// 一样操作就不止一个键。
    ///
    /// 列在这里的是本作的界面碰得到的那几个，绑空的那几个是擦掉不用。没列的（文字输入框那一套之类）本作的界面里
    /// 没有用得上它们的控件，照引擎默认留着。
    ///
    /// 返回绑的 Esc 自报名不带 - Physical，引擎就是这么打的（实测）。下面键确认、右面键返回是三大平台手柄的共同约定
    /// （引擎自报名里 0 号是 Bottom Action、1 号是 Right Action，正是与布局无关的那两个位）。
    /// </remarks>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<InputBinding>> BuiltinUI =
        new Dictionary<string, IReadOnlyList<InputBinding>>
        {
            ["ui_accept"] = [new(InputSymbol.PadFaceBottom, FaceBottomText)],
            ["ui_cancel"] =
            [
                new(InputSymbol.KeyEscape, "Escape"),
                new(InputSymbol.PadFaceRight, "Joypad Button 1 (Right Action, Sony Circle, Xbox B, Nintendo A)"),
            ],
            ["ui_left"] = [new(InputSymbol.PadDpadLeft, DpadLeftText)],
            ["ui_right"] = [new(InputSymbol.PadDpadRight, DpadRightText)],
            ["ui_up"] = [new(InputSymbol.PadDpadUp, "Joypad Button 11 (D-pad Up)")],
            ["ui_down"] = [new(InputSymbol.PadDpadDown, "Joypad Button 12 (D-pad Down)")],
            ["ui_page_up"] = [],
            ["ui_page_down"] = [],
            ["ui_focus_next"] = [],
            ["ui_focus_prev"] = [],
            ["ui_select"] = [],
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
                    KeyValuePair.Create<(string, InputDeviceKind), string>((action, InputDeviceKind.Gamepad), CarryPadWhy))
                .Concat(InputActions.SkillSlots.Select(action =>
                    KeyValuePair.Create<(string, InputDeviceKind), string>((action, InputDeviceKind.Gamepad), SkillPadWhy))))
        {
            // 随身栏两侧各缺一半，理由相反：键鼠有一排空键所以直选，手柄没有所以挪位。
            [(InputActions.CarryPrev, InputDeviceKind.KeyboardMouse)] = CarryKeyWhy,
            [(InputActions.CarryNext, InputDeviceKind.KeyboardMouse)] = CarryKeyWhy,

            [(InputActions.OpenGameMenu, InputDeviceKind.KeyboardMouse)] = GameMenuKeyWhy,

            // 直达三个页签只在键鼠上有。手柄上进了游戏菜单再换页签：现在靠焦点走过去，
            // 用肩键换页与手柄的按键提示一起后置（设计仓台账 UI-54）。
            [(InputActions.OpenBag, InputDeviceKind.Gamepad)] = GameMenuPadWhy,
            [(InputActions.OpenMap, InputDeviceKind.Gamepad)] = GameMenuPadWhy,
            [(InputActions.OpenCharacter, InputDeviceKind.Gamepad)] = GameMenuPadWhy,

            [(InputActions.BattleSelect, InputDeviceKind.Gamepad)] = BattlePadWhy,
            [(InputActions.BattleInspect, InputDeviceKind.Gamepad)] = BattlePadWhy,
            [(InputActions.SkillInfoFormula, InputDeviceKind.Gamepad)] = BattlePadWhy,

            // 右摇杆拖镜头、按下右摇杆回来跟设计仓台账 UI-54。
            [(InputActions.BattleCameraDrag, InputDeviceKind.Gamepad)] = BattleCameraPadWhy,
            [(InputActions.BattleCameraHome, InputDeviceKind.Gamepad)] = BattleCameraPadWhy,
        };

    /// <summary>手柄上为什么讨伐时拖镜头与镜头回来没有绑定。</summary>
    private const string BattleCameraPadWhy =
        "手柄上是右摇杆拖、按下右摇杆回来，手柄的摇杆与按键提示还没做";

    /// <summary>键鼠上为什么开游戏菜单这个动作没有绑定。</summary>
    private const string GameMenuKeyWhy =
        "键鼠上开游戏菜单的是 Esc，它就是返回键：什么界面都没开时按返回就打开游戏菜单（GameMenuKeys.PressBack）。"
        + "再给这个动作绑一次 Esc，游戏菜单开着时按一下会先被当返回关上，又在同一帧被这个动作打开";

    /// <summary>手柄上为什么没有直达三个页签的键。</summary>
    private const string GameMenuPadWhy =
        "手柄的键位紧，开游戏菜单只给 Start 一个绑定，三个页签进了游戏菜单再换";

    /// <summary>手柄上为什么讨伐时点格子与看说明没有绑定。</summary>
    // 格子光标跟设计仓台账 UI-71。
    private const string BattlePadWhy =
        "手柄上讨伐时是格子光标走到那一格再按下面键或左面键，格子光标还没做";

    /// <summary>手柄上随身栏各格为什么没有直选键。</summary>
    private const string CarryPadWhy =
        "手柄上凑不出那么多空位，改用十字键左右挪选中位";

    /// <summary>手柄上技能栏各格为什么没有直选键。</summary>
    // 格子光标跟设计仓台账 UI-71。
    private const string SkillPadWhy =
        "手柄上凑不出那么多空位，讨伐时是格子光标走到那个技能再按下面键，格子光标还没做";

    /// <summary>键鼠上为什么不需要挪位键。</summary>
    private const string CarryKeyWhy = "键鼠上数字键直接对应每一格，不需要挪";

    /// <summary>取某个动作在某个设备族上的绑定。</summary>
    public static IReadOnlyList<InputBinding> For(string action, InputDeviceKind device) =>
        Table.TryGetValue(action, out var list)
            ? [.. list.Where(b => b.Device == device)]
            : throw new KeyNotFoundException($"绑定表里没有这个动作：{action}");

    /// <summary>随身栏或技能栏每一格一条键鼠绑定：第 N 格是数字键 N。</summary>
    /// <param name="actions">那几格的动作，从第 1 格起。</param>
    /// <param name="what">哪一栏，报错时说。</param>
    /// <remarks>
    /// 按名字找那个键（<c>DigitN</c>），不在枚举上往后数：往后数的话格数一多就数到别的键上去，绑错了也不报错。
    /// 多一格而 <see cref="InputSymbol"/> 里没有那个数字键时，载入绑定表当场抛。
    /// </remarks>
    private static IEnumerable<KeyValuePair<string, IReadOnlyList<InputBinding>>> SlotKeys(IReadOnlyList<string> actions, string what) =>
        actions.Select((action, index) =>
            KeyValuePair.Create<string, IReadOnlyList<InputBinding>>(action, [DigitKey(index + 1, what)]));

    /// <summary>数字键 <paramref name="digit"/> 那一条键鼠绑定，引擎自报名是「数字 - Physical」。</summary>
    private static InputBinding DigitKey(int digit, string what)
    {
        var text = digit.ToString(CultureInfo.InvariantCulture);
        return Enum.TryParse<InputSymbol>("Digit" + text, out var symbol)
            ? new InputBinding(symbol, text + " - Physical")
            : throw new InvalidOperationException(
                $"{what}第 {text} 格没有数字键可绑：{nameof(InputSymbol)} 里没有 Digit{text}，要在那里补一个，"
                    + "再在引擎层的 InputMapInstaller 里写它的翻译");
    }
}
