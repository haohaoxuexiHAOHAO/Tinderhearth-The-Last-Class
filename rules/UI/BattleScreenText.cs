using Tinderhearth.Rules.Combat;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 讨伐那一屏上的字都用哪几个文本键：左下角的日志与右下角的撤离、移动重置、结束回合几个按钮，右上角写任务目标那一句，指着左上角天气与特性那两格、左下角那个开关与倍速按钮弹的那几句，
/// 未命中时飘的那一句、没清完就撤离时那一问、
/// 收场那个窗，与战斗区域里结算那一屏最上面那一句。日志那一页里的字在 <see cref="BattleLogText"/>。
/// </summary>
/// <remarks>
/// 键写在规则层，启动时一起核文本表里有没有（代码仓 src/Startup.cs），有测试拿工程里那一份对：这一屏只在讨伐时出来，
/// 缺了一条不在这里核的话，要打一场才看得出来。
/// </remarks>
public static class BattleScreenText
{
    /// <summary>左下角打开战斗日志的那个按钮（工作区根 desc/战斗规则.md 的「画面上一直显示的」）。</summary>
    public const string LogKey = "battle.log";

    /// <summary>日志右边打开轮到的那个人的背包的那个按钮，只在战斗区域里有（工作区根 desc/战斗规则.md 的「道具」）。</summary>
    public const string BagKey = "battle.bag";

    /// <summary>讨伐里那一页背包页顶左边那一行：填是谁的背包。</summary>
    public const string BagTitleKey = "battle.bag_title";

    /// <summary>结束回合那个按钮。</summary>
    public const string EndTurnKey = "battle.endTurn";

    /// <summary>移动重置那个按钮：走错了一步，退回这一回合开始那一格（工作区根 desc/战斗规则.md 的「占回合的事」）。</summary>
    public const string ResetMoveKey = "battle.resetMove";

    /// <summary>撤离那个按钮：战斗区域里才有。</summary>
    public const string WithdrawKey = "battle.withdraw";

    /// <summary>未命中时飘的那一句。</summary>
    public const string MissKey = "battle.miss";

    /// <summary>「屏障」挡下了几点，填数：挨打时屏障挡下的那一截飘它。瞄准挂屏障的技能时头顶不写。</summary>
    public const string BlocksKey = "battle.blocks";

    /// <summary>瞄准回 HP 又回 MP 的技能时头顶写的，依次填回几点 HP 与几点 MP。</summary>
    public const string AimHealKey = "battle.aimHeal";

    /// <summary>瞄准只回 HP 的技能时头顶写的，填几点。</summary>
    public const string AimHealHpKey = "battle.aimHealHp";

    /// <summary>瞄准只回 MP 的技能时头顶写的，填几点。</summary>
    public const string AimHealMpKey = "battle.aimHealMp";

    /// <summary>要清的目标没清完就撤离时那一问：写明会丢什么。</summary>
    public const string WithdrawConfirmKey = "battle.withdrawConfirm";

    /// <summary>那一问上确认撤离的按钮。</summary>
    public const string WithdrawYesKey = "battle.withdrawYes";

    /// <summary>那一问上不撤、留在这里的按钮。</summary>
    public const string WithdrawNoKey = "battle.withdrawNo";

    /// <summary>
    /// 右上角那块羊皮纸写的那一句：任务目标，依次填这一条委托的目标那一句、已经清掉几个、一共几个要清的目标。
    /// 左上角那一块写第几轮，用的是战斗日志那一句（<see cref="BattleLogText.RoundKey"/>）。
    /// </summary>
    public const string ObjectiveKey = "battle.objective";

    /// <summary>指着左上角那一块特性那一格停一会儿弹的那一句：这一趟那一条委托的特性，填特性的名字。</summary>
    public const string TraitKey = "battle.trait";

    /// <summary>指着左上角那一块天气那一格停一会儿弹的那一句，填天气的名字。白天黑夜那一格弹那个状态的名字，不另配一句。</summary>
    public const string WeatherKey = "battle.weather";

    /// <summary>左下角那个开关指着时弹的那一句：头顶的条正显示着，点了就藏起来。</summary>
    public const string HideBarsKey = "battle.hideBars";

    /// <summary>头顶的条正藏着，点了就显示。</summary>
    public const string ShowBarsKey = "battle.showBars";

    /// <summary>技能栏上方那一行挂多了，第 9 格写的那一句，填还有几个没画（<see cref="BattleScreenLayout.StatusLineSplit"/>）。</summary>
    public const string StatusMoreKey = "battle.statusMore";

    /// <summary>
    /// 技能栏上方那一行最左边写的那一句：轮到的那个人还剩几点行动力，依次填剩下几点与每回合回满到几点
    /// （工作区根 desc/文本展示规则.md 的「讨伐那一屏上的字」）。
    /// </summary>
    public const string ActionPointsKey = "battle.actionPoints";

    /// <summary>
    /// 指着左下角的倍速按钮停一会儿弹的那一句：依次填现在那一档与点了换成的那一档叫什么（<see cref="BattleSpeeds.NameKeyOf"/>）。
    /// </summary>
    public const string SpeedHintKey = "battle.speedHint";

    /// <summary>收场那个窗：讨伐那一间屋里敌人全部死亡。</summary>
    public const string VictoryKey = "battle.victory";

    /// <summary>收场那个窗：讨伐那一间屋里烬倒下或学生全部倒下。</summary>
    public const string DefeatKey = "battle.defeat";

    /// <summary>结算那一屏最上面：战斗区域里清完目标撤离。</summary>
    public const string CompletedKey = "battle.completed";

    /// <summary>结算那一屏最上面：战斗区域里没清完就撤离。</summary>
    public const string RetreatedKey = "battle.retreated";

    /// <summary>结算那一屏最上面：战斗区域里烬倒下或学生全部倒下。</summary>
    public const string FailedKey = "battle.failed";

    /// <summary>收场那个窗上的按钮。</summary>
    public const string FinishKey = "battle.finish";

    /// <summary>这一屏用到的全部文本键。</summary>
    public static IReadOnlyList<string> TextKeys { get; } =
    [
        LogKey, BagKey, BagTitleKey, EndTurnKey, ResetMoveKey, WithdrawKey, MissKey, BlocksKey, AimHealKey, AimHealHpKey, AimHealMpKey,
        WithdrawConfirmKey, WithdrawYesKey, WithdrawNoKey, VictoryKey, DefeatKey, CompletedKey, RetreatedKey, FailedKey, FinishKey,
        ObjectiveKey, TraitKey, WeatherKey, HideBarsKey, ShowBarsKey, StatusMoreKey, ActionPointsKey, SpeedHintKey,
        .. BattleSpeeds.All.Select(BattleSpeeds.NameKeyOf),
    ];

    /// <summary>收场那个窗或结算那一屏最上面写哪一句。</summary>
    /// <param name="outcome">怎么收的场。</param>
    /// <param name="hasObjective">这一场有没有要清的目标，也就是出征进的战斗区域：那里倒下了写委托失败。</param>
    public static string TitleKeyOf(BattleOutcome outcome, bool hasObjective) => outcome switch
    {
        BattleOutcome.Victory => VictoryKey,
        BattleOutcome.Defeat => hasObjective ? FailedKey : DefeatKey,
        BattleOutcome.Completed => CompletedKey,
        BattleOutcome.Retreated => RetreatedKey,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "没见过的收场"),
    };
}
