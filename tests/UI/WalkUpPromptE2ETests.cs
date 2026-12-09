using System.Globalization;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Tests.Foundation;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 走近了出按键提示那份需求的端到端：基地里走到床边、走开、点地、点床；酒馆里站到门与委托板都够得着的地方、离得远远地点；
/// 酒馆区里走到门口、走开。每一步都看提示出在哪一样上、写哪一句，按 F 与点左键各落到哪，指针画哪一张、框画不画。
/// </summary>
/// <remarks>
/// 规则在工作区根 desc/按键操作.md 的「在基地和城区里」。提示上的字读工程里的文本表，门那边是哪张图读工程里的图表，只读不写。
///
/// 人站没站进范围、指针在没在它上面，在引擎里由碰撞区域判；这里每一块用一个方框代替，摆在哪与灰盒无关，只为凑出那几种局面。
/// 每一步怎么问挑法，照接到节点上那一半（代码仓 src/World/Maps/MapInteraction.cs）：每帧那一问在键鼠上看指针、手柄上不看；
/// 按键那一下不看指针，左键那一下看点下去那一点；落到地上那一种，没有地的图上什么都不发生。
///
/// 挑法与它翻成的提示、指针与框，各自的边界在 InteractPickTests 与 InteractPromptTests；这里只把它们串起来，看几样说的是不是同一件事。
/// </remarks>
public class WalkUpPromptE2ETests
{
    private const string OnCell = "落到那一格";
    private const string NoEffect = "什么都不发生";

    private static readonly TextCatalog Text = ShippedText();
    private static readonly MapAtlas Atlas = MapAtlasTests.Load();

    // ── 基地：一张床，有地 ──────────────────────────────────────────

    private static readonly Room Base = new(
        [
            new Thing(
                "Bed", IsDoor: false, Position: new At(64, 32),
                Reach: new Box(40, 48, 88, 80), Hit: new Box(48, 16, 80, 48), Words: Text[InteractPrompt.BedKey]),
        ],
        HasGround: true);

    private static readonly At AtBed = new(64, 64);
    private static readonly At AwayFromBed = new(64, 160);
    private static readonly At OnBed = new(64, 32);
    private static readonly At OnSoil = new(128, 64);

    // ── 锈月酒馆里面：委托板与出去的门，没有地。两样的范围在 x 128 到 144 那一段叠着 ──

    private static readonly Room Tavern = new(
        [
            new Thing(
                "Board", IsDoor: false, Position: new At(96, 0),
                Reach: new Box(64, -32, 144, 32), Hit: new Box(88, -8, 104, 8), Words: Text[InteractPrompt.BoardKey]),
            new Thing(
                "Door", IsDoor: true, Position: new At(176, 0),
                Reach: new Box(128, -32, 208, 32), Hit: new Box(168, -8, 184, 8), Words: DoorWords("rust_moon_tavern", "Door")),
        ],
        HasGround: false);

    private static readonly At CloserToBoard = new(132, 24);
    private static readonly At CloserToDoor = new(140, 24);
    private static readonly At Midway = new(136, 24);
    private static readonly At FarFromBoth = new(136, 96);
    private static readonly At OnBoard = new(96, 0);
    private static readonly At OnDoor = new(176, 0);
    private static readonly At OnFloor = new(136, 64);

    // ── 酒馆区：锈月酒馆那一扇门，没有地 ──────────────────────────────

    private static readonly Room District = new(
        [
            new Thing(
                "RustMoonDoor", IsDoor: true, Position: new At(160, 32),
                Reach: new Box(136, 48, 184, 80), Hit: new Box(144, 16, 176, 48), Words: DoorWords("tavern_district", "RustMoonDoor")),
        ],
        HasGround: false);

    private static readonly At AtTavernDoor = new(160, 64);
    private static readonly At AwayFromTavernDoor = new(160, 160);
    private static readonly At OnStreet = new(64, 64);

    // ── 主路径 ────────────────────────────────────────────────────────

    [Fact]
    public void 主路径_基地里走到床边出睡觉按F是睡_走开没有提示按F落到那一格_站在床边点地是那一格点床是睡()
    {
        // 走进床的范围：床上方出提示，画键、写床那一句；按 F 是睡。
        var atBed = Base.Look(AtBed, OnSoil);
        Assert.Equal("Bed", atBed.PromptOn);
        Assert.True(atBed.PromptShowsKey);
        Assert.Equal(Text[InteractPrompt.BedKey], atBed.PromptWords);
        Assert.Equal(Use("Bed"), atBed.KeyPress);

        // 走开：提示不见，按 F 落到那一格。
        var away = Base.Look(AwayFromBed, OnSoil);
        Assert.Null(away.PromptOn);
        Assert.Equal(OnCell, away.KeyPress);
        Assert.True(away.CellFrame);

        // 回到床边，点旁边一格地：落到那一格，不是睡。提示照旧写着睡，框画在指着的那一格上，指针是箭头。
        var clickSoil = Base.Look(AtBed, OnSoil);
        Assert.Equal(OnCell, clickSoil.Click);
        Assert.Equal("Bed", clickSoil.PromptOn);
        Assert.True(clickSoil.CellFrame);
        Assert.Equal(InteractPrompt.PointerShape.Arrow, clickSoil.Pointer);

        // 再点床：是睡。指着床时指针是手形，框不画。
        var clickBed = Base.Look(AtBed, OnBed);
        Assert.Equal(Use("Bed"), clickBed.Click);
        Assert.Equal(InteractPrompt.PointerShape.Hand, clickBed.Pointer);
        Assert.False(clickBed.CellFrame);
    }

