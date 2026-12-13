using Tinderhearth.Rules.Economy;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>测试用的精力配置：体质 5 的人上限 70，熬了夜少 15；亲自干活每一样照表扣几点、体力活按力量打几折都写全。</summary>
/// <remarks>
/// 都是随手挑的数，不是数值：工程里那一份配置改了，不该让任何一条用例失败。只关心某一格的用例拿 <c>with</c> 改那一格。
/// 体力活折扣取每点力量一成、最多五成，力量 1 到 3 的人各少扣一成到三成，算得出整数。
/// </remarks>
internal static class TestEnergy
{
    public static readonly EnergyConfig Config = new()
    {
        CapBase = 40,
        CapPerConstitution = 6,
        LateNightCapCut = 15,
        ClearEnergy = 10,
        TillEnergy = 8,
        PlantEnergy = 2,
        WaterEnergy = 3,
        HarvestEnergy = 5,
        PhysicalDiscountBase = 0,
        PhysicalDiscountPerStrength = 0.1,
        PhysicalDiscountMax = 0.5,
    };
}
