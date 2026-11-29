namespace Tinderhearth.Rules.UI;

/// <summary>读条状态。它画在执行者身上，随角色移动。</summary>
/// <remarks>
/// 值由调用方传入，本记录只管钳制与派生。读条时长那类数值不在这里。
/// </remarks>
public sealed record CastState(bool Active, double Progress, bool Interrupted)
{
    /// <summary>读条进度，钳在 0 到 1。</summary>
    public double ClampedProgress => System.Math.Clamp(Progress, 0.0, 1.0);

    /// <summary>
    /// 读条显不显示。受击中断后就不显示 —— 这里只保证画面上停得下来，
    /// 「中断了算不算消耗物品」属于玩法实现，不在这里。
    /// </summary>
    public bool Visible => Active && !Interrupted;

    /// <summary>没有读条时的空状态。</summary>
    public static CastState Idle => new(false, 0.0, false);
}

/// <summary>头顶那根血条画多长：还剩多少 HP、上限多少。</summary>
/// <remarks>每个人头顶都有一根，敌我都一样（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。</remarks>
public sealed record HealthGauge
{
    /// <summary>坏值直接抛 —— 负血量是调用方的错，静默钳制会把它藏起来。</summary>
    public HealthGauge(int current, int max)
    {
        if (max < 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(max), max, "血量上限不能为负");
        }

        if (current < 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(current), current, "当前血量不能为负");
        }

        Current = current;
        Max = max;
    }

    /// <summary>当前血量。</summary>
    public int Current { get; }

    /// <summary>血量上限。</summary>
    public int Max { get; }

    /// <summary>血量比例，钳在 0 到 1。上限为 0 时记 0，免得除零。</summary>
    public double Ratio => Max <= 0 ? 0.0 : System.Math.Clamp((double)Current / Max, 0.0, 1.0);
}

/// <summary>
/// 世界空间 UI 的呈现开关。伤害数字默认打开，玩家可以在设置里关（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。
/// </summary>
/// <remarks>
/// 这是表现规则不是玩法数值，所以照 <see cref="CameraFeel"/> 的做法留在规则层：既不进
/// <c>data/config/game.json</c>（那是 mod 能改的内容，而 mod 不该改表现），也不进数值模型。
///
/// 它算玩家级偏好：跨存档位、不进任何存档分片、缺字段补默认值。这一层的机制在设计仓
/// design/存档系统.md 的「玩家级偏好：第三样东西，不是分片」一节。值由调用方注入。
/// </remarks>
public sealed record WorldUIOptions(bool ShowDamageNumbers = true)
{
    /// <summary>默认呈现：伤害数字开。</summary>
    public static WorldUIOptions Default => new();
}
