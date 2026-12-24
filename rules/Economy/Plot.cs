namespace Tinderhearth.Rules.Economy;

/// <summary>基地上一格地：开荒与种植共用的那台状态机。</summary>
/// <remarks>
/// 状态、流转、浇水那两个量、变异与荒置退化的说明在设计仓 design/地块系统.md。它只算到
/// 「收上来几件、是不是变异的那一株」—— 归属、付酬与入库都走生产系统那条管道，这里不碰容器，也不碰品质。
///
/// 它只存作物的标识，不存作物的定义。定义是数据文件里的内容、会被 mod 换掉，所以按天推进与
/// 收获都要调用方把当前那份 <see cref="CropDefinition"/> 传进来。传错一种作物会当场报错，不会
/// 按错的天数悄悄长下去。
///
/// 动作一律返回 <c>bool</c> 而不抛异常：状态不对是玩家碰得到的正常结果（他对着一片没锄的地按
/// 了播种），不是缺陷。抛异常只留给「调用方传错了作物定义」这类真缺陷。
/// </remarks>
public sealed class Plot
{
    /// <summary>造一格地。只许从没有作物的那几个状态起步，有作物的状态必须经过播种。</summary>
    /// <remarks>
    /// 开局没有锄好的地，第一天由玩家自己挑地方锄（工作区根 desc/经营规则.md 的「开局」）。
    /// 构造照样容得下 <see cref="PlotState.Tilled"/>：起步填哪一种由场景回答，调试与测试要从已锄起步。
    /// </remarks>
    public Plot(PlotState initial = PlotState.Uncleared)
    {
        State = initial switch
        {
            PlotState.Uncleared or PlotState.Cleared or PlotState.Tilled => initial,
            _ => throw new ArgumentOutOfRangeException(
                nameof(initial),
                $"一格地只能从 {PlotState.Uncleared}、{PlotState.Cleared} 或 {PlotState.Tilled} 起步，"
                    + $"实际 {initial} —— 带作物的状态必须经过播种，否则作物标识与阶段都是空的"),
        };
    }

    /// <summary>这一格此刻的状态。要做的是哪一样照它推（<see cref="PlotWorks.Of"/>）。</summary>
    /// <remarks>
    /// 那一样不另开一个属性：这里每一个公开属性都要进存档，有测试盯着（<c>tests/Economy/WorldShardsTests.cs</c>），
    /// 推得出来的东西放进来，那条测试就要另开例外。
    /// </remarks>
    public PlotState State { get; private set; }

    /// <summary>地里那种作物的标识；没有作物时为 <c>null</c>。</summary>
    /// <remarks>枯死之后它仍然留着 —— 显示层要靠它知道该画哪一种作物的枯死图。</remarks>
    public string? CropId { get; private set; }

    /// <summary>当前在第几个生长阶段（0 起）。</summary>
    public int Stage { get; private set; }

    /// <summary>在当前这一阶段已经过了几天。</summary>
    /// <remarks>
    /// 存「当前是第几阶段，加上这一阶段过了几天」而不是「从播种起过了几天」：后者在循环收获
    /// 退回中途某一阶段时要反算一次，而反算错了不报错，只表现为这一茬长得不对。
    /// </remarks>
    public int DaysInStage { get; private set; }

    /// <summary>今天浇过了吗。每天结算时清掉，所以湿的表现每天早上回到干。</summary>
    public bool WateredToday { get; private set; }

    /// <summary>这一茬累计浇过几天。每次收获清零。</summary>
    public int WateredDaysThisCrop { get; private set; }

    /// <summary>这一茬实际经过了几天。它是产量系数的分母。</summary>
    /// <remarks>第一茬从播种算起，之后每茬从上一次收获算起。到了待收就不再涨。</remarks>
    public int DaysThisCrop { get; private set; }

    /// <summary>已锄且空着连续多少天了。有作物的那几格不计时。</summary>
    public int DaysFallow { get; private set; }

