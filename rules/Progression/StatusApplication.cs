namespace Tinderhearth.Rules.Progression;

/// <summary>一个技能给人挂的一个状态：挂哪个、几层、持续几回合、每层的数。</summary>
/// <remarks>
/// 几层、几回合、每层的数由施加它的技能定，最多叠几层是那个状态自己的上限（工作区根 desc/状态.md 开头那两条）。
/// 每层的数是什么意思由那个状态定，例如「标记」的是闪避率每层降多少。一个状态带不止一项数，等状态落地（设计仓台账 GP-18）再改成几项。
/// </remarks>
public sealed record StatusApplication
{
    /// <summary>挂哪个状态，写状态的标识（工作区根 desc/状态.md 那一列），例如 marked。讨伐认不认得，载入时核。</summary>
    public required string StatusId
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"技能挂的状态要写一个标识，{nameof(StatusId)} 不得为空", nameof(StatusId))
            : value;
    }

    /// <summary>挂几层，至少 1。</summary>
    public required int Layers
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Layers), $"技能挂的状态的 {nameof(Layers)} 至少为 1，实际 {value}");
    }

    /// <summary>持续几回合，至少 1：持有者自己的回合结束时减 1，获得那一回合也算（工作区根 desc/状态.md 的「持续多久」）。</summary>
    public required int Turns
    {
        get;
        init => field = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Turns), $"技能挂的状态的 {nameof(Turns)} 至少为 1，实际 {value}");
    }

    /// <summary>每层的数，要为正。写小数，0.1 就是 10%。</summary>
    public required double PerLayer
    {
        get;
        init => field = double.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(PerLayer), $"技能挂的状态的 {nameof(PerLayer)} 必须为正，实际 {value}");
    }
}
