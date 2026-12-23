using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Economy;

/// <summary>地里的活那一份配置（代码仓 <c>data/config/fieldwork.json</c>）：开荒、锄地各要按住读条多少秒。</summary>
/// <remarks>
/// 每一格都用 <c>required</c>：缺了载入被拒，不拿 0 悄悄顶上。锄地、开荒要花一段时间照工作区根 desc/天赋.md 里的「耕地专家」，
/// 经营天赋「耕地专家」缩短它跟设计仓台账 GP-45；多长是手感量，作者实机再调。
/// </remarks>
public sealed record FieldWorkConfig
{
    public const string ContentPath = "config/fieldwork.json";

    /// <summary>开荒要按住读条多少秒，要为正。</summary>
    public required double ClearHoldSeconds
    {
        get;
        init => field = Positive(value, nameof(ClearHoldSeconds));
    }

    /// <summary>锄地要按住读条多少秒，要为正。</summary>
    public required double TillHoldSeconds
    {
        get;
        init => field = Positive(value, nameof(TillHoldSeconds));
    }

    /// <summary>这一样要按住读条多少秒。点一下的那几样没有读条，问它是调用方的错，当场抛。</summary>
    public double HoldSecondsOf(PlotWork work) => work switch
    {
        PlotWork.Clear => ClearHoldSeconds,
        PlotWork.Till => TillHoldSeconds,
        _ => throw new ArgumentOutOfRangeException(nameof(work), work, "点一下的那几样不用按住，没有读条"),
    };

    public static FieldWorkConfig Parse(string json) => ContentJson.Parse<FieldWorkConfig>(json, ContentPath);

    /// <summary>从内容目录里读这一份。缺了这一份当场抛。</summary>
    public static FieldWorkConfig Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Resolve("config").TryGetValue(ContentPath, out var entry)
            ? Parse(entry.Text)
            : throw new FileNotFoundException($"缺少 {ContentPath}");
    }

    private static double Positive(double value, string name) =>
        value > 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(name, $"{ContentPath} 的 {name} 要为正，实际 {value}");
}
