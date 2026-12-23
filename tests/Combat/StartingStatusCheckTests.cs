using Tinderhearth.Rules.Combat;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 站位上配的开打时挂着的状态：哪几条填得不对一次全报，说清是哪个站位的第几条、哪一格、填的是什么；全对就照先后换成挂状态的那一份。
/// </summary>
public class StartingStatusCheckTests
{
    [Fact]
    public void 填对了没有一处不对_照先后换成挂状态的那一份()
    {
        StartingStatusEntry[] entries = [new(CombatStatusIds.Burn, 5, 10, 3), new(CombatStatusIds.Marked, 1, 3, 0.1)];

        Assert.Empty(StartingStatusCheck.Problems("EnemyA", entries));
        var applied = StartingStatusCheck.Applications(entries);

        Assert.Equal(
            [(CombatStatusIds.Burn, 5, 10, 3.0), (CombatStatusIds.Marked, 1, 3, 0.1)],
            applied.Select(a => (a.StatusId, a.Layers, a.Turns, a.PerLayer)));
    }

    /// <summary>空着的一条、挂不上的状态、层数与回合数小于 1、每层的数不为正：一条里有几处报几处，几条一起报。</summary>
    [Fact]
    public void 填错的一次全报_说清是哪个站位的第几条哪一格()
    {
        StartingStatusEntry?[] entries = [null, new("chill", 0, 0, 0), new(CombatStatusIds.Poison, 2, 3, double.NaN)];

        var problems = StartingStatusCheck.Problems("EnemyA", entries);

        Assert.Equal(
            [
                "站位 EnemyA 开打时挂着的状态第 1 条是空的 —— 新建一份填上，或者把这一条删掉",
                "站位 EnemyA 开打时挂着的状态第 2 条写的「chill」挂不上 —— 开打时挂得上的只有 bleed、burn、marked、paralysis、poison",
                "站位 EnemyA 开打时挂着的状态第 2 条的几层（Layers）要至少 1，现在是 0",
                "站位 EnemyA 开打时挂着的状态第 2 条的几回合（Turns）要至少 1，现在是 0",
                "站位 EnemyA 开打时挂着的状态第 2 条的每层的数（Per Layer）要为正，现在是 0",
                "站位 EnemyA 开打时挂着的状态第 3 条的每层的数（Per Layer）要为正，现在是 NaN",
            ],
            problems);
    }
}
