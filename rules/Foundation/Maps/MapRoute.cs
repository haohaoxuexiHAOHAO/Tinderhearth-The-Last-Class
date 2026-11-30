namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>人是从哪一种口子走的：图边上的出口，还是一扇门。</summary>
/// <remarks>两种只在怎么开始与过不过遮罩上不同：出口朝外推够了当场换，门点一下之后先盖上遮罩再换（换图那一方照它分）。</remarks>
public enum PassageKind
{
    Exit,
    Door,
}

/// <summary>走一趟要去哪：哪张图、到了站在哪一个口子的到达点上，走的是哪一种口子。</summary>
/// <param name="ToMap">去哪张图。</param>
/// <param name="ArriveAt">到了那张图从哪条出口或哪扇门进来。</param>
/// <param name="Kind">走的是出口还是门。</param>
public sealed record MapRoute(string ToMap, string ArriveAt, PassageKind Kind);
