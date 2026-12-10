namespace Tinderhearth.Rules.Economy;

/// <summary>当前操作格这一刻是哪一格、要做哪一样。</summary>
/// <param name="Cell">当前操作格。</param>
/// <param name="Work">那一格此刻要做的那一样（<see cref="PlotWorks.Of"/>）；够不到、不在那一片地里是 <c>null</c>。</param>
public readonly record struct FieldWorkTarget(GridCell Cell, PlotWork? Work)
{
    /// <summary>那一格在那一片地里，人却够不到：按下去那一格不动，即时提示那一行写离得太远（<see cref="FieldWorkOutcome.TooFar"/>）。</summary>
    /// <remarks>这时 <see cref="Work"/> 是 <c>null</c>。只有键鼠指得到够不到的格，手柄取的是身前那一格。</remarks>
    public bool OutOfReach { get; init; }
}

/// <summary>对一格地做事那个键这一下、这一帧要做什么。</summary>
public enum FieldWorkOutcome
{
    /// <summary>什么都不做。</summary>
    None,

    /// <summary>按下那一下，点一下的那一样当场做：播、浇、收或清枯株。</summary>
    Tap,

    /// <summary>读条满了：在那一格上开荒或锄地。</summary>
    Done,

    /// <summary>按的是开荒或锄地，一格都没做成就松了手：即时提示那一行写要按住（<see cref="BaseNotices.ForHold"/>）。</summary>
    Hint,

    /// <summary>按下那一格在那一片地里，人却够不到：那一格不动，即时提示那一行写离得太远（<see cref="BaseNotices.TooFar"/>）。</summary>
    /// <remarks>键鼠上地上不画框，不写这一句，玩家按下去没反应也找不到原因。</remarks>
    TooFar,
}

/// <summary>这一下、这一帧要做的：做什么、在哪一格、哪一样。</summary>
/// <param name="Outcome">做什么；<see cref="FieldWorkOutcome.None"/> 时另两格没有意义，<see cref="FieldWorkOutcome.TooFar"/> 时哪一样没有意义。</param>
/// <param name="Cell">在哪一格做。要提示的那一下是按下的那一格。</param>
/// <param name="Work">哪一样。</param>
public readonly record struct FieldWorkStep(FieldWorkOutcome Outcome, GridCell Cell, PlotWork Work)
{
    /// <summary>什么都不做。</summary>
    public static FieldWorkStep None => default;
}

/// <summary>
/// 对一格地做事那个键的一次按住：按下那一刻定这一次做哪一样。点一下的那几样按下就做；开荒与锄地在同一格上读条，满了才做。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」：开荒、锄地按住，读条满了才算；播、浇、收、清枯株点一下。
/// 读条多长从配置读（<see cref="FieldWorkConfig"/>）。
/// <list type="bullet">
/// <item>一次按住只做一种：按下时那一格要做的是哪一样，这一次就只做那一样。按下时是点一下的那几样，按着挪到没开荒、没锄的格上也不开不锄；
/// 开荒完的那一格要做的变成了锄地，按着也不接着锄。</item>
/// <item>读条要在同一格上走满：当前操作格换了、人动了（走了、转了身），都从头算，所以边走边按着不会一路开过去、锄过去。
/// 人动了也要算：键鼠上当前操作格是指针那一格，人走着、相机跟着走时，指着的那一格也在变。
/// 够不到、不在那一片地里的格不走读条；按下那一下就够不到，写一句离得太远。</item>
/// <item>满了还按着，挪到下一格：那一格要做的是同一样就接着读条，不是就不动。</item>
/// <item>一格都没做成就松了手，即时提示那一行写要按住：点一下没开荒、没锄的格，那一格不动，玩家要知道它不是坏了。
/// 做成过一格的那一次不再提示，他已经知道要按住了。</item>
/// </list>
/// 按着时人照旧站着，劳作动作跟设计仓台账 ART-23；这里只管读条走到哪。
/// </remarks>
public sealed class FieldWorkHold
{
    private readonly FieldWorkConfig _config;

    // 这一次按住做的那一样：按下时那一格要按住的才有；按下时是点一下的、够不到的，是 null，这一次什么都不再做。
    private PlotWork? _work;

