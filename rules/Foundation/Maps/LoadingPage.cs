namespace Tinderhearth.Rules.Foundation.Maps;

/// <summary>加载页往哪去：从酒馆出发进战斗区域，或出征结束回基地。</summary>
public enum LoadingDestination
{
    Depart,
    Home,
}

/// <summary>加载页上写的那一行：去哪。一整屏，至少停配置里那么久（<see cref="MapConfig.LoadingMinSeconds"/>）。</summary>
/// <remarks>出发与回家各过一张，照工作区根 desc/战斗规则.md 的「准备页」。</remarks>
public static class LoadingPage
{
    /// <summary>出发进战斗区域那一张写的。</summary>
    public const string DepartKey = "ui.loading.depart";

    /// <summary>回基地那一张写的。</summary>
    public const string HomeKey = "ui.loading.home";

    /// <summary>这一页用到的文本键：启动时核文本表里有没有，缺了要等出一趟征才看得出来。</summary>
    public static IReadOnlyList<string> TextKeys { get; } = [DepartKey, HomeKey];

    /// <summary>往这里去的那一张写哪一句。</summary>
    public static string TitleKeyOf(LoadingDestination destination) => destination switch
    {
        LoadingDestination.Depart => DepartKey,
        LoadingDestination.Home => HomeKey,
        _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, "加载页只有出发与回家两种"),
    };
}