    [Fact]
    public void 主路径_酒馆里站到门与委托板都够得着的地方_提示与按F都是近的那一样_点左键照指着的那一样()
    {
        AssertBothInReach(CloserToBoard);
        AssertBothInReach(CloserToDoor);

        // 离板近：提示出在板上、写板那一句，按 F 开板。
        var nearBoard = Tavern.Look(CloserToBoard, OnFloor);
        Assert.Equal("Board", nearBoard.PromptOn);
        Assert.Equal(Text[InteractPrompt.BoardKey], nearBoard.PromptWords);
        Assert.Equal(Use("Board"), nearBoard.KeyPress);

        // 往门那边挪两步，离门近了：提示换到门上，写的是离开锈月酒馆那一句；按 F 出门。
        var nearDoor = Tavern.Look(CloserToDoor, OnFloor);
        Assert.Equal("Door", nearDoor.PromptOn);
        Assert.Equal(Fill(PassageWords.LeaveKey, "rust_moon_tavern"), nearDoor.PromptWords);
        Assert.Equal(Use("Door"), nearDoor.KeyPress);

        // 鼠标不看哪样近：离板近时点门是出门，指着门是手形；提示照旧在板上，按 F 照旧开板。
        var clickDoor = Tavern.Look(CloserToBoard, OnDoor);
        Assert.Equal(Use("Door"), clickDoor.Click);
        Assert.Equal(InteractPrompt.PointerShape.Hand, clickDoor.Pointer);
        Assert.Equal("Board", clickDoor.PromptOn);
        Assert.Equal(Use("Board"), clickDoor.KeyPress);
    }

    [Fact]
    public void 手柄上_站到床边提示只写那一句不画键_框不画_交互键是睡_走开框回来()
    {
        var atBed = Base.LookOnGamepad(AtBed);
        Assert.Equal("Bed", atBed.PromptOn);
        Assert.False(atBed.PromptShowsKey);
        Assert.Equal(Text[InteractPrompt.BedKey], atBed.PromptWords);
        Assert.Equal(Use("Bed"), atBed.KeyPress);
        Assert.False(atBed.CellFrame);
        Assert.Null(atBed.Click);
        Assert.Equal(InteractPrompt.PointerShape.Arrow, atBed.Pointer);

        var away = Base.LookOnGamepad(AwayFromBed);
        Assert.Null(away.PromptOn);
        Assert.Equal(OnCell, away.KeyPress);
        Assert.True(away.CellFrame);
    }

    [Fact]
    public void 城区里_走到锈月酒馆门口提示写着进入锈月酒馆按F进门_一样都不够得着时按F什么都不发生()
    {
        var atDoor = District.Look(AtTavernDoor, OnStreet);
        Assert.Equal("RustMoonDoor", atDoor.PromptOn);
        Assert.True(atDoor.PromptShowsKey);
        Assert.Equal(Fill(PassageWords.EnterKey, "rust_moon_tavern"), atDoor.PromptWords);
        Assert.Equal(Use("RustMoonDoor"), atDoor.KeyPress);

        // 走开：没有提示。城区里没有地，按 F 与点街面都什么都不发生，也没有框。
        var away = District.Look(AwayFromTavernDoor, OnStreet);
        Assert.Null(away.PromptOn);
        Assert.Equal(NoEffect, away.KeyPress);
        Assert.Equal(NoEffect, away.Click);
        Assert.False(away.CellFrame);
        Assert.Equal(InteractPrompt.PointerShape.Arrow, away.Pointer);
    }

    // ── 失败路径 ──────────────────────────────────────────────────────