    /// <summary>这一株长成时掷中变异了吗。只在待收那一态为真。</summary>
    /// <remarks>
    /// 它是掷出来的，所以存下来、读的时候不重算 —— 重算一次就是重掷一次。收获、换季枯死与清掉枯株都清掉它，
    /// 能反复收的作物下一次长成重掷。存什么的理由在设计仓 design/地块系统.md 的「一格存什么」一节。
    /// </remarks>
    public bool Mutated { get; private set; }

    /// <summary>复制一份。每日结算在世界状态的副本上跑，所以每一格都要复制得出来。</summary>
    /// <remarks>
    /// 字段全是值类型与字符串，浅拷贝就是整份拷贝，有测试盯着这一点。往这里加一个会变的引用类型字段时，
    /// 那条测试会失败，这里要改成逐项复制。
    /// </remarks>
    public Plot Clone() => (Plot)MemberwiseClone();

    /// <summary>这一格存档里记的那几项。</summary>
    public PlotRecord ToRecord() => new(
        State: State,
        CropId: CropId,
        Stage: Stage,
        DaysInStage: DaysInStage,
        WateredToday: WateredToday,
        WateredDaysThisCrop: WateredDaysThisCrop,
        DaysThisCrop: DaysThisCrop,
        DaysFallow: DaysFallow,
        Mutated: Mutated);

    /// <summary>按存档里记的那几项恢复一格地。几项彼此矛盾时当场拒绝，问题一次列全。</summary>
    /// <param name="record">存档里记的那几项。</param>
    /// <param name="crop">那一格里那种作物的定义；没有作物、或者按标识找不到时传 <c>null</c>。</param>
    public static Plot Restore(PlotRecord record, CropDefinition? crop)
    {
        var problems = Problems(record, crop);
        if (problems.Count > 0)
        {
            throw new InvalidDataException(string.Join("；", problems));
        }

        return new Plot
        {
            State = record.State,
            CropId = record.CropId,
            Stage = record.Stage,
            DaysInStage = record.DaysInStage,
            WateredToday = record.WateredToday,
            WateredDaysThisCrop = record.WateredDaysThisCrop,
            DaysThisCrop = record.DaysThisCrop,
            DaysFallow = record.DaysFallow,
            Mutated = record.Mutated,
        };
    }

    /// <summary>存档里记的那几项彼此矛盾的地方；一处都没有时为空。</summary>
    /// <remarks>
    /// 每一条都是这台状态机自己走不出来的组合。只拦这些、不拦得更严：拦得比状态机还严，一份正常走出来的存档
    /// 就会被拒，而那等于丢档。
    /// </remarks>
    public static IReadOnlyList<string> Problems(PlotRecord r, CropDefinition? crop)
    {
        if (!Enum.IsDefined(r.State))
        {
            return [$"没有 {r.State} 这个状态"];
        }

        var hasCrop = r.State is PlotState.Planted or PlotState.Harvestable or PlotState.Withered;
        var countsZero = r.Stage == 0 && r.DaysInStage == 0 && r.DaysThisCrop == 0 && r.WateredDaysThisCrop == 0;
        var rules = new (bool Broken, string What)[]
        {
            (r.Stage < 0 || r.DaysInStage < 0 || r.WateredDaysThisCrop < 0 || r.DaysThisCrop < 0 || r.DaysFallow < 0,
                "计数不许为负"),
            (!hasCrop && r.CropId is not null, $"{r.State} 没有作物，却带着作物标识 {r.CropId}"),
            (!hasCrop && !countsZero, $"{r.State} 没有作物，这一茬的计数却不是零"),
            (!hasCrop && r.WateredToday, $"{r.State} 没有作物，却记着今天浇过"),
            (r.State != PlotState.Tilled && r.DaysFallow != 0, $"只有已锄的空地计荒置天数，{r.State} 却记着 {r.DaysFallow} 天"),
            (hasCrop && r.CropId is null, $"{r.State} 要有作物标识"),
            (hasCrop && r.CropId is not null && crop is null, $"作物标识 {r.CropId} 在作物定义里找不到"),
            (hasCrop && crop is not null && crop.Id != r.CropId, $"作物标识是 {r.CropId}，交进来的定义却是 {crop?.Id}"),
            (r.Mutated && r.State != PlotState.Harvestable, $"「变异」只在待收时为真，{r.State} 却记着变异"),
            (r.State == PlotState.Planted && crop is not null && r.Stage >= crop.RipeStage,
                $"在长的作物停在第 {r.Stage} 阶段，可 {crop?.Id} 到第 {crop?.RipeStage} 阶段就成熟了"),
            (r.State == PlotState.Harvestable && crop is not null && r.Stage != crop.RipeStage,
                $"待收的作物应停在成熟那一阶段（{crop?.Id} 是第 {crop?.RipeStage} 阶段），实际第 {r.Stage} 阶段"),
            (r.State == PlotState.Withered && !countsZero, "枯死的那一株这一茬的计数却不是零"),
        };

        return [.. rules.Where(rule => rule.Broken).Select(rule => rule.What)];
    }

