using System.Globalization;
using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth;

/// <summary>
/// 游戏启动时先做的那几件事：钉住区域设置、建好可写目录、把全部内容文件读一遍、打启动日志。
/// </summary>
/// <remarks>
/// 它登记在工程设置的自动加载里（<c>project.godot</c> 的 <c>[autoload]</c>），所以跑哪个场景都一样 ——
/// 按 F5、按 F6、导出的游戏 —— 它都在场景里的节点之前就绪。这几件事与跑哪个场景无关，所以不挂在某个场景上：
/// 区域设置不钉，数字就照玩家系统的设置印；内容只在用到它的那个场景里读的话，坏掉的那一份要进了那个场景才报错，
/// 导出冒烟判不到。导出冒烟（<c>tools/verify.py</c> 的「跑产物」那一步）认的就是这里打的那几行。
///
/// 读出来的内容这里不留，场景里要用的各自从同一处读（<see cref="ContentBootstrap"/>）；这里读一遍是为了核对。
/// 它没有检查器里的格子：自动加载的脚本节点由引擎建出来，填不了值。要接素材的那几样（鼠标指针、界面）摆在场景里。
/// </remarks>
public partial class Startup : Node
{
    public override void _Ready()
    {
        // 数字照游戏的语言印、不照玩家系统的区域设置印，理由在 GameLanguage。要排在第一行：
        // 下面每一行日志都在格式化数字。
        var systemCulture = CultureInfo.CurrentCulture.Name;
        var culture = GameLanguage.PinCulture();
        GD.Print("[启动] 区域设置 ", culture.Name, "（系统是 ", systemCulture, "，数字照前者印）");

        GD.Print("[启动] 引擎 ", Engine.GetVersionInfo()["string"]);
        GD.Print("[启动] .NET ", System.Environment.Version);

        // 显示指标要晚几帧再打，理由见 _Process。暂停时照样数：场景里一开着界面，世界就停了。
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);

        if (!ModPaths.EnsureWritableDirectories())
        {
            GD.PushError("[启动] 可写目录创建失败，mod 与存档都会不可用");
        }

        GD.Print("[启动] mod 目录 ", ModPaths.ResolveUserPath(ModPaths.ModsRoot));
        GD.Print("[启动] 存档目录 ", ModPaths.ResolveUserPath(ModPaths.SaveRoot));

        // 玩家级偏好启动时读一次，之后谁都读这一份（设计仓 design/存档系统.md 的「玩家级偏好」一节）。
        GD.Print("[启动] 玩家级偏好 ", PreferenceStore.FilePath, "：讨伐时头顶的条", PreferenceStore.Current.HideOverheadBars ? "藏着" : "显示着");

        var catalog = ContentBootstrap.BuildCatalog();
        GD.Print("[启动] 内容来源 ", string.Join(" → ", catalog.Sources.Select(s => s.Name)));

        var config = ContentBootstrap.LoadConfig(catalog);
        var text = ContentBootstrap.LoadText(catalog);
        // 角色、技能与战斗配置一起读，读完核角色指的技能在不在册（CombatContent）。
        var combat = CombatContent.Load(catalog);

        // 作物要指到在册的物品，所以物品先读；作物的名字读它产出的那一样物品，文字那一次核对在物品那一步。
        var items = ContentBootstrap.LoadItems(catalog, text);
        var crops = CropDefinition.LoadAll(catalog, items);
        var commissions = CommissionContent.Load(catalog);
        var energy = EnergyConfig.Load(catalog);
        var fieldWork = FieldWorkConfig.Load(catalog);
        var economy = EconomyConfig.Load(catalog);
        var maps = MapAtlas.Load(catalog);
        var mapConfig = MapConfig.Load(catalog);

        GD.Print("[启动] 名册容量 ", config.RosterCapacity, "（读的是配置文件，不是代码里的常量）");
        var startingRoster = RosterConfig.Load(catalog);
        foreach (var problem in startingRoster.Problems(combat.Characters, config.RosterCapacity))
        {
            GD.PushError("[启动] ", problem);
        }