    // 正在读条的那一格；不在读条（当前操作格要做的不是这一样，或者刚做成一格）是 null。
    private GridCell? _cell;
    private GridCell _pressed;
    private bool _doneAny;

    /// <param name="config">开荒、锄地各要按住多久。</param>
    public FieldWorkHold(FieldWorkConfig config) => _config = config ?? throw new ArgumentNullException(nameof(config));

    /// <summary>那个键这会儿按着没有：按下之后、松开或打断之前。</summary>
    public bool Holding { get; private set; }

    /// <summary>读条那一圈画不画：按着开荒或锄地，当前操作格要做的正是这一样。</summary>
    public bool Reading => _cell is not null;

    /// <summary>这一格已经读了多少秒。</summary>
    public double HeldSeconds { get; private set; }

    /// <summary>读条走到哪，0 到 1；不在读条时是 0。</summary>
    public double Progress =>
        _cell is not null && _work is { } work ? Math.Clamp(HeldSeconds / _config.HoldSecondsOf(work), 0, 1) : 0;

    /// <summary>按下：定这一次做哪一样。点一下的那几样交回 <see cref="FieldWorkOutcome.Tap"/>，当场做；开荒、锄地开始读条。</summary>
    /// <param name="target">按下那一刻的当前操作格。</param>
    public FieldWorkStep Press(FieldWorkTarget target)
    {
        Reset();
        Holding = true;
        _pressed = target.Cell;
        if (target.Work is not { } work)
        {
            return target.OutOfReach ? new FieldWorkStep(FieldWorkOutcome.TooFar, target.Cell, default) : FieldWorkStep.None;
        }

        if (!work.IsHeld())
        {
            return new FieldWorkStep(FieldWorkOutcome.Tap, target.Cell, work);
        }

        _work = work;
        _cell = target.Cell;
        return FieldWorkStep.None;
    }

    /// <summary>按着又过了一帧。读条满了的那一帧交回 <see cref="FieldWorkOutcome.Done"/>，在那一格上做。</summary>
    /// <param name="target">这一帧的当前操作格。</param>
    /// <param name="moved">这一帧人动了没有：走了、转了身。动了就从头算。</param>
    /// <param name="deltaSeconds">这一帧多长，秒，不得为负。</param>
    public FieldWorkStep Hold(FieldWorkTarget target, bool moved, double deltaSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(deltaSeconds);
        RequireHolding(nameof(Hold));
        if (_work is not { } work)
        {
            return FieldWorkStep.None;
        }

        if (target.Work != work)
        {
            _cell = null;
            HeldSeconds = 0;
            return FieldWorkStep.None;
        }

        if (target.Cell != _cell)
        {
            _cell = target.Cell;
            HeldSeconds = 0;
        }

        if (moved)
        {
            HeldSeconds = 0;
            return FieldWorkStep.None;
        }

        HeldSeconds += deltaSeconds;
        if (HeldSeconds < _config.HoldSecondsOf(work))
        {
            return FieldWorkStep.None;
        }

        // 做成了这一格：它要做的变成了下一样，读条等当前操作格换到同一样的格上再起。
        _cell = null;
        HeldSeconds = 0;
        _doneAny = true;
        return new FieldWorkStep(FieldWorkOutcome.Done, target.Cell, work);
    }

    /// <summary>松开。按的是开荒或锄地、一格都没做成，交回 <see cref="FieldWorkOutcome.Hint"/>，即时提示那一行写要按住。</summary>
    public FieldWorkStep Release()
    {
        RequireHolding(nameof(Release));
        var step = _work is { } work && !_doneAny
            ? new FieldWorkStep(FieldWorkOutcome.Hint, _pressed, work)
            : FieldWorkStep.None;
        Reset();
        return step;
    }

    /// <summary>不做了、也不提示：世界停了（开了一层界面），或者换图、睡下那一段输入关了。没按着时什么都不做。</summary>
    public void Cancel() => Reset();

    private void Reset()
    {
        Holding = false;
        _work = null;
        _cell = null;
        HeldSeconds = 0;
        _doneAny = false;
    }

    private void RequireHolding(string what)
    {
        if (!Holding)
        {
            throw new InvalidOperationException($"对一格地做事那个键没按下就 {what} —— 先 {nameof(Press)}");
        }
    }
}
