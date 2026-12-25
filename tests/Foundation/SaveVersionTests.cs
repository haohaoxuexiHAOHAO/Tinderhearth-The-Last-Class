using System.Globalization;
using System.Text.Json.Nodes;
using Tinderhearth.Rules.Foundation.Save;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.Foundation;

/// <summary>读回一份存档：先判兼容，旧版本里形状改过的分片先升上来，再按版本补或拒缺字段，丢多出来的字段，拒认不出的分片。</summary>
/// <remarks>
/// 规则出自设计仓 decisions/ADR-0015-存档的版本与缺字段口径.md 与 decisions/ADR-0017-版本更新对旧存档的两种后果.md。
/// 比当前旧、又不低于最低兼容的那一段，用带版本界限的那个读法、按「当前第 3 版、最低兼容第 2 版」演：
/// 那两个常量以后怎么走，这几条都不跟着变。
/// </remarks>
public class SaveVersionTests
{
    private const int DrillCurrent = 3;
    private const int DrillMinimum = 2;

    private static int _defaultCalls;

    private static SaveShardRegistry Registry()
    {
        var registry = new SaveShardRegistry();
        registry.Register(new(Id: "alpha", Owner: "测试用的系统甲", Side: SaveSide.FormalSave,
            Default: () => { _defaultCalls++; return new JsonObject { ["count"] = 0, ["name"] = "默认" }; }));
        registry.Register(new(Id: "beta", Owner: "测试用的系统乙", Side: SaveSide.FormalSave,
            Default: () => new JsonObject { ["flag"] = false }));
        return registry;
    }

    private static JsonObject FullShards() => new()
    {
        ["alpha"] = new JsonObject { ["count"] = 5, ["name"] = "存下来的" },
        ["beta"] = new JsonObject { ["flag"] = true },
    };

    private static string SaveText(int version, JsonObject shards) =>
        new JsonObject { [SaveFile.VersionKey] = version, [SaveFile.ShardsKey] = shards }.ToJsonString();

    private static SaveRejectedException Rejected(string text) =>
        Assert.Throws<SaveRejectedException>(() => SaveFile.ReadFormalSave(Registry(), text));

    /// <summary>
    /// 一个形状改过的分片：旧形状只有「old」一格，现在是「total」与「label」两格。升级把 old 搬进 total，
    /// label 留给存档默认值补；每升一次，记下它拿到的版本号。
    /// </summary>
    private static SaveShardRegistry UpgradingRegistry(List<int> upgradedFrom)
    {
        var registry = new SaveShardRegistry();
        registry.Register(new(Id: "gamma", Owner: "测试用的系统丙", Side: SaveSide.FormalSave,
            Default: () => new JsonObject { ["total"] = 0, ["label"] = "默认" },
            Upgrade: (version, saved) =>
            {
                upgradedFrom.Add(version);
                return new JsonObject { ["total"] = saved["old"]!.GetValue<int>() };
            }));
        return registry;
    }

    /// <summary>
    /// 升级排在补缺之前：先补缺再升，旧形状那一格已经被当成多出来的字段丢掉，升级拿不到它。
    /// </summary>
    [Fact]
    public void 比当前旧的存档先照分片声明的升级变成现在的形状_再按存档默认值补()
    {
        var upgradedFrom = new List<int>();
        var shards = new JsonObject { ["gamma"] = new JsonObject { ["old"] = 7 } };

        var back = SaveFile.ReadFormalSave(
            UpgradingRegistry(upgradedFrom), SaveText(DrillMinimum, shards), DrillCurrent, DrillMinimum);

        Assert.Equal([DrillMinimum], upgradedFrom);
        Assert.Equal(7, back["gamma"]["total"]!.GetValue<int>());
        Assert.Equal("默认", back["gamma"]["label"]!.GetValue<string>());
        Assert.False(back["gamma"].ContainsKey("old"));
    }

    [Fact]
    public void 与当前同版本的存档不经过升级()
    {
        var upgradedFrom = new List<int>();
        var shards = new JsonObject { ["gamma"] = new JsonObject { ["total"] = 7, ["label"] = "存下来的" } };

        var back = SaveFile.ReadFormalSave(
            UpgradingRegistry(upgradedFrom), SaveText(DrillCurrent, shards), DrillCurrent, DrillMinimum);

        Assert.Empty(upgradedFrom);
        Assert.Equal(7, back["gamma"]["total"]!.GetValue<int>());
        Assert.Equal("存下来的", back["gamma"]["label"]!.GetValue<string>());
    }

    /// <summary>旧存档里整个没有那个分片：取存档默认值，升级不经手 —— 它只认得存下来的旧形状。</summary>
    [Fact]
    public void 旧存档里没有那个分片就取存档默认值_不经过升级()
    {
        var upgradedFrom = new List<int>();

        var back = SaveFile.ReadFormalSave(
            UpgradingRegistry(upgradedFrom), SaveText(DrillMinimum, new JsonObject()), DrillCurrent, DrillMinimum);

        Assert.Empty(upgradedFrom);
        Assert.Equal(0, back["gamma"]["total"]!.GetValue<int>());
        Assert.Equal("默认", back["gamma"]["label"]!.GetValue<string>());
    }

