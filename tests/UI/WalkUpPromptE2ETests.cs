using System.Globalization;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 走近了出按键提示、每样事一个键的端到端：基地里走到床边、走开，各按一下 F、点一下地；酒馆里站到门与委托板都够得着的地方、
/// 离得远远的；酒馆区里走到门口、走开。每一步都看提示出在哪一样上、画哪个键、写哪一句，按 F 与点左键各落到哪。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」：F 只用跟前的东西，鼠标左键只对指着的那一格地做事，两样不共用一个键。
/// 提示上的字读工程里的文本表，门那边是哪张图读工程里的图表，只读不写。按下的那个位是哪个动作照工程里的绑定表找，
/// 所以有人把左键又绑回用跟前的东西，这里先失败。
///
/// 人站没站进范围，在引擎里由碰撞区域判；这里每一块用一个方框代替，摆在哪与灰盒无关，只为凑出那几种局面。
/// 每一步怎么问，照接到节点上那一半（代码仓 src/World/Maps/MapInteraction.cs）：提示与 F 问的是同一个挑法；
/// 左键不看跟前有什么，有地就落到那一格上，没有地的图上什么都不发生。
///
/// 挑法与提示各自的边界在 InteractPickTests 与 InteractPromptTests；这里只把它们串起来，看几样说的是不是同一件事。
/// </remarks>
public class WalkUpPromptE2ETests
{
    private const string OnCell = "落到那一格";
    private const string NoEffect = "什么都不发生";

    private static readonly TextCatalog Text = ShippedText();
    private static readonly MapAtlas Atlas = MapAtlasTests.Load();

    // ── 基地：一张床，有地 ──────────────────────────────────────────

    private static readonly Room Base = new(
        [new Thing("Bed", IsDoor: false, Position: new At(64, 32), Reach: new Box(40, 48, 88, 80), Words: Text[InteractPrompt.BedKey])],
        HasGround: true);

    private static readonly At AtBed = new(64, 64);
    private static readonly At AwayFromBed = new(64, 160);

    // ── 锈月酒馆里面：委托板与出去的门，没有地。两样的范围在 x 128 到 144 那一段叠着 ──

    private static readonly Room Tavern = new(
        [
            new Thing("Board", IsDoor: false, Position: new At(96, 0), Reach: new Box(64, -32, 144, 32), Words: Text[InteractPrompt.BoardKey]),
            new Thing(
                "Door", IsDoor: true, Position: new At(176, 0), Reach: new Box(128, -32, 208, 32), Words: DoorWords("rust_moon_tavern", "Door")),
        ],
        HasGround: false);

    private static readonly At CloserToBoard = new(132, 24);
    private static readonly At CloserToDoor = new(140, 24);
    private static readonly At Midway = new(136, 24);
    private static readonly At FarFromBoth = new(136, 96);

    // ── 酒馆区：锈月酒馆那一扇门，没有地 ──────────────────────────────

    private static readonly Room District = new(
        [
            new Thing(
                "RustMoonDoor", IsDoor: true, Position: new At(160, 32), Reach: new Box(136, 48, 184, 80),
                Words: DoorWords("tavern_district", "RustMoonDoor")),
        ],
        HasGround: false);

    private static readonly At AtTavernDoor = new(160, 64);
    private static readonly At AwayFromTavernDoor = new(160, 160);

    // ── 主路径 ────────────────────────────────────────────────────────

    [Fact]
    public void 主路径_基地里走到床边出睡觉按F是睡_站在床边点地是那一格_走开没有提示按F什么都不发生()
    {
        // 走进床的范围：床上方出提示，画 F、写床那一句；按 F 是睡。
        var atBed = Base.Look(AtBed);
        Assert.Equal("Bed", atBed.PromptOn);
        Assert.Equal("F", atBed.PromptKey);
        Assert.Equal(Text[InteractPrompt.BedKey], atBed.PromptWords);
        Assert.Equal(Use("Bed"), atBed.KeyPress);

        // 站在床边点左键：落到那一格，不睡。左键不看跟前有什么。
        Assert.Equal(OnCell, atBed.Click);

        // 走开：提示不见，按 F 什么都不发生，不落到地上；点左键照旧是那一格。
        var away = Base.Look(AwayFromBed);
        Assert.Null(away.PromptOn);
        Assert.Equal(NoEffect, away.KeyPress);
        Assert.Equal(OnCell, away.Click);
    }