        GD.Print("[启动] 开局名册 主角加 ", startingRoster.StartingStudentIds.Count, " 名学生：",
                 string.Join("、", startingRoster.StartingStudentIds));
        GD.Print("[启动] 文本条目 ", text.Count, " 条");
        // 标记写错了的那一句画出来只剩一行占位；mod 合进来的几句也在这里一起核，不等打开那一页才看到。
        foreach (var problem in text.MarkupProblems())
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里{problem}");
        }
        GD.Print("[启动] 角色定义 ", combat.Characters.Count, " 份，技能定义 ", combat.Skills.Count, " 份");
        // 讨伐那一屏、技能说明框、战斗日志与留在原地的包裹那一页的字也一起核：它们只在讨伐时出来，不在这里核的话，缺了要打一场才看得出来。
        var missingCombatText = text.MissingKeys(
            [
                .. combat.TextKeys, .. BattleScreenText.TextKeys, .. SkillInfoBox.TextKeys, .. BattleLogText.TextKeys, .. LootText.TextKeys,
                .. ParcelPage.TextKeys,
            ]);
        if (missingCombatText.Count > 0)
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里缺 {missingCombatText.Count} 条角色、技能与讨伐那一屏的文字，"
                         + $"界面上会显成缺文本的占位：{string.Join("、", missingCombatText)}");
        }
        GD.Print("[启动] 作物定义 ", crops.Count, " 份");
        GD.Print("[启动] 委托模板 ", commissions.Templates.Count, " 份，难度 ", commissions.Config.Difficulties.Count,
                 " 档，冒险评级 ", commissions.Config.AdventureRanks.Count, " 档");
        GD.Print("[启动] 精力上限 ", energy.CapBase, " + ", energy.CapPerConstitution, " × 体质（别的几项还没有，记作 0）");
        GD.Print("[启动] 开荒按住 ", fieldWork.ClearHoldSeconds, " 秒、锄地按住 ", fieldWork.TillHoldSeconds, " 秒才做");
        GD.Print("[启动] 开新档时钱包里 ", economy.StartCopper, " 铜，欠 ", economy.DebtPrincipalCopper, " 铜，每季利率 ",
                 economy.DebtQuarterlyRate, economy.DebtFirstSeasonFree ? "，第一季不计息" : "，第一季也计息");
        var shelf = GeneralStore.Shelf(crops.Values, items);
        GD.Print("[启动] 来福杂货店货架上 ", shelf.Count, " 样，还没有价、订不了的 ",
                 shelf.Count(s => Prices.DealOf(s.ItemId, s.Stars, items) is null), " 样");
        GD.Print("[启动] 能走动的图 ", maps.Maps.Count, " 张，出口 ", maps.ExitCount, " 条，门 ", maps.DoorCount, " 扇，朝出口推 ",
                 mapConfig.ExitHoldSeconds, " 秒才换图");
        RequireMapScenes(maps, text);
        var areas = BattleAreas.Load(catalog, commissions);
        GD.Print("[启动] 战斗区域 ", areas.Areas.Count, " 块，出征的加载页至少停 ", mapConfig.LoadingMinSeconds, " 秒，打输了黑屏 ",
                 mapConfig.DefeatBlackoutSeconds, " 秒");
        RequireAreaScenes(areas, text);
        // 委托板、准备页与结算那一屏上的字也算委托的文字：只在酒馆里或一趟收场时才打开，不在这里核的话，缺了要出一趟征才看得出来。
        var missingCommissionText = text.MissingKeys(
            [.. commissions.TextKeys, .. CommissionBoardPage.TextKeys, .. ExpeditionPrepPage.TextKeys, .. ExpeditionResultPage.TextKeys]);
        if (missingCommissionText.Count > 0)
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里缺 {missingCommissionText.Count} 条委托的文字，"
                         + $"界面上会显成缺文本的占位：{string.Join("、", missingCommissionText)}");
        }
        GD.Print("[启动] 物品定义 ", items.Items.Count, " 份，类别 ", items.Categories.Count, " 个，稀有度 ",
                 items.Rarities.Count, " 档，品质 ", items.Stars.MinStars, " 到 ", items.Stars.MaxStars, " 星");

        // 掉落要指到在册的物品：只在出征打死敌人时才掷，不在这里核的话，写错一条要打一场才看得出来。
        DropEntry.RequireValid(combat.Characters.Values, items);
        var loot = LootConfig.Load(catalog);
        GD.Print("[启动] 掉落 ", combat.Characters.Values.Count(c => c.Drops.Count > 0), " 种角色写了，一共 ",
                 combat.Characters.Values.Sum(c => c.Drops.Count), " 条，拿到手时变成变异那一种的几率 ", loot.MutationChance);

        // 宝箱定义要对着物品一一配好钥匙：只在背包里右键宝箱时才读，不在这里核的话，写错一份要开到那一种才看得出来。
        var chests = ChestDefinition.LoadAll(catalog, items);
        GD.Print("[启动] 宝箱定义 ", chests.Count, " 份，各配一把钥匙");
        var missingChestText = text.MissingKeys(ChestMenu.TextKeys);
        if (missingChestText.Count > 0)
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里缺 {missingChestText.Count} 条开宝箱的字，"
                         + $"界面上会显成缺文本的占位：{string.Join("、", missingChestText)}");
        }

        foreach (var character in combat.Characters.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            GD.Print("[启动]   ", character.Id, " → ", text[character.DisplayNameKey]);
        }

        // 角色定义里有敌人与占位学生，不再一份一份登进名册：谁在册归学生上工那一份需求（设计仓台账 GP-177）。
        var roster = new Roster(config.RosterCapacity);
        GD.Print("[启动] ", text["boot.contentReady"], "：在册 ", roster.ActorIds.Count, " 人");
    }

    /// <summary>出口表里每张图的场景都在工程里、名字都在文本表里，按键提示上那几句也在。缺了不停下启动，一处报一条。</summary>
    /// <remarks>
    /// 场景里摆的出口与表对不对得上，要把那张图载进来才判得了，走进那张图时判（<see cref="World.Maps.MapExits"/>）；
    /// 这里只判场景文件在不在：写错一个路径，要等走到通向它的那条出口才露出来。
    /// </remarks>
    private static void RequireMapScenes(MapAtlas maps, TextCatalog text)
    {
        foreach (var map in maps.Maps.Values.OrderBy(m => m.Id, StringComparer.Ordinal).Where(m => !ResourceLoader.Exists(m.Scene)))
        {
            GD.PushError($"[启动] 图「{map.Id}」的场景 {map.Scene} 不在工程里 —— 走到通向它的出口时换不过去");
        }

        var missing = text.MissingKeys([.. maps.TextKeys, .. PassageWords.TextKeys, .. InteractPrompt.TextKeys]);
        if (missing.Count > 0)
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里缺 {missing.Count} 条图的名字或按键提示上的字，"
                         + "出口旁与按键提示上会写成缺文本的占位：" + string.Join("、", missing));
        }
    }

    /// <summary>战斗区域那张表里每一块的场景都在工程里、加载页上的字都在文本表里。缺了不停下启动，一处报一条。</summary>
    /// <remarks>
    /// 一块区域装不装得下一趟要把它载进来才判得了，点出发那一下判（<see cref="World.Maps.MapTravel"/>）；这里只判场景文件在不在，
    /// 加载页也只在出征途中出来，两样不在这里判的话，要出一趟征才露出来。
    /// </remarks>
    private static void RequireAreaScenes(BattleAreas areas, TextCatalog text)
    {
        foreach (var area in areas.Areas.Values.OrderBy(a => a.Id, StringComparer.Ordinal).Where(a => !ResourceLoader.Exists(a.Scene)))
        {
            GD.PushError($"[启动] 战斗区域「{area.Id}」的场景 {area.Scene} 不在工程里 —— 出在那里的委托点了出发也出不了发");
        }

        var missing = text.MissingKeys(LoadingPage.TextKeys);
        if (missing.Count > 0)
        {
            GD.PushError($"[启动] 文本表 {GameLanguage.TextTablePath} 里缺 {missing.Count} 条加载页上的字，会写成缺文本的占位："
                         + string.Join("、", missing));
        }
    }

    private int _framesBeforeMetrics = 2;

    /// <summary>
    /// 等窗口稳定下来再打显示指标。不能在 <c>_Ready</c> 里打。
    /// </summary>
    /// <remarks>
    /// 实测踩过：请求 3840×2160 的窗口时系统把它裁成 3840×2130，而 <c>_Ready</c> 执行时拉伸还
    /// 没重算完 —— 那一刻读到的是中间值（逻辑 649×360，拿窗口尺寸去除除不通），看起来像配置
    /// 错了，其实是量早了。等几帧再读就稳定。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (--_framesBeforeMetrics > 0)
        {
            return;
        }

        SetProcess(false);
        PrintDisplayMetrics();
    }

    /// <summary>
    /// 把显示链路的实际状态打进启动日志。
    /// </summary>
    /// <remarks>
    /// 打出来而不是写在文档里，是因为像素游戏最难发现的一类毛病就是缩放变成非整数、或者纹理过滤
    /// 退回线性 —— 画面只是有点糊，不报错，可能几个月后才被注意到。换窗口尺寸之后扫一眼日志就
    /// 知道缩放是不是整数。缩放倍数取自 <see cref="Viewport.GetFinalTransform"/>，是引擎真正用
    /// 上的那个变换，不是我们以为自己设了什么。
    ///
    /// 逻辑宽度是下限、不是定值。实测当前这套拉伸设置：高度锁死，宽度按窗口宽高比撑开
    /// （3840×2130 的窗口得到逻辑 649×360），整数缩放取窗口高除以逻辑高之后向下取整，除不尽的
    /// 余量留成黑边。所以一行能排多少个汉字也是个下限，界面必须靠锚点与容器定位。
    /// </remarks>
    private void PrintDisplayMetrics()
    {
        var logical = GetViewport().GetVisibleRect().Size;
        var window = DisplayServer.WindowGetSize();
        var scale = GetViewport().GetFinalTransform().Scale;

        GD.Print("[显示] 逻辑 ", (int)logical.X, "x", (int)logical.Y,
                 " 窗口 ", window.X, "x", window.Y,
                 " 缩放 x", scale.X.ToString("0.###"), ",", scale.Y.ToString("0.###"));
        GD.Print("[显示] 拉伸 ",
                 ProjectSettings.GetSetting("display/window/stretch/mode"), "/",
                 ProjectSettings.GetSetting("display/window/stretch/aspect"), "/",
                 ProjectSettings.GetSetting("display/window/stretch/scale_mode"),
                 " 纹理过滤 ",
                 ProjectSettings.GetSetting("rendering/textures/canvas_textures/default_texture_filter"));
    }
}
