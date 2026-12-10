using System.Globalization;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.Rules.Economy;

/// <summary>基地里一个动作被拒时，即时提示那一行写什么：每一种被拒各一条文本键，不合成一句「不能」。</summary>
/// <remarks>
/// 几种被拒的补救办法不一样（播种那三种的分别写在 <see cref="PlantResult"/> 上），合成一句之后玩家不知道该换格子、
/// 换东西还是先锄地。字在代码仓 data/text/ 下的文本表里，这里只有键；有一条测试核工程里那一份一条不缺。
/// </remarks>
public static class BaseNotices
{
    /// <summary>手上那一格是空的。</summary>
    public const string SowNothingSelectedKey = "ui.notice.sow_nothing_selected";

    /// <summary>手上拿着的不是种子（比如收上来的菜）。</summary>
    public const string SowNotASeedKey = "ui.notice.sow_not_a_seed";

    /// <summary>这一格不是锄好的空地。</summary>
    /// <remarks>动作按格子状态派发，已锄的格才派到播种，所以游戏里到不了这一条（见 <see cref="Planting.TryPlant"/>）；规则层答得出它，这里也给它一句。</remarks>
    public const string SowCellNotReadyKey = "ui.notice.sow_cell_not_ready";

    /// <summary>收上来的东西背包放不下：一格空的都没有，那一株留在地里。</summary>
    public const string HarvestBagFullKey = "ui.notice.harvest_bag_full";

    /// <summary>收上来的东西背包放不下：有空格却凑不出放得下它的一块，那一株留在地里，挪一挪就放得下。</summary>
    public const string HarvestNoRoomForSizeKey = "ui.notice.harvest_no_room_for_size";

    /// <summary>开发期调试键那一批种子背包放不下，整批没放进去。</summary>
    public const string SeedBatchBagFullKey = "ui.notice.seed_batch_bag_full";

    /// <summary>开发期调试键给的那一件大东西背包放不下：一格空的都没有。</summary>
    public const string BigItemBagFullKey = "ui.notice.big_item_bag_full";

    /// <summary>开发期调试键给的那一件大东西背包放不下：有空格却凑不出放得下它的一块，挪一挪就放得下。</summary>
    public const string BigItemNoRoomForSizeKey = "ui.notice.big_item_no_room_for_size";

    /// <summary>点一下没开荒的格：开荒要按住。键鼠上用这一句，填按住的那个键。</summary>
    public const string HoldToClearKey = "ui.notice.hold_to_clear";

    /// <summary>点一下开过还没锄的格：锄地要按住。键鼠上用这一句，填按住的那个键。</summary>
    public const string HoldToTillKey = "ui.notice.hold_to_till";

    /// <summary>开荒要按住，用手柄时那一句：不写键，理由同按键提示（<see cref="InteractPrompt.ShowsKey"/>）。</summary>
    /// <remarks>另起一句，不拿键鼠那一句填一个空的键名：别的语言里空出来的那一格会留下多的空格。</remarks>
    public const string HoldToClearPadKey = "ui.notice.hold_to_clear_pad";

    /// <summary>锄地要按住，用手柄时那一句：不写键。</summary>
    public const string HoldToTillPadKey = "ui.notice.hold_to_till_pad";

    /// <summary>指着那一片地里的一格按下去，人却够不到：走近一点再按。</summary>
    /// <remarks>
    /// 键鼠上地上不画框（设计仓 design/界面系统.md 的「当前操作格」一节），不写这一句，玩家按下去没反应也找不到原因。
    /// 手柄取的是身前那一格，指不到够不到的格，所以只有一句。
    /// </remarks>
    public const string TooFarKey = "ui.notice.too_far";

    /// <summary>上面那几条键，给核文本表用。</summary>
    public static readonly IReadOnlyList<string> TextKeys =
    [
        SowNothingSelectedKey, SowNotASeedKey, SowCellNotReadyKey, HarvestBagFullKey, HarvestNoRoomForSizeKey,
        SeedBatchBagFullKey, BigItemBagFullKey, BigItemNoRoomForSizeKey,
        HoldToClearKey, HoldToTillKey, HoldToClearPadKey, HoldToTillPadKey, TooFarKey,
    ];

