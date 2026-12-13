using Godot;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Base;

/// <summary>
/// 睡下到醒来那一段的表现：淡出、结算、淡入、弹窗；到点强制结束在前头多一下主角头顶的气泡。作者在基地里摆一个节点挂它，
/// 接上遮罩、两个窗与界面根。
/// </summary>
/// <remarks>
/// 推进一天的入口仍在那片地上（<see cref="BaseField"/>），这里只管那一段怎么走：关上输入、播淡出；播完结算、播淡入；
/// 播完交回输入、弹窗。走到哪儿、第二次推进被不被拒，判在规则层的 <see cref="SleepSequence"/>；窗里写什么判在
/// <see cref="WakeReport"/>。窗一弹出，世界照导航栈那一套暂停，按什么都推不动一天，所以这一段到弹窗那一刻就交回了。
/// 这一段不碰 <c>SceneTree.Paused</c>（设计仓 design/每日结算系统.md 的「结算期间的输入」一节）。
///
/// 它在 _Ready 里核过之后订上两个窗、把自己登记到那片地上，离开场景树时解掉、再进树时接回来：讨伐时基地整棵摘下、打完挂回
/// （<see cref="BattleTrip"/>），挂回时 _Ready 不再跑；不接回来的话，回来之后睡觉不淡出也不弹窗、当场就过了一天，而那不报错（实测）。
/// 没摆它的基地按推进一天那个调试键照样过一天，摘要与失败只打在输出面板上；摆了床就必须有它，
/// 那一条由那片地在启动之后核。缺了哪一格，当场报错说清缺谁。
/// </remarks>
public partial class SleepPresentation : Node
{
    /// <summary>关输入那道闸时报的名字。</summary>
    private const string GateHolder = "sleep";

    private readonly SleepSequence _sequence = new();
    private UIRoot _ui = null!;
    private InputRouter _router = null!;
    private SleepCurtain _curtain = null!;
    private WakeDialog _summary = null!;
    private WakeDialog _notAdvanced = null!;
    private UIArt _art = null!;
    private Theme _theme = null!;

    /// <summary>上床那一问：代码搭、登记到界面根上；界面根搭好各层之后才有。</summary>
    private ConfirmDialog? _askSleep;

    /// <summary>上床那一问是哪一个界面：挂在弹窗那一层。</summary>
    private static readonly UISurface AskSleepSurface = new("wake.ask_sleep", UILayer.Dialog, SurfaceKind.View);

    /// <summary>睡下去推进的那一片地；_Ready 核过接线才有，有了就说明这一套接好了。</summary>
    private BaseField? _field;

    /// <summary>睡下去推进的是哪一片地的那一天。</summary>
    [Export]
    public BaseField? Field { get; set; }

    /// <summary>界面根。两个窗经它开关，世界暂不暂停照它那一套。</summary>
    [Export]
    public UIRoot? UI { get; set; }

    /// <summary>输入门面。睡下那一刻关上，淡入播完那一刻交回。</summary>
    [Export]
    public InputRouter? Router { get; set; }

    /// <summary>盖住画面的那一块，摆在界面根下面。</summary>
    [Export]
    public SleepCurtain? Curtain { get; set; }

    /// <summary>推进了的那一天弹的简版摘要，摆在界面根下面。</summary>
    [Export]
    public WakeDialog? Summary { get; set; }

    /// <summary>没推进的那一天弹的「这一天没有推进」，摆在界面根下面。</summary>
    [Export]
    public WakeDialog? NotAdvanced { get; set; }

    /// <summary>素材资源。两个窗的字体、字色与按钮的样子由它组装成像素主题，缺了或缺格当场报错并一次列全。</summary>
    /// <remarks>接的是 <c>assets/self-drawn/ui/ui_art.tres</c>，与随身栏接的是同一份。</remarks>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>睡下到醒来那一段里：输入关着，调试键也不该响应。</summary>
    public bool InputClosed => _sequence.InputClosed;