    [Fact]
    public void 写出去再读回来完全一样()
    {
        var registry = Registry();
        var shards = new Dictionary<string, JsonObject>
        {
            ["alpha"] = new() { ["count"] = 5, ["name"] = "存下来的" },
            ["beta"] = new() { ["flag"] = true },
        };

        var back = SaveFile.ReadFormalSave(registry, SaveFile.WriteFormalSave(registry, shards));

        Assert.Equal(shards.Keys, back.Keys);
        Assert.All(shards, p => Assert.True(JsonNode.DeepEquals(p.Value, back[p.Key])));
    }

    [Fact]
    public void 比当前旧的存档缺一个字段按存档默认值补上()
    {
        var shards = FullShards();
        shards["alpha"]!.AsObject().Remove("name");

        var back = SaveFile.ReadFormalSave(Registry(), SaveText(DrillMinimum, shards), DrillCurrent, DrillMinimum);

        Assert.Equal(5, back["alpha"]["count"]!.GetValue<int>());
        Assert.Equal("默认", back["alpha"]["name"]!.GetValue<string>());
    }

    [Fact]
    public void 比当前旧的存档缺整个分片也按存档默认值补上()
    {
        var shards = FullShards();
        shards.Remove("beta");

        var back = SaveFile.ReadFormalSave(Registry(), SaveText(DrillMinimum, shards), DrillCurrent, DrillMinimum);

        Assert.False(back["beta"]["flag"]!.GetValue<bool>());
    }

    /// <summary>这一条是承重项：同一版缺字段只能是写坏了，补上默认值就是替一份坏档兜底。</summary>
    [Fact]
    public void 与当前同版本的存档缺一个字段被拒并说清是哪个分片缺哪一项()
    {
        var shards = FullShards();
        shards["alpha"]!.AsObject().Remove("name");

        var e = Rejected(SaveText(SaveFile.CurrentVersion, shards));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains("alpha", e.Message);
        Assert.Contains("name", e.Message);
    }

    [Fact]
    public void 与当前同版本的存档缺整个分片被拒()
    {
        var shards = FullShards();
        shards.Remove("beta");

        var e = Rejected(SaveText(SaveFile.CurrentVersion, shards));

        Assert.Equal(SaveRejection.MissingField, e.Reason);
        Assert.Contains("beta", e.Message);
    }

    [Fact]
    public void 版本比当前新的存档被拒()
    {
        var e = Rejected(SaveText(SaveFile.CurrentVersion + 1, FullShards()));

        Assert.Equal(SaveRejection.NewerVersion, e.Reason);
    }

    /// <summary>被拒发生在碰任何一个分片之前：连存档默认值都还没取。</summary>
    [Fact]
    public void 版本低于最低兼容版本的存档被拒_一个分片都没碰()
    {
        var registry = Registry();
        var callsBefore = _defaultCalls;

        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(registry, SaveText(SaveFile.MinimumCompatibleVersion - 1, FullShards())));

