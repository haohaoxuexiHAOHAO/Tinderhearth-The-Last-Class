namespace Tinderhearth.Rules.UI;

/// <summary>
/// 右键网格里一样东西弹出的那个小菜单怎么排：作者画的主菜单那一列的外框（<c>menu/menu_frame</c>）里一项一个按钮
/// （<c>menu/menu_item_*</c> 那四态），从上往下排，贴着点的那一格右边弹出来。
/// </summary>
/// <remarks>
/// 这是先拼的那一版，作者没给参考图：几个数照生成器清单里那几件的说明（代码仓 <c>python tools/ui_art.py --list</c>）——
/// 外框里每一项左右各让 4、上下各让 2，项与项之间空 3；一项放一行字至少高 28，是那一件上下各 6 的九宫格边加一行字。
/// 作者实机看了再改这里的数。引擎那一侧在代码仓 <c>src/UI/ItemMenu.cs</c>，逐项对应。
/// </remarks>
public static class ItemMenuLayout
{
    /// <summary>外框的左右两边到里面每一项。</summary>
    public const int FrameInsetX = 4;

    /// <summary>外框的上下两边到里面每一项。</summary>
    public const int FrameInsetY = 2;

    /// <summary>项与项之间空几像素。</summary>
    public const int ItemGap = 3;

    /// <summary>一项上下两边的九宫格边，字摆在它们中间。</summary>
    public const int ItemEdge = 6;

    /// <summary>一项多高：上下两条边加一行字。</summary>
    public const int ItemHeight = (ItemEdge * 2) + UIMetrics.LineHeight;

    /// <summary>一项的字左右各空几像素：九宫格边再让一档组内的间距。</summary>
    public const int ItemPaddingX = ItemEdge + UIMetrics.ItemGap;

    /// <summary>一项至少多宽：字少的那一项也不窄过四个字。</summary>
    public const int ItemMinWidth = (UIMetrics.FontSize * 4) + (ItemPaddingX * 2);

    /// <summary>菜单贴着点的那一格右边弹出来，隔几像素。</summary>
    public const int OffsetFromCell = UIMetrics.ItemGap;
}
