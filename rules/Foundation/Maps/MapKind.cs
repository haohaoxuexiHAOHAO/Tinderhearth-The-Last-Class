namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>一张能走动的图是哪一种：一片区域，还是一栋建筑里面。</summary>
/// <remarks>
/// 门的按键提示与出口旁那一行照两边各是哪一种挑动词：进建筑写进入，出建筑写离开，去别的区域写前往
/// （rules/UI/PassageWords.cs，用词规矩在设计仓 design/界面系统.md 的「按键提示」一节）。
/// </remarks>
public enum MapKind
{
    /// <summary>一片区域：基地、城区里的一片。</summary>
    Area,

    /// <summary>一栋建筑里面，例如锈月酒馆。</summary>
    Building,
}
