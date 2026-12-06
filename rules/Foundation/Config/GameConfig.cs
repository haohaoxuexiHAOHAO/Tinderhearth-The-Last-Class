using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Foundation.Config;

/// <summary>
/// 从数据文件读来的配置。代码里不出现这些数字的字面量。
/// </summary>
/// <remarks>
/// 这里只放「结构性容量」这一类现在就确定要外置的量。玩法数值一律不进来 —— 属性公式、成长
/// 曲线、价格与消耗量在设计仓 design/数值模型.md。相机手感（死区、震动幅度、推镜速度）也不
/// 进来，它是表现规则而不是内容，写在 <c>rules/UI/CameraFeel.cs</c>。
///
/// 每个字段都在构造时校验。这不是防御性代码，而是补一个真实的静默失效：位置参数
/// <c>record</c> 配 <c>System.Text.Json</c> 时，JSON 里缺字段不报错，会拿 <c>default</c>
/// 填进来（有测试实测这条）—— 整数是 0、列表是 <c>null</c>，而 0 名册容量表现为谁都招不进来，游戏不报错。
/// </remarks>
/// <param name="RosterCapacity">
/// 名册容量。学生名单与加入时间在工作区根 desc/人物.md 的「主角与学生：总表」，但容量必须从配置读
/// 而不是写死 —— 它是 mod 与未来联机的共同地基：mod 加角色、联机加玩家，都会撞这个数。
/// </param>
/// <param name="BuildableWidthCells">
/// 基地可建造区的列数。格数本身写在工作区根 desc/经营规则.md 的「建造」一节，这里
/// 不写那个数、也不许写死：相机的滚动范围与边缘推镜都按它算，改画布应该是改这个配置值加
/// 延伸地图，不是改代码。
/// </param>
/// <param name="BuildableHeightCells">基地可建造区的行数。理由同上。</param>
/// <param name="BackpackGridByLevel">
/// 主角背包每一级的网格几格宽、几格高，第一项是第一级，往后一级一项，宽与高都要为正。值归设计仓 design/数值模型.md，
/// 由 <see cref="BackpackGridAt"/> 按级取。
/// </param>
public sealed record GameConfig(
    int RosterCapacity,
    int BuildableWidthCells,
    int BuildableHeightCells,
    IReadOnlyList<GridSize> BackpackGridByLevel)
{
    public const string ContentPath = "config/game.json";

    /// <inheritdoc cref="GameConfig(int, int, int, IReadOnlyList{GridSize})"/>
    public int RosterCapacity { get; } = Positive(RosterCapacity, nameof(RosterCapacity));

    /// <inheritdoc cref="GameConfig(int, int, int, IReadOnlyList{GridSize})"/>
    public int BuildableWidthCells { get; } =
        Positive(BuildableWidthCells, nameof(BuildableWidthCells));

    /// <inheritdoc cref="GameConfig(int, int, int, IReadOnlyList{GridSize})"/>
    public int BuildableHeightCells { get; } =
        Positive(BuildableHeightCells, nameof(BuildableHeightCells));

    /// <inheritdoc cref="GameConfig(int, int, int, IReadOnlyList{GridSize})"/>
    public IReadOnlyList<GridSize> BackpackGridByLevel { get; } =
        PositiveGrids(BackpackGridByLevel, nameof(BackpackGridByLevel));

    /// <summary>
    /// 各级网格合起来最宽几格、最高几格：背包页照它画，还没开的格子画成锁着的，升了级页面不变大小
    /// （设计仓 design/界面系统.md 的「背包」一节）。
    /// </summary>
    public GridSize BackpackGridBounds =>
        new(BackpackGridByLevel.Max(grid => grid.Width), BackpackGridByLevel.Max(grid => grid.Height));

    /// <summary>主角背包第几级的网格多大，从第一级数起。没有那一级就抛，说清配置里有几级。</summary>
    public GridSize BackpackGridAt(int level) =>
        level >= 1 && level <= BackpackGridByLevel.Count
            ? BackpackGridByLevel[level - 1]
            : throw new ArgumentOutOfRangeException(
                nameof(level),
                $"背包没有第 {level} 级：{ContentPath} 的 {nameof(BackpackGridByLevel)} 只配了 {BackpackGridByLevel.Count} 级");

    public static GameConfig Parse(string json) =>
        ContentJson.Parse<GameConfig>(json, ContentPath);

    private static int Positive(int value, string field) => value > 0
        ? value
        : throw new ArgumentOutOfRangeException(
            field, $"{ContentPath} 的 {field} 必须为正，实际 {value}（字段缺失也会得到 0）");

    private static IReadOnlyList<GridSize> PositiveGrids(IReadOnlyList<GridSize>? values, string field)
    {
        if (values is null || values.Count == 0)
        {
            throw new ArgumentException(
                $"{ContentPath} 的 {field} 至少要有一项（字段缺失会得到空），实际 {(values is null ? "缺失" : "空列表")}", field);
        }

        var bad = Enumerable.Range(0, values.Count).FirstOrDefault(i => values[i].Width <= 0 || values[i].Height <= 0, -1);
        return bad < 0
            ? values
            : throw new ArgumentOutOfRangeException(
                field,
                $"{ContentPath} 的 {field} 每一级的宽与高都必须为正（字段缺失也会得到 0），第 {bad + 1} 级是 {values[bad]}");
    }
}
