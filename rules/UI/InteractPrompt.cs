using System.Globalization;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 走到门、委托板、床这类东西跟前时，屏上怎么说按下去会怎样：按键提示出在哪一样上、写什么，
/// 鼠标指着时指针画哪一张，当前操作格那个框画不画。
/// </summary>
/// <remarks>
/// 规矩在工作区根 desc/按键操作.md 的「在基地和城区里」。三样都照按下去那一下的挑法定（<see cref="InteractPick"/>），
/// 所以提示上写的就是按键会用的那一样，指针与框说的就是点下去会落到哪。两边各算一遍的话，迟早一边说睡觉、一边去锄地，
/// 而那不报错。排法在 <see cref="WorldUILayout"/>。
/// </remarks>
public static class InteractPrompt
{
    /// <summary>门那一句：填一个，门那边那张图的名字。</summary>
    public const string DoorKey = "ui.prompt.door";

    /// <summary>委托板那一句。</summary>
    public const string BoardKey = "ui.prompt.board";

    /// <summary>床那一句。</summary>
    public const string BedKey = "ui.prompt.bed";

    /// <summary>这几句要在文本表里有。启动时核一次，测试也核一次。</summary>
    public static IReadOnlyList<string> TextKeys => [DoorKey, BoardKey, BedKey];

    /// <summary>提示上画哪个键：交互那个动作在键鼠上绑的键盘键，从绑定表取，不另抄一份。</summary>
    /// <remarks>改了键位忘改提示不会报错，只会一直教玩家按错的键，所以只许从这里取（<see cref="InputHints"/>）。</remarks>
    public static InputSymbol Key => InputHints.KeyboardKeyOf(InputActions.Interact);

    /// <summary>提示上写不写键：键鼠写，手柄上先只写那一句。</summary>
    /// <remarks>
    /// 手柄的按键图标还没有，跟设计仓台账 UI-54。不拿字顶：手柄上交互键是右肩键，写一个「右」在那一句前面，读起来像那一句的一部分。
    /// </remarks>
    public static bool ShowsKey(InputDeviceKind device) => device == InputDeviceKind.KeyboardMouse;

    /// <summary>门那一句：文本表里那一条填上门那边那张图的名字。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    public static string DoorWords(TextCatalog text, string targetName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        var template = text[DoorKey];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, targetName);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{DoorKey}」那一条的占位写错了（「{template}」，要填 1 个）：{e.Message}", e);
        }
    }

    /// <summary>鼠标指着时指针画哪一张。</summary>
    public enum PointerShape
    {
        /// <summary>平常那一张：没指着能用的东西，点下去落到那一格地上。</summary>
        Arrow,

        /// <summary>手形：指着的那一样够得着，点下去就用它。</summary>
        Hand,

        /// <summary>禁止那张：指着的那一样够不着，点下去什么都不做。</summary>
        Blocked,
    }

    /// <summary>鼠标指着这里时指针画哪一张：照鼠标左键那一下的挑法。</summary>
    /// <remarks>够不着时点了没反应，禁止那张就是在说为什么；照旧画箭头的话，玩家会把没反应当成坏了。</remarks>
    public static PointerShape PointerOf(IEnumerable<InteractPick.Candidate> candidates) =>
        InteractPick.Pick(candidates, InteractPick.Press.Pointer).Target switch
        {
            InteractPick.Target.Thing => PointerShape.Hand,
            InteractPick.Target.Nothing => PointerShape.Blocked,
            _ => PointerShape.Arrow,
        };

    /// <summary>
    /// 当前操作格那个框画不画：键鼠上指着能用的东西时不画，手柄上有按键提示时不画 —— 按下去用的是那一样，不是这一格。
    /// </summary>
    /// <param name="candidates">这一刻每一扇门、每一样东西的情形；键鼠上要算好鼠标指没指着它。</param>
    /// <param name="device">玩家最后用的是键鼠还是手柄：键鼠上框跟着鼠标，手柄上框在人身前那一格。</param>
    public static bool CellFrameShown(IEnumerable<InteractPick.Candidate> candidates, InputDeviceKind device) =>
        device == InputDeviceKind.Gamepad
            ? InteractPick.Prompted(candidates) is null
            : InteractPick.Pick(candidates, InteractPick.Press.Pointer).Target == InteractPick.Target.Ground;
}
