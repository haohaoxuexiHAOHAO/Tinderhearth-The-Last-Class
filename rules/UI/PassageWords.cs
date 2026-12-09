using System.Globalization;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;

namespace Tinderhearth.Rules.UI;

/// <summary>
/// 门的按键提示与出口旁那一行写哪一句：进一栋建筑写「进入」那一栋，出一栋建筑写「离开」那一栋，去别的区域写「前往」那一片。
/// </summary>
/// <remarks>
/// 用词规矩在设计仓 design/界面系统.md 的「按键提示」一节。动词照两边那两张图各是哪一种挑（<see cref="MapKind"/>）。
/// 离开那一句填的是脚下这一栋的名字，不是门外那一片：玩家要读出的是「走出这栋楼」。
/// 两栋建筑之间的门写什么还没定，出口表载入时就拒（<see cref="MapAtlas"/>），所以这里碰不到。
/// 出口都通向别的区域，一律写前往。
/// </remarks>
public static class PassageWords
{
    /// <summary>从区域进一栋建筑：填那一栋的名字。</summary>
    public const string EnterKey = "ui.passage.enter";

    /// <summary>从一栋建筑出去：填脚下这一栋的名字。</summary>
    public const string LeaveKey = "ui.passage.leave";

    /// <summary>去别的区域：填那一片的名字。门与出口共用这一句。</summary>
    public const string GoToKey = "ui.passage.goTo";

    /// <summary>这几句要在文本表里有。启动时核一次，测试也核一次。</summary>
    public static IReadOnlyList<string> TextKeys => [EnterKey, LeaveKey, GoToKey];

    /// <summary>站在 <paramref name="here"/> 这张图上，通向 <paramref name="there"/> 的那扇门，按键提示里写哪一句。</summary>
    public static string DoorWords(TextCatalog text, MapDefinition here, MapDefinition there)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(here);
        ArgumentNullException.ThrowIfNull(there);
        return (here.Kind, there.Kind) switch
        {
            (MapKind.Area, MapKind.Building) => Fill(text, EnterKey, text[there.NameKey]),
            (MapKind.Building, MapKind.Area) => Fill(text, LeaveKey, text[here.NameKey]),
            (MapKind.Area, MapKind.Area) => Fill(text, GoToKey, text[there.NameKey]),
            _ => throw new InvalidOperationException(
                $"图「{here.Id}」到图「{there.Id}」的门连着两栋建筑，写什么还没定 —— 出口表载入时应当已经拒了"),
        };
    }

    /// <summary>通向 <paramref name="there"/> 的那条出口，旁边那一行写哪一句：前往那一片。</summary>
    public static string ExitWords(TextCatalog text, MapDefinition there)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(there);
        return Fill(text, GoToKey, text[there.NameKey]);
    }

    /// <summary>文本表里那一条填上名字。那一条的占位写错了是内容的错，报出是哪一条。</summary>
    private static string Fill(TextCatalog text, string key, string name)
    {
        var template = text[key];
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, name);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException($"文本表里「{key}」那一条的占位写错了（「{template}」，要填 1 个）：{e.Message}", e);
        }
    }
}