    public override void _Ready()
    {
        var field = Field ?? throw Missing(nameof(Field), $"睡下去推进的那一片地（挂了 {nameof(BaseField)} 的节点）");
        _ui = UI ?? throw Missing(nameof(UI), $"界面根（挂了 {nameof(UIRoot)} 的节点）");
        _router = Router ?? throw Missing(nameof(Router), $"输入门面（挂了 {nameof(InputRouter)} 的节点）");
        _curtain = Curtain ?? throw Missing(nameof(Curtain), $"盖住画面的那一块（挂了 {nameof(SleepCurtain)} 的节点）");
        _summary = Summary ?? throw Missing(nameof(Summary), $"简版摘要那个窗（挂了 {nameof(WakeDialog)} 的节点）");
        _notAdvanced = NotAdvanced ?? throw Missing(nameof(NotAdvanced), $"「这一天没有推进」那个窗（挂了 {nameof(WakeDialog)} 的节点）");

        if (ReferenceEquals(_summary, _notAdvanced))
        {
            throw new InvalidOperationException(
                $"{nameof(SleepPresentation)}（节点 {Name}）的 {nameof(Summary)} 与 {nameof(NotAdvanced)} 接的是同一块"
                    + $"（{_summary.Name}）—— 两个窗各摆一块");
        }

        // 摆在界面根外面的话，它不会被挪到自己那一层、也不会登记：窗打开时世界停了，窗却不显出来。
        foreach (var (exportName, node) in new (string, Node)[]
                 {
                     (nameof(Curtain), _curtain), (nameof(Summary), _summary), (nameof(NotAdvanced), _notAdvanced),
                 })
        {
            if (!_ui.IsAncestorOf(node))
            {
                throw new InvalidOperationException(
                    $"{nameof(SleepPresentation)}（节点 {Name}）的 {exportName}（{node.Name}）不在界面根（{_ui.Name}）下面 —— "
                        + "把它摆成界面根的子节点，界面根才会把它挪到它那一层");
            }
        }

        // 两个窗的字体、字色与按钮的样子从这一份主题来，窗自己不载字体（与游戏菜单自己装主题同一个做法）。
        // 像素主题没有一处替整个场景装（启动时那一处没有素材资源可接），这里不装的话，窗上的字退回引擎默认字体，而那不报错。
        _art = UIArtGuard.Require(Art, $"{nameof(SleepPresentation)}（节点 {Name}）");
        var theme = PixelTheme.Install(_art, out var checks);
        _summary.Theme = theme;
        _notAdvanced.Theme = theme;
        _theme = theme;
        GD.Print("[界面] 像素字体 ", PixelFont.ResourcePath, " ｜ 导入属性核对 ",
                 checks.Count(c => c.Ok), "/", checks.Count, " 一致");

        _field = field;
        Wire();

        // 界面根在它自己的 _Ready 里才搭好各层，谁先就绪看场景树，所以上床那一问推迟到这一帧末尾再搭、再登记。
        Callable.From(BuildAskSleep).CallDeferred();
    }

    /// <summary>搭上床那一问，登记到界面根上。只搭一次：基地摘下再挂回时它跟着界面根一起回来。</summary>
    private void BuildAskSleep()
    {
        _askSleep = new ConfirmDialog(AskSleepSurface, _ui, _theme);
        _ui.Register(AskSleepSurface, _askSleep);
    }

    /// <summary>上床时问一句：确认在左、取消在右，焦点落在取消上，按返回也是取消（<see cref="ConfirmDialog"/>）。确认了才调 <paramref name="onYes"/>。</summary>
    internal void AskToSleep(string question, string yes, string no, Action onYes)
    {
        var ask = _askSleep ?? throw new InvalidOperationException(
            $"{nameof(SleepPresentation)}（节点 {Name}）的上床那一问还没搭好 —— 它在就绪那一帧的末尾才搭");
        ask.Ask(question, yes, no, onYes);
    }

    // 头一回进树早于 _Ready，那时还没核过，交给 _Ready 接；摘下再挂回时 _Ready 不再跑，在这里接回来。
    public override void _EnterTree()
    {
        if (_field is not null)
        {
            Wire();
        }
    }

    public override void _ExitTree()
    {
        if (_field is null)
        {
            return;
        }

        _summary.CloseRequested -= CloseSummary;
        _notAdvanced.CloseRequested -= CloseNotAdvanced;
        _field.UnregisterWake(this);
    }

    /// <summary>订上两个窗的按钮，把自己登记到那片地上。</summary>
    private void Wire()
    {
        _summary.CloseRequested += CloseSummary;
        _notAdvanced.CloseRequested += CloseNotAdvanced;
        _field!.RegisterWake(this);
    }

    /// <summary>睡下去。这一段还没走完时这一下不算。</summary>
    /// <param name="settle">推进一天，在淡出播完、整屏盖住的那一刻调一次。</param>
    /// <param name="text">文本表。</param>
    /// <param name="savePath">存档文件的绝对路径，写不上时写进窗里。</param>
    internal void Begin(Func<SettlementOutcome> settle, TextCatalog text, string savePath)
    {
        if (!_sequence.TryBegin())
        {
            GD.Print("[结算] 还在睡下到醒来那一段里，这一下不算");
            return;
        }

        _router.Gate.Close(GateHolder);
        Guarded(() => _curtain.PlayFadeOut(() => OnFadedOut(settle, text, savePath)));
    }

