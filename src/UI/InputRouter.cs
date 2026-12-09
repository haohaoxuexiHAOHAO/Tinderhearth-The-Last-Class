using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 输入门面：装好按键绑定、记住玩家最后用的是键鼠还是手柄，闸关着时什么都读不到。
/// </summary>
/// <remarks>
/// 玩法代码一律通过本类问输入，不要直接调 <c>Input.IsActionPressed</c>。实测：在 <c>_Input</c> 里
/// 把事件标成已处理之后，<c>Input.IsActionPressed</c> 与 <c>IsActionJustPressed</c> 仍然返回
/// true —— 拦下事件只挡住事件流，挡不住轮询，而这个失效不报错，见 <c>CONVENTIONS.md</c>。门面上那道闸
/// （<see cref="Gate"/>）只有走这里的读法才挡得住。
///
/// 对外用普通 C# 事件而不是 Godot 信号：消费方也是 C#，省掉枚举过 Variant 那一层，
/// 类型也不会退化成 int。
/// </remarks>
public partial class InputRouter : Node
{
    private readonly InputDeviceTracker _devices = new();

    /// <summary>最后用的设备族变了。按键提示图标照它换。</summary>
    public event Action<InputDeviceKind>? DeviceChanged;

    /// <summary>现在该显示哪一族的按键提示。</summary>
    public InputDeviceKind Device => _devices.Current;

    public override void _Ready()
    {
        InputMapInstaller.Install();

        // 世界暂停时仍要收输入：弹出界面会暂停世界，而那时界面本身还得能操作。
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>门面上的那道闸。关着时下面几个读法全读不到：按着、刚按下、刚松开、移动方向。</summary>
    /// <remarks>
    /// 谁关谁开、两方都关着怎么办，判在规则层的 <see cref="InputGate"/>。关它的是世界没暂停、却不许玩家动的那几段，
    /// 比如睡下到醒来那一段转场；设备族照常记，按键提示不会因为关过一次闸就换错。
    /// </remarks>
    public InputGate Gate { get; } = new();

    /// <summary>
    /// 这个动作现在是不是按着。闸关着时读不到（<see cref="Gate"/>）。
    /// </summary>
    /// <remarks>
    /// 面板打开时这里不用遮任何东西。弹出界面接管输入时世界是暂停的，玩法节点不在跑（本类的
    /// <c>ProcessMode</c> 是 <c>Always</c>，玩法节点不是）。暂停这条规则见工作区根 desc/经营规则.md 的「打开界面时世界暂停」。
    /// </remarks>
    public bool IsPressed(string action) => Gate.IsOpen && Input.IsActionPressed(action);

    /// <summary>这一帧这个动作是不是刚按下。闸关着时读不到。</summary>
    public bool IsJustPressed(string action) => Gate.IsOpen && Input.IsActionJustPressed(action);

    /// <summary>这一帧这个动作是不是刚松开。闸关着时读不到。</summary>
    public bool IsJustReleased(string action) => Gate.IsOpen && Input.IsActionJustReleased(action);

    /// <summary>这一下事件是不是让这个动作刚按下的那一下。闸关着时读不到。</summary>
    /// <remarks>
    /// 界面自己挪焦点时认摇杆用，与引擎挪焦点同一个判法（引擎源码 scene/main/viewport.cpp 的 _gui_input_event）：
    /// 摇杆推着不放会一直来事件，同一帧里也可能来好几下，只认按下去的那一下，否则推一下焦点走好几格。
    ///
    /// 鼠标按键不能用它，用 <see cref="IsPressedBy"/>：实测无头跑时左键点格子，交到 <c>_UnhandledInput</c> 的那一下事件本身认得出是那个动作、
    /// 这一帧轮询也是刚按下，这里却一次都没认出来。推断是视口把鼠标事件换算成自己的坐标时另造了一份，与引擎记下的那一份不是同一个对象。
    /// </remarks>
    public bool IsJustPressedBy(string action, InputEvent @event) =>
        Gate.IsOpen && Input.IsActionJustPressedByEvent(action, @event);

    /// <summary>这一下事件是不是这个动作的一次按下，按住不放时自动重复来的那几下不算。闸关着时读不到。</summary>
    /// <remarks>
    /// 只看事件自己，不问引擎记下的按动作状态，所以鼠标按键也认得出（见 <see cref="IsJustPressedBy"/>）。摇杆推着不放会一直来事件，
    /// 那种要只认第一下的，照旧用 <see cref="IsJustPressedBy"/>。
    /// </remarks>
    public bool IsPressedBy(string action, InputEvent @event) =>
        Gate.IsOpen && @event.IsActionPressed(action, allowEcho: false);

    /// <summary>
    /// 移动方向。闸关着时是零，按着方向键也站住不动。
    /// </summary>
    public Vector2 MoveDirection() => Gate.IsOpen
        ? Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown)
        : Vector2.Zero;

    public override void _Input(InputEvent @event) => NoticeDevice(@event);

    /// <summary>认出事件来自哪个设备族、属于哪一类信号，交给规则层判要不要换提示。</summary>
    /// <remarks>
    /// 认不出设备的事件（比如代码合成的动作事件）当纯移动报，纯移动永远不换提示：拿它去判「最后用的是哪个设备」
    /// 只会把结论弄错。
    /// </remarks>
    private void NoticeDevice(InputEvent @event)
    {
        var (device, kind, magnitude) = @event switch
        {
            InputEventKey => (InputDeviceKind.KeyboardMouse, InputSignalKind.Press, 1f),
            InputEventMouseButton => (InputDeviceKind.KeyboardMouse, InputSignalKind.Press, 1f),
            InputEventMouseMotion => (InputDeviceKind.KeyboardMouse, InputSignalKind.Motion, 0f),
            InputEventJoypadButton => (InputDeviceKind.Gamepad, InputSignalKind.Press, 1f),
            InputEventJoypadMotion m =>
                (InputDeviceKind.Gamepad, InputSignalKind.Axis, Mathf.Abs(m.AxisValue)),
            _ => (_devices.Current, InputSignalKind.Motion, 0f),
        };

        if (_devices.Notice(device, kind, magnitude))
        {
            DeviceChanged?.Invoke(_devices.Current);
        }
    }
}