    /// <summary>清掉石头、树木与杂草。</summary>
    public bool Clear()
    {
        if (State != PlotState.Uncleared)
        {
            return false;
        }

        State = PlotState.Cleared;
        return true;
    }

    /// <summary>锄开。这是播种之前独立的一步，不与清理合并。</summary>
    public bool Till()
    {
        if (State != PlotState.Cleared)
        {
            return false;
        }

        State = PlotState.Tilled;
        DaysFallow = 0;
        return true;
    }

    /// <summary>播种。只有已锄的地能种，可耕的格子会被拒。</summary>
    public bool Plant(CropDefinition crop)
    {
        ArgumentNullException.ThrowIfNull(crop);

        if (State != PlotState.Tilled)
        {
            return false;
        }

        State = PlotState.Planted;
        CropId = crop.Id;
        Stage = 0;
        ResetCropCycle();
        return true;
    }

    /// <summary>浇水。只有正在长的作物浇得上。</summary>
    /// <remarks>
    /// 空地与待收的地都浇不上：湿的状态每天早上重置，而分母在作物成熟那一刻就定住了，对它们
    /// 浇水不改变任何结果。放开一个没有后果的动作等于让玩家白花时间。
    ///
    /// 浇水当场就把累计加 1，所以每日结算只需清掉当天那个标记，清在那一步的哪个位置都不影响
    /// 结果。同一天浇第二次不重复计数。
    /// </remarks>
    public bool Water()
    {
        if (State != PlotState.Planted || WateredToday)
        {
            return false;
        }

        WateredToday = true;
        WateredDaysThisCrop++;
        return true;
    }

    /// <summary>先算：这一格现在收的话收上来什么。不改这一格。</summary>
    /// <param name="crop">这一格里那种作物的定义。</param>
    /// <param name="rule">算收几件要用的那几个量，由调用方给，本层没有默认值。</param>
    /// <param name="harvest">收上来什么；不是待收时是 0 件、不变异。</param>
    /// <remarks>
    /// 收成要先放进背包、放得下才动这一格（设计仓 design/背包系统.md 的「满了怎么办」
    /// 一节：拒绝不许吞掉世界状态），所以算与改拆成两半。算的这一半没有副作用：变异那一位在长成那一下已经掷定，件数由浇水记录算出来。
    /// <see cref="TryHarvest"/> 算的就是这一份，两处条件不会分叉。
    ///
    /// 件数一律是整数、而且至少 1 件。玩家看到的不能是「收了 5.4 颗」，也不能是「收了 0 颗」。
    /// 变了的那一株件数照常按浇水算，与没变的同一套：变异改的是收上来是哪一种，不是件数。
    /// </remarks>
    public bool PeekHarvest(CropDefinition crop, HarvestYieldRule rule, out HarvestResult harvest)
    {
        ArgumentNullException.ThrowIfNull(crop);
        ArgumentNullException.ThrowIfNull(rule);
        RequireMatchingCrop(crop);

        harvest = State == PlotState.Harvestable ? new HarvestResult(YieldCount(rule), Mutated) : default;
        return State == PlotState.Harvestable;
    }