    [Fact]
    public void 主路径_酒馆里站到门与委托板都够得着的地方_提示与按F都是近的那一样()
    {
        AssertBothInReach(CloserToBoard);
        AssertBothInReach(CloserToDoor);

        // 离板近：提示出在板上、写板那一句，按 F 开板。酒馆里没有地，点左键什么都不发生。
        var nearBoard = Tavern.Look(CloserToBoard);
        Assert.Equal("Board", nearBoard.PromptOn);
        Assert.Equal(Text[InteractPrompt.BoardKey], nearBoard.PromptWords);
        Assert.Equal(Use("Board"), nearBoard.KeyPress);
        Assert.Equal(NoEffect, nearBoard.Click);

        // 往门那边挪两步，离门近了：提示换到门上，写的是离开锈月酒馆那一句；按 F 出门。
        var nearDoor = Tavern.Look(CloserToDoor);
        Assert.Equal("Door", nearDoor.PromptOn);
        Assert.Equal(Fill(PassageWords.LeaveKey, "rust_moon_tavern"), nearDoor.PromptWords);
        Assert.Equal(Use("Door"), nearDoor.KeyPress);
    }

    [Fact]
    public void 手柄上_站到床边提示只写那一句不画键_下面键是睡_左面键是那一格_走开下面键什么都不发生()
    {
        var atBed = Base.LookOnGamepad(AtBed);
        Assert.Equal("Bed", atBed.PromptOn);
        Assert.Null(atBed.PromptKey);
        Assert.Equal(Text[InteractPrompt.BedKey], atBed.PromptWords);
        Assert.Equal(Use("Bed"), atBed.KeyPress);
        Assert.Equal(OnCell, atBed.Click);

        var away = Base.LookOnGamepad(AwayFromBed);
        Assert.Null(away.PromptOn);
        Assert.Equal(NoEffect, away.KeyPress);
        Assert.Equal(OnCell, away.Click);
    }

    [Fact]
    public void 城区里_走到锈月酒馆门口提示写着进入锈月酒馆按F进门_走开按F与点街面都什么都不发生()
    {
        var atDoor = District.Look(AtTavernDoor);
        Assert.Equal("RustMoonDoor", atDoor.PromptOn);
        Assert.Equal("F", atDoor.PromptKey);
        Assert.Equal(Fill(PassageWords.EnterKey, "rust_moon_tavern"), atDoor.PromptWords);
        Assert.Equal(Use("RustMoonDoor"), atDoor.KeyPress);

        // 走开：没有提示。城区里没有地，按 F 与点街面都什么都不发生。
        var away = District.Look(AwayFromTavernDoor);
        Assert.Null(away.PromptOn);
        Assert.Equal(NoEffect, away.KeyPress);
        Assert.Equal(NoEffect, away.Click);
    }

    // ── 失败路径 ──────────────────────────────────────────────────────

    /// <summary>离得远时按 F 用不了门，也用不了委托板：屏幕上看得到不等于够得着。</summary>
    [Fact]
    public void 失败路径_离门与委托板都远_没有提示_按F什么都不发生()
    {
        var far = Tavern.Look(FarFromBoth);

        Assert.Null(far.PromptOn);
        Assert.Equal(NoEffect, far.KeyPress);
        Assert.Equal(NoEffect, far.Click);
    }

    [Fact]
    public void 失败路径_两样一样近_不管先后每次挑同一样_提示也出在它上面()
    {
        // 先确认这一点两样都够得着、一样远，不然这一条什么都没判。
        AssertBothInReach(Midway);
        var board = Tavern.Things.Single(t => t.Id == "Board");
        var door = Tavern.Things.Single(t => t.Id == "Door");
        Assert.Equal(board.Position.DistanceTo(Midway), door.Position.DistanceTo(Midway));

        // 一样近按名字排，Board 在 Door 前面。按 F 用的就是提示上那一样。
        var tie = Tavern.Look(Midway);
        Assert.Equal("Board", tie.PromptOn);
        Assert.Equal(Use("Board"), tie.KeyPress);

        // 同一个局面，两样换个先后列，挑的还是同一样。
        Assert.Equal(tie, Tavern.Reversed().Look(Midway));
    }

    // ── 搭局面 ────────────────────────────────────────────────────────

    private static string Use(string id) => $"用 {id}";

    /// <summary>基地和城区里按下这个位是哪个动作：照工程里的绑定表找，同一个场合里一个位只有一个主人。</summary>
    private static string ActionOn(InputSymbol symbol) => InputBindings.Table
        .Where(entry => InputScenes.Of(entry.Key).HasFlag(InputScene.World) && entry.Value.Any(b => b.Symbol == symbol))
        .Select(entry => entry.Key)
        .Single();

    /// <summary>酒馆里这一点两样的范围都盖得到：不然「挑近的那一样」那几条什么都没判。</summary>
    private static void AssertBothInReach(At player) =>
        Assert.All(Tavern.Things, t => Assert.True(t.Reach.Contains(player), $"{t.Id} 的范围没盖到 {player}"));

