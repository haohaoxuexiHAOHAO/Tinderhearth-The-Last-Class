using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace Tinderhearth.Rules.Foundation.Save;

/// <summary>
/// 玩家级偏好：跨存档位、换一个存档位一格不变的那一份，与存档位那一批平级、自己一个文件。现在有两格：讨伐时头顶的血条与蓝条藏不藏，
/// 讨伐时几倍速。
/// </summary>
/// <remarks>
/// 规矩在设计仓 design/存档系统.md 的「玩家级偏好」一节：不进任何一份存档、不走分片注册；缺字段补默认值、不报错，同版本缺字段也补
/// （与存档那一侧刻意相反，丢一格只是一个设置回到默认）；版本比当前新的显式拒绝。明文 JSON，与存档同一种写法、同一个目录。
/// 读写文件那一下在引擎层（代码仓 <c>src/Platform/PreferenceStore.cs</c>），这里只吃字符串。
///
/// 两格都是玩家的习惯，作者要它们一直记住：退出游戏再进来照旧。
/// </remarks>
/// <param name="HideOverheadBars">讨伐时藏起每个人头顶的血条与蓝条。默认不藏。</param>
/// <param name="BattleSpeed">讨伐时几倍速，<see cref="MinBattleSpeed"/> 到 <see cref="MaxBattleSpeed"/>。默认一倍。</param>
public sealed record PlayerPreferences(bool HideOverheadBars, int BattleSpeed)
{
    /// <summary>偏好那一份的版本号。只增不减：多了一格、或者一格的意思变了，就加一。第 2 版多了倍速那一格。</summary>
    public const int CurrentVersion = 2;

    /// <summary>倍速最低几倍：一倍，默认这一档。</summary>
    public const int MinBattleSpeed = 1;

    /// <summary>倍速最高几倍。与讨伐那一屏的几档对得上（代码仓 <c>rules/UI/BattleSpeed.cs</c>），有测试对它。</summary>
    public const int MaxBattleSpeed = 3;

    /// <summary>那个文件的名字，放在存档目录里。</summary>
    public const string FileName = "preferences.json";

    /// <summary>版本号那一格的键，与存档同一个。</summary>
    public const string VersionKey = SaveFile.VersionKey;

    /// <summary>藏不藏头顶的条那一格的键。</summary>
    public const string HideOverheadBarsKey = "hideOverheadBars";

    /// <summary>几倍速那一格的键。</summary>
    public const string BattleSpeedKey = "battleSpeed";

    // 与存档同一种写法：缩进排好、换行写死成 \n、不转义中文。
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
    };

    /// <summary>从来没设过时的那一份：头顶的条照常显示，一倍速。</summary>
    public static PlayerPreferences Default => new(HideOverheadBars: false, BattleSpeed: MinBattleSpeed);

    /// <summary>
    /// 读回一份：缺的那几格（连版本号在内）按从来没设过补默认值，认不出的格子丢掉；版本比当前新的拒绝，说清是哪一版。
    /// </summary>
    /// <exception cref="InvalidDataException">不是一份 JSON 对象，某一格的类型不对，或者倍速不在那几档里。</exception>
    /// <exception cref="PreferencesTooNewException">版本比当前新。</exception>
    public static PlayerPreferences Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(text, documentOptions: ReadOptions);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"玩家级偏好那一份不是一份读得懂的 JSON：{e.Message}", e);
        }

        if (root is not JsonObject body)
        {
            throw new InvalidDataException("玩家级偏好那一份最外层不是一个对象");
        }

        var version = body[VersionKey] is { } versionNode ? Read<int>(versionNode, VersionKey) : CurrentVersion;
        if (version > CurrentVersion)
        {
            throw new PreferencesTooNewException(
                $"玩家级偏好那一份是第 {version} 版，比这一版游戏认得的第 {CurrentVersion} 版新 —— 它是更新的游戏写的，这一版不读也不改它");
        }

        var defaults = Default;
        var speed = body[BattleSpeedKey] is { } speedNode ? Read<int>(speedNode, BattleSpeedKey) : defaults.BattleSpeed;
        if (speed is < MinBattleSpeed or > MaxBattleSpeed)
        {
            throw new InvalidDataException(
                $"玩家级偏好那一份的「{BattleSpeedKey}」是 {speed}，倍速只有 {MinBattleSpeed} 到 {MaxBattleSpeed} 倍");
        }

        return new PlayerPreferences(
            HideOverheadBars: body[HideOverheadBarsKey] is { } hide ? Read<bool>(hide, HideOverheadBarsKey) : defaults.HideOverheadBars,
            BattleSpeed: speed);
    }

    /// <summary>写成一份文本：版本号在最前，后面每一格都写，读回来一样。</summary>
    public string Write()
    {
        var body = new JsonObject
        {
            [VersionKey] = CurrentVersion,
            [HideOverheadBarsKey] = HideOverheadBars,
            [BattleSpeedKey] = BattleSpeed,
        };
        return body.ToJsonString(WriteOptions) + "\n";
    }

    private static T Read<T>(JsonNode node, string key)
    {
        try
        {
            return node.GetValue<T>();
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"玩家级偏好那一份的「{key}」那一格类型不对：{node.ToJsonString()}", e);
        }
    }
}

/// <summary>玩家级偏好那一份比这一版游戏认得的新：更新的游戏写的。这一版不读它，也不许盖掉它。</summary>
/// <remarks>与写坏了的那种（<see cref="InvalidDataException"/>）分开一个类型：写坏了的下一次改动时盖一份好的上去，这一种不许盖。</remarks>
public sealed class PreferencesTooNewException(string message) : Exception(message);