    /// <summary>收获。一次性作物收完回到已锄，循环作物退回它声明的那一阶段。</summary>
    /// <param name="crop">这一格里那种作物的定义。</param>
    /// <param name="rule">算收几件要用的那几个量，由调用方给，本层没有默认值。</param>
    /// <param name="harvest">收上来什么；没收成时是 0 件、不变异。与收之前 <see cref="PeekHarvest"/> 算出来的是同一份。</param>
    public bool TryHarvest(CropDefinition crop, HarvestYieldRule rule, out HarvestResult harvest)
    {
        if (!PeekHarvest(crop, rule, out harvest))
        {
            return false;
        }

        if (crop.RegrowFromStage is int back)
        {
            State = PlotState.Planted;
            Stage = back;
        }
        else
        {
            State = PlotState.Tilled;
            CropId = null;
            Stage = 0;
        }

        ResetCropCycle();
        return true;
    }

    /// <summary>清掉枯株。这一次清理不产任何材料、也不耗精力，与开荒那次清理是两件事。</summary>
    public bool ClearWithered()
    {
        if (State != PlotState.Withered)
        {
            return false;
        }

        State = PlotState.Tilled;
        CropId = null;
        Stage = 0;
        ResetCropCycle();
        return true;
    }

    /// <summary>换季那一步：新季节不在这种作物声明的列表里就枯死。</summary>
    /// <remarks>
    /// 它必须排在 <see cref="AdvanceDay"/> 之前，因为每日结算里季节更替就排在作物生长之前。
    /// 反了的话，换季那天的作物会先白长一天再枯死。
    ///
    /// 一条规则覆盖单季、跨季与全年，所以这里没有「是不是跨季」那种分支。
    /// </remarks>
    public void ApplySeasonChange(CropDefinition? crop, Season newSeason)
    {
        if (State is not (PlotState.Planted or PlotState.Harvestable))
        {
            return;
        }

        RequireCropForGrowth(crop);
        if (crop!.Seasons.Contains(newSeason))
        {
            return;
        }

        // 这几个量这里逐个写，不走 ResetCropCycle：那个方法会清掉 WateredToday，而枯死只结束
        // 作物、不动土，当天浇过的土该照旧是湿的。理由见 ResetCropCycle。
        State = PlotState.Withered;
        Stage = 0;
        DaysInStage = 0;
        DaysThisCrop = 0;
        WateredDaysThisCrop = 0;
        Mutated = false;
    }