    /// <summary>那张图上那扇门的提示那一句：照两边那两张图是建筑还是区域挑，与换图那一组写的是同一句。</summary>
    private static string DoorWords(string mapId, string doorId)
    {
        var here = Atlas.MapOf(mapId);
        var link = here.DoorOf(doorId) ?? throw new InvalidOperationException($"图「{mapId}」没有门「{doorId}」");
        return PassageWords.DoorWords(Text, here, Atlas.MapOf(link.ToMap));
    }

    /// <summary>文本表里那一句填上那张图的名字：用例判的是挑了哪一句、填了谁，不抄那一句的字。</summary>
    private static string Fill(string key, string mapId) =>
        string.Format(CultureInfo.InvariantCulture, Text[key], Text[Atlas.MapOf(mapId).NameKey]);

    private static TextCatalog ShippedText()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        return new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
    }

    /// <summary>世界里的一点，世界像素。</summary>
    private readonly record struct At(float X, float Y)
    {
        public float DistanceTo(At other)
        {
            var dx = X - other.X;
            var dy = Y - other.Y;
            return MathF.Sqrt((dx * dx) + (dy * dy));
        }
    }

    /// <summary>一个方框，左上角到右下角，边上也算在里面。</summary>
    private readonly record struct Box(float Left, float Top, float Right, float Bottom)
    {
        public bool Contains(At at) => at.X >= Left && at.X <= Right && at.Y >= Top && at.Y <= Bottom;
    }

    /// <summary>图上的一扇门或一样东西：叫什么、是不是门、摆在哪、人站进哪一块算够得着、提示上写哪一句。</summary>
    private sealed record Thing(string Id, bool IsDoor, At Position, Box Reach, string Words);

    /// <summary>这一刻屏上是什么样、按下去落到哪。</summary>
    /// <param name="PromptOn">提示出在哪一样上；不出提示是 <c>null</c>。</param>
    /// <param name="PromptKey">提示上画的键；不出提示或不画键（手柄上）是 <c>null</c>。</param>
    /// <param name="PromptWords">提示上键后面那一句；不出提示是 <c>null</c>。</param>
    /// <param name="KeyPress">这时按 F（手柄上是下面键）落到哪。</param>
    /// <param name="Click">这时点左键（手柄上是左面键）落到哪。</param>
    private sealed record Moment(string? PromptOn, string? PromptKey, string? PromptWords, string KeyPress, string Click);

    /// <summary>一张图：上面有哪几扇门、哪几样东西，有没有地。</summary>
    private sealed record Room(IReadOnlyList<Thing> Things, bool HasGround)
    {
        /// <summary>用键鼠：人站在这里。</summary>
        public Moment Look(At player) => LookWith(player, InputDeviceKind.KeyboardMouse, InputSymbol.KeyF, InputSymbol.MouseLeft);

        /// <summary>用手柄：人站在这里。</summary>
        public Moment LookOnGamepad(At player) =>
            LookWith(player, InputDeviceKind.Gamepad, InputSymbol.PadFaceBottom, InputSymbol.PadFaceLeft);

        /// <summary>同一张图，门与东西换成相反的先后列。</summary>
        public Room Reversed() => this with { Things = [.. Enumerable.Reverse(Things)] };

        private Moment LookWith(At player, InputDeviceKind device, InputSymbol thingKey, InputSymbol cellKey)
        {
            // 每帧那一问：提示出在按 F 会用的那一样上。
            var prompted = InteractPick.Pick(Candidates(player)) is { } on
                ? Things.Single(t => t.Id == on.Id && t.IsDoor == on.IsDoor)
                : null;
            var showsKey = prompted is not null && InteractPrompt.ShowsKey(device);

            return new Moment(
                PromptOn: prompted?.Id,
                PromptKey: showsKey ? InputHints.LabelOf(InteractPrompt.Key) : null,
                PromptWords: prompted?.Words,
                KeyPress: Press(player, thingKey),
                Click: Press(player, cellKey));
        }

        /// <summary>按下这个位落到哪：照它在基地和城区里是哪个动作。</summary>
        private string Press(At player, InputSymbol key) => ActionOn(key) switch
        {
            InputActions.Interact => InteractPick.Pick(Candidates(player)) is { } thing ? Use(thing.Id) : NoEffect,
            InputActions.ActOnCell => HasGround ? OnCell : NoEffect,
            var other => throw new InvalidOperationException($"{key} 在基地和城区里是 {other}，不是这份需求管的那两个键"),
        };

        private List<InteractPick.Candidate> Candidates(At player) =>
        [
            .. Things.Select(t => new InteractPick.Candidate(
                t.Id, t.IsDoor, InReach: t.Reach.Contains(player), Distance: t.Position.DistanceTo(player))),
        ];
    }
}
