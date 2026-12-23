namespace Tinderhearth.Rules.UI;

/// <summary>此刻在冒哪一种、从什么时候起，与刚换下去的那一种在什么时候停止新冒；没有的是 <c>null</c>。</summary>
/// <param name="Current">在冒的那一种。</param>
/// <param name="CurrentSince">它从战斗时钟的第几秒起冒。</param>
/// <param name="Previous">刚换下去的那一种：不再新冒，已经冒出来的照常飘完。</param>
/// <param name="PreviousStoppedAt">它在第几秒停止新冒。</param>
public readonly record struct StatusLookTurn(string? Current, double CurrentSince, string? Previous, double PreviousStoppedAt);

/// <summary>
/// 一个人身上同时挂着几种冒粒子的状态时，一次只冒一种，到点换下一种；新挂上的那种先插进来冒一轮
/// （工作区根 desc/战斗规则.md 的「状态在身上的样子」）。
/// </summary>
/// <remarks>
/// 时间用战斗时钟：暂停时不走、倍速时走得快，由调用方每一帧给。只挂一种时一直冒它。解除了的那一种也照换下去算，
/// 冒出来的飘完；倒下了由调用方 <see cref="Clear"/>，全收。
/// </remarks>
public sealed class StatusLookRotation
{
    private readonly List<string> _order = [];
    private StatusLookTurn _turn;

    /// <param name="rotateSeconds">隔几秒换下一种，要为正。</param>
    public StatusLookRotation(double rotateSeconds)
    {
        RotateSeconds = double.IsFinite(rotateSeconds) && rotateSeconds > 0
            ? rotateSeconds
            : throw new ArgumentOutOfRangeException(nameof(rotateSeconds), $"隔几秒换下一种要为正，实际 {rotateSeconds}");
    }

    /// <summary>隔几秒换下一种。</summary>
    public double RotateSeconds { get; }

    /// <summary>照他此刻挂着的、冒粒子的那几种（挂上的先后）与此刻的战斗时钟，定这会儿冒哪一种。</summary>
    /// <param name="held">挂着的、配了样子的那几种，照挂上的先后。</param>
    /// <param name="now">战斗时钟的第几秒，不往回走。</param>
    public StatusLookTurn Update(IReadOnlyList<string> held, double now)
    {
        ArgumentNullException.ThrowIfNull(held);
        var added = held.Where(id => !_order.Contains(id)).ToList();
        _order.RemoveAll(id => !held.Contains(id));
        foreach (var id in added)
        {
            // 插在正在冒的那一种后面：它冒完这一轮，接着照原来的先后往下轮。
            var at = _turn.Current is { } current && _order.IndexOf(current) is var index and >= 0 ? index + 1 : _order.Count;
            _order.Insert(at, id);
        }

        if (added.Count > 0)
        {
            SwitchTo(added[^1], now);
        }
        else if (_turn.Current is { } current && !_order.Contains(current))
        {
            SwitchTo(_order.Count > 0 ? _order[0] : null, now);
        }
        else if (_turn.Current is { } shown && _order.Count > 1 && now - _turn.CurrentSince >= RotateSeconds)
        {
            SwitchTo(_order[(_order.IndexOf(shown) + 1) % _order.Count], now);
        }
        else if (_turn.Current is null && _order.Count > 0)
        {
            SwitchTo(_order[0], now);
        }

        return _turn;
    }

    /// <summary>全收：他倒下了。正在冒的与刚换下去的都不再画。</summary>
    public void Clear()
    {
        _order.Clear();
        _turn = default;
    }

    private void SwitchTo(string? next, double now)
    {
        _turn = _turn.Current is { } current && current != next
            ? new StatusLookTurn(next, now, current, now)
            : _turn with { Current = next, CurrentSince = next is null ? 0 : now };
    }
}
