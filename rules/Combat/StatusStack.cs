using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Combat;

/// <summary>一个人身上一个按层数与回合数记的状态：每层的数各几层，还剩几回合。</summary>
/// <remarks>
/// 规矩在工作区根 desc/状态.md 的「叠加」「持续多久」与 desc/各类公式计算.md 的「同一个状态再获得一次时怎么叠」：
/// <list type="bullet">
/// <item>再获得一次，层数照加，到这个状态的「最多叠加」为止；超出的那几层丢掉最弱的。</item>
/// <item>剩几回合取原来剩下的与这一次给的里长的那个，不相加；叠满之后再获得也照样刷新。</item>
/// <item>效果 = 第 1 层 + 第 2 层 × r + 第 3 层 × r² + …，r 是战斗配置里的折算比例；几层的数不一样时先按强弱排，最强的是第 1 层。</item>
/// <item>剩几回合在持有者自己的回合结束时减 1，到 0 解除，由 <see cref="Combatant"/> 数。</item>
/// </list>
/// 每层的数越大越强：现在认得的「标记」是降多少闪避率，降得多的就强。
/// </remarks>
public sealed class StatusStack
{
    // 每层的数各几层，从强到弱；同一个数只有一组。
    private readonly List<(double PerLayer, int Layers)> _groups = [];

    internal StatusStack(string statusId)
    {
        StatusId = statusId;
    }

    /// <summary>是哪一个状态。</summary>
    public string StatusId { get; }

    /// <summary>一共几层。</summary>
    public int Layers => _groups.Sum(g => g.Layers);

    /// <summary>还剩几回合。</summary>
    public int TurnsLeft { get; private set; }

    /// <summary>身上这几层一共算多少，见 <see cref="Combine"/>。</summary>
    /// <param name="ratio">折算比例，在 0 到 1 之间、不含 0，战斗配置里那一格。</param>
    public double Effect(double ratio) => Combine(_groups.SelectMany(g => Enumerable.Repeat(g.PerLayer, g.Layers)), ratio);

    /// <summary>
    /// 几层一共算多少：先按强弱排，最强的是第 1 层；第 1 层全算，第 2 层乘 <paramref name="ratio"/>，第 3 层乘它的平方……
    /// </summary>
    /// <param name="layers">每一层的数，先后不限。</param>
    /// <param name="ratio">折算比例，在 0 到 1 之间、不含 0，战斗配置里那一格。</param>
    public static double Combine(IEnumerable<double> layers, double ratio)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (!(double.IsFinite(ratio) && ratio is > 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), $"折算比例要在 0 到 1 之间、不含 0，实际 {ratio}");
        }

        var total = 0.0;
        var weight = 1.0;
        foreach (var layer in layers.OrderDescending())
        {
            total += layer * weight;
            weight *= ratio;
        }

        return total;
    }

    /// <summary>再获得一次：层数照加、到上限为止，剩几回合取长的那个。</summary>
    /// <param name="application">这一次给的几层、几回合、每层的数。</param>
    /// <param name="maxLayers">这个状态最多叠几层，至少 1。</param>
    internal void Add(StatusApplication application, int maxLayers)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLayers, 1);
        if (application.StatusId != StatusId)
        {
            throw new ArgumentException($"给「{StatusId}」叠的是「{application.StatusId}」", nameof(application));
        }

        var at = _groups.FindIndex(g => g.PerLayer == application.PerLayer);
        if (at >= 0)
        {
            _groups[at] = (application.PerLayer, _groups[at].Layers + application.Layers);
        }
        else
        {
            _groups.Add((application.PerLayer, application.Layers));
            _groups.Sort((a, b) => b.PerLayer.CompareTo(a.PerLayer));
        }

        // 超出上限的那几层从最弱的一组扣起。
        for (var over = Layers - maxLayers; over > 0;)
        {
            var (perLayer, layers) = _groups[^1];
            var dropped = Math.Min(over, layers);
            over -= dropped;
            if (dropped == layers)
            {
                _groups.RemoveAt(_groups.Count - 1);
            }
            else
            {
                _groups[^1] = (perLayer, layers - dropped);
            }
        }

        TurnsLeft = Math.Max(TurnsLeft, application.Turns);
    }

    /// <summary>持有者自己的回合结束：剩几回合减 1。减到 0 交回 <c>true</c>，由持有者解除它。</summary>
    internal bool EndOfHoldersTurn()
    {
        TurnsLeft--;
        return TurnsLeft <= 0;
    }
}
