using Godot;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>胜负一出弹的那个窗：写胜利或失败，按一下结束这一场。作者在 UIRoot 下面摆一块，代码只往里填字、请人关上。</summary>
/// <remarks>
/// 形状照醒来那两个窗（<see cref="WakeDialog"/>）：最上面一行，一个按钮。开关走导航栈（<see cref="IPlacedSurface"/>），开着时世界暂停，
/// 本类不碰暂停也不碰 <c>Visible</c>。字体与按钮的样子来自讨伐那一屏挂上的像素主题，本类不载字体。
/// </remarks>
public sealed partial class BattleOutcomeDialog : Control, IPlacedSurface
{
    private Label _title = null!;
    private Button _button = null!;
    private UISurface? _surface;

    /// <summary>最上面那一行：胜利或失败。</summary>
    [Export]
    public Label? Title { get; set; }

    /// <summary>那个按钮。上面的字由代码从文本表填，检查器里不用填。</summary>
    /// <remarks>它必须在松开时才算按下（Action Mode 取 Button Release），理由同 <see cref="WakeDialog.CloseButton"/>：按下就算的话，那一下会落到世界里。</remarks>
    [Export]
    public Button? CloseButton { get; set; }

    /// <summary>这个窗挂在弹窗那一层。</summary>
    public UILayer Layer => UILayer.Dialog;

    /// <summary>它是哪一个界面。</summary>
    public UISurface Surface => _surface ??= new UISurface("battle.outcome", UILayer.Dialog, SurfaceKind.View);

    /// <summary>按了那个按钮：请打开它的那一方关窗。</summary>
    /// <remarks>这一场结束跟着「窗关了」走、不跟着这一下走：返回键也关得掉这个窗，而那一下不经本类（见 <see cref="IPlacedSurface"/>）。</remarks>
    public event Action? CloseRequested;

    public override void _Ready()
    {
        _title = Title ?? throw Missing(nameof(Title), "最上面那一行（一个 Label）");
        _button = CloseButton ?? throw Missing(nameof(CloseButton), "那个按钮（一个 Button）");

        if (_button.ActionMode != BaseButton.ActionModeEnum.Release)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleOutcomeDialog)}（节点 {Name}）的按钮（{_button.Name}）Action Mode 不是 Button Release —— "
                    + "按下就算的话，关窗那一下会落到世界里");
        }

        if (_button.FocusMode == FocusModeEnum.None)
        {
            throw new InvalidOperationException(
                $"{nameof(BattleOutcomeDialog)}（节点 {Name}）的按钮（{_button.Name}）Focus Mode 是 None —— "
                    + "拿不到焦点，键盘与手柄就按不到它");
        }
    }

    // 订阅跟着进出树走：界面根会把本节点挪到弹窗那一层，挪的时候它离开再进一次树，_Ready 却不再跑（见 IPlacedUI）。
    public override void _EnterTree()
    {
        if (CloseButton is not null)
        {
            CloseButton.Pressed += OnPressed;
        }
    }

    public override void _ExitTree()
    {
        if (CloseButton is not null)
        {
            CloseButton.Pressed -= OnPressed;
        }
    }

    /// <summary>填字。窗由打开它的那一方经 <see cref="UIRoot.Open"/> 打开，开完调 <see cref="OnOpened"/>。</summary>
    public void Fill(string title, string button)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(button);
        _title.Text = title;
        _button.Text = button;
    }

    /// <summary>窗打开之后把焦点给按钮，确认键就按得到它。推迟到这一帧末尾，理由同 <see cref="WakeDialog.OnOpened"/>。</summary>
    public void OnOpened() => Callable.From(() => _button.GrabFocus()).CallDeferred();

    private void OnPressed() => CloseRequested?.Invoke();

    private InvalidOperationException Missing(string exportName, string what) =>
        new($"{nameof(BattleOutcomeDialog)}（节点 {Name}）的 {exportName} 没接上 —— 它要的是{what}");
}