    /// <summary>屏幕上看得到就点得动，等于一次免费传送；有地的图上也不落到它底下那一格。指针先说了点下去不起作用。</summary>
    [Fact]
    public void 失败路径_离得远点门点委托板点床_什么都不发生也不落到底下那一格_指针是禁止那张()
    {
        AssertNothingHappens(Tavern.Look(FarFromBoth, OnDoor));
        AssertNothingHappens(Tavern.Look(FarFromBoth, OnBoard));
        AssertNothingHappens(Base.Look(AwayFromBed, OnBed));

        static void AssertNothingHappens(Moment far)
        {
            Assert.Null(far.PromptOn);
            Assert.Equal(NoEffect, far.Click);
            Assert.Equal(InteractPrompt.PointerShape.Blocked, far.Pointer);
            Assert.False(far.CellFrame);
        }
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
        var tie = Tavern.Look(Midway, OnFloor);
        Assert.Equal("Board", tie.PromptOn);
        Assert.Equal(Use("Board"), tie.KeyPress);

        // 同一个局面，两样换个先后列，挑的还是同一样。
        Assert.Equal(tie, Tavern.Reversed().Look(Midway, OnFloor));
    }

    // ── 搭局面 ────────────────────────────────────────────────────────

    private static string Use(string id) => $"用 {id}";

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

    /// <summary>图上的一扇门或一样东西：叫什么、是不是门、摆在哪、人站进哪一块算够得着、点哪一块算点到它、提示上写哪一句。</summary>
    private sealed record Thing(string Id, bool IsDoor, At Position, Box Reach, Box Hit, string Words);

    /// <summary>这一刻屏上是什么样、按下去落到哪。</summary>
    /// <param name="PromptOn">提示出在哪一样上；不出提示是 <c>null</c>。</param>
    /// <param name="PromptShowsKey">提示上画不画键。</param>
    /// <param name="PromptWords">提示上键后面那一句；不出提示是 <c>null</c>。</param>
    /// <param name="KeyPress">这时按 F（手柄上是交互键）落到哪。</param>
    /// <param name="Click">这时在指针那里点左键落到哪；手柄上没有这一下，是 <c>null</c>。</param>
    /// <param name="Pointer">指针画哪一张。</param>
    /// <param name="CellFrame">当前操作格那个框画不画；没有地的图上没有这个框。</param>
    private sealed record Moment(
        string? PromptOn,
        bool PromptShowsKey,
        string? PromptWords,
        string KeyPress,
        string? Click,
        InteractPrompt.PointerShape Pointer,
        bool CellFrame);

    /// <summary>一张图：上面有哪几扇门、哪几样东西，有没有地。</summary>
    private sealed record Room(IReadOnlyList<Thing> Things, bool HasGround)
    {
        /// <summary>用键鼠：人站在这里，鼠标指着那里。</summary>
        public Moment Look(At player, At pointer) => LookWith(player, pointer, InputDeviceKind.KeyboardMouse);

        /// <summary>用手柄：人站在这里。手柄上没有指针。</summary>
        public Moment LookOnGamepad(At player) => LookWith(player, null, InputDeviceKind.Gamepad);

        /// <summary>同一张图，门与东西换成相反的先后列。</summary>
        public Room Reversed() => this with { Things = [.. Enumerable.Reverse(Things)] };

        private Moment LookWith(At player, At? mouse, InputDeviceKind device)
        {
            // 每帧那一问：键鼠上看指针，手柄上不看。
            var shown = Candidates(player, mouse);
            var prompted = InteractPick.Prompted(shown) is { } on
                ? Things.Single(t => t.Id == on.Id && t.IsDoor == on.IsDoor)
                : null;

            // 按下去那一下：按键不看指针，左键看点下去那一点。
            var key = InteractPick.Pick(Candidates(player, null), InteractPick.Press.Key);
            var click = mouse is { } at ? Outcome(InteractPick.Pick(Candidates(player, at), InteractPick.Press.Pointer)) : null;

            return new Moment(
                PromptOn: prompted?.Id,
                PromptShowsKey: prompted is not null && InteractPrompt.ShowsKey(device),
                PromptWords: prompted?.Words,
                KeyPress: Outcome(key),
                Click: click,
                Pointer: mouse is null ? InteractPrompt.PointerShape.Arrow : InteractPrompt.PointerOf(shown),
                CellFrame: HasGround && InteractPrompt.CellFrameShown(shown, device));
        }

        private List<InteractPick.Candidate> Candidates(At player, At? pointer) =>
        [
            .. Things.Select(t => new InteractPick.Candidate(
                t.Id,
                t.IsDoor,
                InReach: t.Reach.Contains(player),
                UnderPointer: pointer is { } at && t.Hit.Contains(at),
                Distance: t.Position.DistanceTo(player))),
        ];

        /// <summary>挑中的那一种落到这张图上是什么：落到地上那一种，没有地的图上什么都不发生。</summary>
        private string Outcome(InteractPick.Choice choice) => choice.Target switch
        {
            InteractPick.Target.Thing => Use(choice.Thing!.Value.Id),
            InteractPick.Target.Ground when HasGround => OnCell,
            _ => NoEffect,
        };
    }
}