    /// <summary>按天推进一天：生长（长成那一下掷一次变异）、荒置计时，最后清掉当天那个浇水标记。</summary>
    /// <param name="crop">这一格里那种作物的定义；空地传 <c>null</c>。</param>
    /// <param name="fallowRevertDays">已锄的空格荒置几天退回可耕。这个天数还没定、要实机试，本层不带默认值。</param>
    /// <param name="rollMutation">掷一次变异，中了返回 <c>true</c>。只在这一晚长成时调一次，别的晚上一次都不调。</param>
    /// <remarks>
    /// 这几件事都在每日结算「作物生长与枯死结算」那一步之内，不新增结算步骤 —— 那串步序一步
    /// 不增，而它们都属于「地块上的东西按天推进」。
    ///
    /// 随机源由调用方给，本层只收「这一次中没中」，所以测试可以注入成必中、必不中或数次数。几率怎么算在
    /// <see cref="MutationChanceRule"/>，那是调用方掷之前的事。
    /// </remarks>
    public void AdvanceDay(CropDefinition? crop, int fallowRevertDays, Func<bool> rollMutation)
    {
        ArgumentNullException.ThrowIfNull(rollMutation);
        if (fallowRevertDays < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fallowRevertDays),
                $"荒置退化天数必须至少 1，实际 {fallowRevertDays}（缺配置也会得到 0）");
        }

        switch (State)
        {
            case PlotState.Planted:
                RequireCropForGrowth(crop);
                Grow(crop!, rollMutation);
                break;

            case PlotState.Tilled:
                DaysFallow++;
                if (DaysFallow >= fallowRevertDays)
                {
                    State = PlotState.Cleared;
                    DaysFallow = 0;
                }

                break;

            default:
                // 未清理、可耕、待收与待清都不按天走：前两个没有可推进的东西，
                // 后两个在等玩家动手（收或清），替他计时只会把「放着不管」变成惩罚。
                break;
        }

        WateredToday = false;
    }

    /// <summary>把「这一茬」的那几个计数清零：播种、收获、清枯株三处共用。</summary>
    /// <remarks>
    /// 抽成一处是因为这几个量原先在三个方法里各写一遍，而漏掉一个不报错。<see cref="ClearWithered"/>
    /// 就漏过 <see cref="WateredToday"/>：浇过水的作物换季枯死、当天清掉枯株，会留下一格空地却
    /// 带着「今天浇过」，于是显示层把它画成湿土。
    ///
    /// 要守住的是「没有作物的已锄地绝不带着浇水标记」。空地本来就浇不上水
    /// （见 <see cref="Water"/>），这个标记留在那里只会骗显示层。
    ///
    /// <see cref="ApplySeasonChange"/> 刻意不用它：枯死那一下只结束作物、不动土，当天浇过的
    /// 土就该是湿的。
    /// </remarks>
    private void ResetCropCycle()
    {
        DaysInStage = 0;
        DaysThisCrop = 0;
        WateredDaysThisCrop = 0;
        WateredToday = false;
        DaysFallow = 0;
        Mutated = false;
    }

    /// <summary>长一天；这一天长到成熟就是待收，并在这一下掷一次变异。</summary>
    /// <remarks>
    /// 只在长成那一下掷，不是每晚都掷：每晚都掷的话，熟了不收、多放几天就能多掷几次。待收之后
    /// <see cref="AdvanceDay"/> 不再走到这里，所以一茬只掷一次。
    /// </remarks>
    private void Grow(CropDefinition crop, Func<bool> rollMutation)
    {
        DaysInStage++;
        DaysThisCrop++;

        while (Stage < crop.RipeStage && DaysInStage >= crop.StageDays[Stage])
        {
            DaysInStage -= crop.StageDays[Stage];
            Stage++;
        }

        if (Stage >= crop.RipeStage)
        {
            State = PlotState.Harvestable;
            Mutated = rollMutation();
        }
    }

    private int YieldCount(HarvestYieldRule rule)
    {
        var denominator = Math.Max(1, DaysThisCrop);
        var raw = (double)WateredDaysThisCrop / denominator;
        var factor = Math.Clamp(raw, rule.MinWaterFactor, rule.MaxWaterFactor);
        return Math.Max(1, (int)Math.Floor(rule.BaseCount * factor));
    }

    private void RequireCropForGrowth(CropDefinition? crop)
    {
        if (crop is null)
        {
            throw new ArgumentNullException(
                nameof(crop),
                $"这一格是 {State}、作物标识是 {CropId}，推进它要把那种作物的定义传进来");
        }

        RequireMatchingCrop(crop);
    }

    private void RequireMatchingCrop(CropDefinition crop)
    {
        if (CropId is not null && CropId != crop.Id)
        {
            throw new ArgumentException(
                $"这一格种的是 {CropId}，传进来的定义是 {crop.Id}", nameof(crop));
        }
    }
}
