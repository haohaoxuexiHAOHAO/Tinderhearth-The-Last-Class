using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Economy;

/// <summary>主角亲自干地里的活，花的是他自己的精力：做成那一下照表扣，扣到 0 为止；剩 0 时要扣精力的那几样做不了。</summary>
/// <remarks>
/// 只有出征事先查精力够不够，亲自干活不查：还剩精力就做得了，这一下扣到 0 为止；精力用光就干不了活
/// （工作区根 desc/经营规则.md 的「精力」与「主角亲自干活」）。每一样扣几点在 <see cref="EnergyConfig.WorkCostOf"/>。
///
/// 扣在这一下做成的时候：被拒的那一下不扣，开荒、锄地读条满了才扣。所以调用方动手之前先问做不做得了
/// （<see cref="HasEnergyFor"/>），做成了再扣（<see cref="Pay"/>）。
/// </remarks>
public static class HandWork
{
    /// <summary>主角还剩的精力做不做得了这一样：要扣精力的那几样剩 0 就做不了；清枯株不扣，剩 0 也照做。</summary>
    /// <param name="work">要做的是哪一样。</param>
    /// <param name="world">现在算数的那一份世界。</param>
    /// <param name="protagonist">主角的角色定义：他的力量与体质是这上面的加上他分进去的（<see cref="WorldState.AttributesOf"/>）。</param>
    /// <param name="config">精力那一份配置。</param>
    public static bool HasEnergyFor(PlotWork work, WorldState world, CharacterDefinition protagonist, EnergyConfig config)
    {
        ArgumentNullException.ThrowIfNull(world);
        RequireProtagonist(protagonist);
        ArgumentNullException.ThrowIfNull(config);
        return config.WorkCostOf(work, world.AttributesOf(protagonist)) == 0 || world.EnergyLeftOf(protagonist, config) > 0;
    }

    /// <summary>这一样做成了：扣主角这一下的精力，不够就扣到 0 为止。返回真扣了几点。</summary>
    /// <param name="work">做成的是哪一样。</param>
    /// <param name="world">现在算数的那一份世界。</param>
    /// <param name="protagonist">主角的角色定义。</param>
    /// <param name="config">精力那一份配置。</param>
    public static int Pay(PlotWork work, WorldState world, CharacterDefinition protagonist, EnergyConfig config)
    {
        ArgumentNullException.ThrowIfNull(world);
        RequireProtagonist(protagonist);
        ArgumentNullException.ThrowIfNull(config);
        return world.SpendEnergyUpTo(protagonist, config.WorkCostOf(work, world.AttributesOf(protagonist)), config);
    }

    /// <summary>交进来的要是主角：学生干活走派工那一套，扣法不一样。</summary>
    private static void RequireProtagonist(CharacterDefinition protagonist)
    {
        ArgumentNullException.ThrowIfNull(protagonist);
        if (protagonist.Id != CharacterDefinition.ProtagonistId)
        {
            throw new ArgumentException(
                $"亲自干活的是主角「{CharacterDefinition.ProtagonistId}」，交进来的是「{protagonist.Id}」", nameof(protagonist));
        }
    }
}