        Assert.Equal(SaveRejection.BelowMinimumVersion, e.Reason);
        Assert.Equal(callsBefore, _defaultCalls);
    }

    /// <summary>钉住最低兼容版本真的在被读：同一份存档，界限一抬就从补得上转为被拒。</summary>
    [Fact]
    public void 把最低兼容版本调到等于当前之后原先补得上的那一份转为被拒()
    {
        var shards = FullShards();
        shards["alpha"]!.AsObject().Remove("name");
        var text = SaveText(DrillMinimum, shards);

        SaveFile.ReadFormalSave(Registry(), text, DrillCurrent, DrillMinimum);
        var e = Assert.Throws<SaveRejectedException>(
            () => SaveFile.ReadFormalSave(Registry(), text, DrillCurrent, minimumCompatibleVersion: DrillCurrent));

        Assert.Equal(SaveRejection.BelowMinimumVersion, e.Reason);
    }

    [Fact]
    public void 分片里多出来的字段被丢弃_再写回时不带它()
    {
        var registry = Registry();
        var shards = FullShards();
        shards["alpha"]!["leftover"] = "旧版本没有的这一格";

        var back = SaveFile.ReadFormalSave(registry, SaveText(SaveFile.CurrentVersion, shards));
        var written = SaveFile.WriteFormalSave(registry, back);

        Assert.False(back["alpha"].ContainsKey("leftover"));
        Assert.DoesNotContain("leftover", written);
    }

    [Fact]
    public void 认不出的分片不丢_载入被拒并点名它()
    {
        var shards = FullShards();
        shards["from_a_mod"] = new JsonObject { ["anything"] = 1 };

        var e = Rejected(SaveText(SaveFile.CurrentVersion, shards));

        Assert.Equal(SaveRejection.UnknownShard, e.Reason);
        Assert.Contains("from_a_mod", e.Message);
    }

    /// <summary>形状不对的那几种：版本号写成当前那一版（CURRENT 换成它），被拒的理由才是读不出来，不是版本太旧。</summary>
    [Theory]
    [InlineData("不是 JSON")]
    [InlineData("[1, 2]")]
    [InlineData("{\"version\": \"1\", \"shards\": {}}")]
    [InlineData("{\"version\": CURRENT, \"shards\": []}")]
    [InlineData("{\"version\": CURRENT, \"shards\": {\"alpha\": 3, \"beta\": {\"flag\": true}}}")]
    [InlineData("{\"version\": CURRENT, \"shards\": {}, }")]
    [InlineData("{\"version\": CURRENT, /* 注释 */ \"shards\": {}}")]
    public void 读不出来的存档被拒(string text)
    {
        var withVersion = text.Replace("CURRENT", SaveFile.CurrentVersion.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

        Assert.Equal(SaveRejection.Unreadable, Rejected(withVersion).Reason);
    }

    // ── 玩家级偏好那一侧 ──────────────────────────────────────────────
    // 缺字段的口径与存档刻意相反（设计仓 design/存档系统.md 的「玩家级偏好」一节），两侧放在同一批里，才钉得住这处不同。

    private static string PreferencesText(int version, bool? hide, string? extraKey = null)
    {
        var body = new JsonObject { [PlayerPreferences.VersionKey] = version };
        if (hide is { } value)
        {
            body[PlayerPreferences.HideOverheadBarsKey] = value;
        }

        if (extraKey is not null)
        {
            body[extraKey] = 3;
        }

        return body.ToJsonString();
    }

    [Fact]
    public void 玩家级偏好从来没设过时头顶的条照常显示_一倍速()
    {
        Assert.False(PlayerPreferences.Default.HideOverheadBars);
        Assert.Equal(1, PlayerPreferences.Default.BattleSpeed);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void 玩家级偏好写出去再读回来完全一样(bool hide, int speed)
    {
        var preferences = new PlayerPreferences(hide, speed);

        Assert.Equal(preferences, PlayerPreferences.Parse(preferences.Write()));
    }

    /// <summary>第 1 版只有藏不藏头顶的条那一格：倍速那一格补成一倍，藏着的照旧藏着。</summary>
    [Fact]
    public void 第一版的玩家级偏好读得进来_倍速补成一倍()
    {
        var preferences = PlayerPreferences.Parse(PreferencesText(1, hide: true));

        Assert.Equal(new PlayerPreferences(HideOverheadBars: true, BattleSpeed: 1), preferences);
    }

    [Fact]
    public void 倍速那一格的几档与讨伐那一屏对得上()
    {
        Assert.Equal(PlayerPreferences.MinBattleSpeed, BattleSpeeds.Factor(BattleSpeeds.All[0]));
        Assert.Equal(PlayerPreferences.MaxBattleSpeed, BattleSpeeds.Factor(BattleSpeeds.All[^1]));
    }

    /// <summary>
    /// 与上面「与当前同版本的存档缺一个字段被拒」方向相反：偏好丢一格只是一个设置回到默认，玩家看得见也改得回来，所以补上、不拦着进游戏。
    /// 连版本号都没有的也一样补。
    /// </summary>
    [Fact]
    public void 与当前同版本的玩家级偏好缺一格按从来没设过补上_不报错()
    {
        Assert.Equal(PlayerPreferences.Default, PlayerPreferences.Parse(PreferencesText(PlayerPreferences.CurrentVersion, hide: null)));
        Assert.Equal(PlayerPreferences.Default, PlayerPreferences.Parse("{}"));
    }

    [Fact]
    public void 版本比当前新的玩家级偏好被拒_说清是哪一版_与写坏了的分开()
    {
        var e = Assert.Throws<PreferencesTooNewException>(
            () => PlayerPreferences.Parse(PreferencesText(PlayerPreferences.CurrentVersion + 1, hide: true)));

        Assert.Contains($"第 {PlayerPreferences.CurrentVersion + 1} 版", e.Message);
    }

    [Fact]
    public void 玩家级偏好里认不出的格子丢掉_写回时不带它()
    {
        var preferences = PlayerPreferences.Parse(PreferencesText(PlayerPreferences.CurrentVersion, hide: true, extraKey: "from_a_newer_patch"));

        Assert.True(preferences.HideOverheadBars);
        Assert.DoesNotContain("from_a_newer_patch", preferences.Write());
    }

    [Theory]
    [InlineData("不是 JSON")]
    [InlineData("[1, 2]")]
    [InlineData("{\"version\": 1, \"hideOverheadBars\": \"是\"}")]
    [InlineData("{\"version\": \"1\"}")]
    [InlineData("{\"version\": 1, }")]
    [InlineData("{\"version\": 2, \"battleSpeed\": 0}")]
    [InlineData("{\"version\": 2, \"battleSpeed\": 4}")]
    [InlineData("{\"version\": 2, \"battleSpeed\": \"二倍\"}")]
    public void 写坏了的玩家级偏好报读不出(string text)
    {
        Assert.Throws<InvalidDataException>(() => PlayerPreferences.Parse(text));
    }
}
