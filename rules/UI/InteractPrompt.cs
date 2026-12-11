using Tinderhearth.Rules.Foundation.Maps;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 走到门、委托板、床、货物箱、星空补给队这类东西跟前时，屏上怎么说按下去会怎样：按键提示出在哪一样上、画哪个键、写哪一句。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」。提示出在按 F 会用的那一样上，与按下去那一下问的是同一个挑法
/// （<see cref="InteractPick"/>）：两边各算一遍的话，迟早提示上写着睡觉、按下去却出了门，而那不报错。排法在 <see cref="WorldUILayout"/>。
///
/// 地上没有提示：鼠标左键对人朝着的那一格地做事（当前操作格）。
/// </remarks>
public static class InteractPrompt
{
    /// <summary>委托板那一句。</summary>
    public const string BoardKey = "ui.prompt.board";

    /// <summary>床那一句。</summary>
    public const string BedKey = "ui.prompt.bed";

    /// <summary>家旁边的货物箱那一句。</summary>
    public const string CargoBoxKey = "ui.prompt.cargo_box";

    /// <summary>星空补给队那个人那一句：按下去打开收购那一页。</summary>
    public const string SupplyTeamKey = "ui.prompt.supply_team";

    /// <summary>这几句要在文本表里有。启动时核一次，测试也核一次。门那一句照两边是建筑还是区域挑，在 <see cref="PassageWords"/>。</summary>
    public static IReadOnlyList<string> TextKeys => [BoardKey, BedKey, CargoBoxKey, SupplyTeamKey];

    /// <summary>提示上画哪个键：用跟前的东西那个动作在键鼠上绑的键盘键，从绑定表取，不另抄一份。</summary>
    /// <remarks>改了键位忘改提示不会报错，只会一直教玩家按错的键，所以只许从这里取（<see cref="InputHints"/>）。</remarks>
    public static InputSymbol Key => InputHints.KeyboardKeyOf(InputActions.Interact);

    /// <summary>提示上写不写键：键鼠写，手柄上先只写那一句。</summary>
    /// <remarks>
    /// 手柄的按键图标还没有，跟设计仓台账 UI-54。不拿字顶：手柄上用跟前的东西是下面键，写一个「下」在那一句前面，读起来像那一句的一部分。
    /// </remarks>
    public static bool ShowsKey(InputDeviceKind device) => device == InputDeviceKind.KeyboardMouse;
}
