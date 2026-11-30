namespace Tinderhearth.Rules.Combat;

/// <summary>委托的类型（工作区根 desc/战斗规则.md 的「委托」）。</summary>
/// <remarks>
/// 加一类要写它怎么算达成、战斗区域怎么往回报进度，所以它是代码里的一张表，不是数据（设计仓 design/任务系统.md 的
/// 「任务实例的字段：模板里写的，与上板那天定的」一节）。采集资源与探索区域两类还没有，归设计仓台账 GP-41。
/// </remarks>
public enum CommissionType
{
    /// <summary>清理区域：清掉那块战斗区域里标成目标的那几个，不用清空全部敌人。</summary>
    ClearArea,
}