    /// <summary>
    /// 到点强制结束：关上输入，主角头顶冒一个气泡说这一句，说完再暗下去；整屏盖住之后先让他站到床前，再推进一天。
    /// 之后与睡下去同一段。这一段还没走完时这一下不算。
    /// </summary>
    /// <remarks>气泡露多久照 <see cref="WorldUILayout.BubbleSeconds"/>；它挂在世界空间那一层上，开着界面时停着不收。</remarks>
    /// <param name="speaker">说话的主角。</param>
    /// <param name="headOffsetY">他头顶相对脚底的纵向偏移，向上为负。</param>
    /// <param name="line">他说的那一句。</param>
    /// <param name="standAtBed">让他站到床前，在整屏盖住的那一刻、推进之前调一次。</param>
    /// <param name="settle">推进一天，紧接着调一次。</param>
    /// <param name="text">文本表。</param>
    /// <param name="savePath">存档文件的绝对路径，写不上时写进窗里。</param>
    internal void BeginForcedEnd(
        Node2D speaker, float headOffsetY, string line, Action standAtBed, Func<SettlementOutcome> settle, TextCatalog text,
        string savePath)
    {
        if (!_sequence.TryBeginSpeaking())
        {
            GD.Print("[结算] 还在睡下到醒来那一段里，到点这一下不算");
            return;
        }

        _router.Gate.Close(GateHolder);
        Guarded(() =>
        {
            var box = _art.WorldBubble ?? throw new InvalidOperationException(
                $"{nameof(SleepPresentation)}（节点 {Name}）的素材资源里少了 world/bubble —— 应当已在核素材资源时报过");
            var tail = _art.WorldBubbleTail ?? throw new InvalidOperationException(
                $"{nameof(SleepPresentation)}（节点 {Name}）的素材资源里少了 world/bubble_tail —— 应当已在核素材资源时报过");
            var bubble = new SpeechBubble(
                box, tail, speaker, headOffsetY, line, WorldUILayout.BubbleSeconds, () => OnSpoken(standAtBed, settle, text, savePath));
            _ui.LayerOf(UILayer.WorldSpace).AddChild(bubble);
        });
    }

    /// <summary>
    /// 画面已经由别处盖住了：人在城区里到点，换图那一方盖上那张图的遮罩、把人带回基地站在回家点上（<see cref="Maps.MapTravel"/>）。
    /// 这里接着推进一天，再揭开基地的遮罩、弹窗，与睡下去的后半段同一段。这一段还没走完时这一下不算。
    /// </summary>
    /// <remarks>基地的遮罩揭开时第一帧就是盖着的，所以挂回基地、推进一天之间画面不会亮一下。</remarks>
    internal void BeginCovered(Func<SettlementOutcome> settle, TextCatalog text, string savePath)
    {
        if (!_sequence.TryBegin())
        {
            GD.Print("[结算] 还在睡下到醒来那一段里，到点这一下不算");
            return;
        }

        _router.Gate.Close(GateHolder);
        OnFadedOut(settle, text, savePath);
    }

    private void OnSpoken(Action standAtBed, Func<SettlementOutcome> settle, TextCatalog text, string savePath) => Guarded(() =>
    {
        _sequence.SpeakingFinished();
        _curtain.PlayFadeOut(() => OnFadedOut(
            () =>
            {
                standAtBed();
                return settle();
            },
            text,
            savePath));
    });

    private void OnFadedOut(Func<SettlementOutcome> settle, TextCatalog text, string savePath) => Guarded(() =>
    {
        _sequence.FadeOutFinished();
        var report = WakeReport.For(settle(), text, savePath);
        _curtain.PlayFadeIn(() => OnFadedIn(report, text));
    });

    private void OnFadedIn(WakeReport report, TextCatalog text) => Guarded(() =>
    {
        _sequence.FadeInFinished();
        _router.Gate.Reopen(GateHolder);

        var dialog = report.Advanced ? _summary : _notAdvanced;
        dialog.Fill(report.Title, report.Lines, text);
        _ui.Open(dialog.Surface);
        dialog.OnOpened();
    });

    /// <summary>这一段里哪一下出了缺陷：撤掉遮罩、交回输入、回到醒着，再照常抛出去。</summary>
    /// <remarks>不撤的话画面一直盖着、输入一直关着，而报错那一条被盖在下面，看起来像卡死。</remarks>
    private void Guarded(Action step)
    {
        try
        {
            step();
        }
        catch
        {
            _sequence.Abort();
            if (_router.Gate.Holders.Contains(GateHolder))
            {
                _router.Gate.Reopen(GateHolder);
            }

            _curtain.Abort();
            throw;
        }
    }

    private void CloseSummary() => _ui.Close(_summary.Surface);

    private void CloseNotAdvanced() => _ui.Close(_notAdvanced.Surface);

    private InvalidOperationException Missing(string exportName, string what) =>
        new($"{nameof(SleepPresentation)}（节点 {Name}）的 {exportName} 没接上 —— 它要的是{what}");
}