    /// <summary>开荒、锄地按住的那个键在键鼠上是哪一个：绑定表里对一格地做事那个动作在键鼠上的那一条，不另抄一份键位。</summary>
    public static InputSymbol HoldKey => InputBindings.For(InputActions.ActOnCell, InputDeviceKind.KeyboardMouse)[0].Symbol;

    /// <summary>
    /// 开荒或锄地一格都没做成就松了手（<see cref="FieldWorkOutcome.Hint"/>）时那一行：要按住。键鼠上写按住哪个键，
    /// 例如「按住左键开荒」；用手柄时不写键，只写「按住开荒」。
    /// </summary>
    /// <param name="work">按的是哪一样：只有开荒与锄地要按住。</param>
    /// <param name="device">最后用的是键鼠还是手柄。</param>
    /// <param name="text">文本表。</param>
    public static string ForHold(PlotWork work, InputDeviceKind device, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var showsKey = InteractPrompt.ShowsKey(device);
        var key = work switch
        {
            PlotWork.Clear => showsKey ? HoldToClearKey : HoldToClearPadKey,
            PlotWork.Till => showsKey ? HoldToTillKey : HoldToTillPadKey,
            _ => throw new ArgumentOutOfRangeException(nameof(work), work, "点一下的那几样不用按住，没有这一句"),
        };
        return showsKey ? Format(text, key, InputHints.LabelOf(HoldKey)) : text[key];
    }

    /// <summary>指着够不到的那一格按下去时那一行（<see cref="FieldWorkOutcome.TooFar"/>）。</summary>
    /// <param name="text">文本表。</param>
    public static string TooFar(TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text[TooFarKey];
    }

    /// <summary>播种被拒那一行；播下去了是 <c>null</c>，不出提示。</summary>
    public static string? ForSowing(PlantResult result, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return result switch
        {
            PlantResult.Planted => null,
            PlantResult.NothingSelected => text[SowNothingSelectedKey],
            PlantResult.NotASeed => text[SowNotASeedKey],
            PlantResult.CellNotReady => text[SowCellNotReadyKey],
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "播种多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>收获被拒那一行；收成了、或者这一格本来就不是待收，都不出提示。</summary>
    /// <remarks>不是待收的那一格，动作按格子状态派发、到不了收获，规则层答得出它，但那一下不是被拒。</remarks>
    public static string? ForHarvest(HarvestStatus status, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return status switch
        {
            HarvestStatus.Stored or HarvestStatus.NotHarvestable => null,
            HarvestStatus.BagFull => text[HarvestBagFullKey],
            HarvestStatus.NoRoomForSize => text[HarvestNoRoomForSizeKey],
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "收获多了一种结果，这里没有给它一句"),
        };
    }

    /// <summary>开发期调试键给种子那一下被拒那一行；放进去了不出提示。</summary>
    public static string? ForSeedBatch(bool stored, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return stored ? null : text[SeedBatchBagFullKey];
    }

    /// <summary>开发期调试键给大东西那一下被拒那一行：满了与放不下这么大的各是一句，补救办法不一样。</summary>
    public static string ForBigItem(BagRefusal refusal, TextCatalog text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return refusal switch
        {
            BagRefusal.Full => text[BigItemBagFullKey],
            BagRefusal.NoRoomForSize => text[BigItemNoRoomForSizeKey],
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "放不下多了一种原因，这里没有给它一句"),
        };
    }

    /// <summary>按文本表里那一条的写法填值。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Format(TextCatalog text, string key, params object[] values)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, values);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException(
                $"文本表里「{key}」那一条的占位写错了（「{template}」，要填 {values.Length} 个）：{e.Message}", e);
        }
    }
}
