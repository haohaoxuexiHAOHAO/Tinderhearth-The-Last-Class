using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 讨伐时的镜头：要看的都在中间那一块里就不挪，出去了挪得最少，框不下的正中对着正中；四边都钳在地图里，
/// 地图比屏幕小的方向一直对着正中；拖开了框什么都不挪，放开了照常；滑得到头、不越过去、交整像素，倍速滑得更快；
/// 生效那一下拉近时照拉近后看得到的那么大钳，只算不挪。
/// </summary>
/// <remarks>
/// 一格 16 像素，屏幕 640×360，地图 56×34 格（896×544），与灰盒那块战斗区域一样大。中间那一块：上边扣掉上面那一排里最高的那一块
/// （出手顺序那一队与右上角写任务目标那块羊皮纸一样高，56），下边扣掉技能栏那一排（60），四边再各让 <see cref="BattleFeel.CameraMarginCells"/> 格（<see cref="Margin"/>）。
/// 下面的期望照这几个数现算，四边让几格是起步值，调了它这里不用改。
/// </remarks>
public class BattleCameraTests
{
    private const int Cell = 16;
    private const int Width = UIMetrics.BaseWidth;
    private const int Height = UIMetrics.BaseHeight;
    private const int Top = 56;
    private const int Bottom = 60;
    private const int Margin = BattleFeel.CameraMarginCells * Cell;
    private static readonly WorldRect Map = new(0, 0, 56 * Cell, 34 * Cell);

    /// <summary>中间那一块在屏幕上的四条边。</summary>
    private const int MiddleLeft = Margin;
    private const int MiddleRight = Width - Margin;
    private const int MiddleTop = Top + Margin;
    private const int MiddleBottom = Height - Bottom - Margin;

    [Fact]
    public void 中间那一块扣掉上下两排界面_四边再各让几格()
    {
        var camera = new BattleCamera(Map, Cell, Width, Height);

        Assert.Equal(new WorldRect(MiddleLeft, MiddleTop, MiddleRight - MiddleLeft, MiddleBottom - MiddleTop), camera.MiddleArea);
        Assert.Equal(Top, BattleScreenLayout.HudTopBand);
        Assert.Equal(Bottom, BattleScreenLayout.HudBottomBand);
    }

    [Fact]
    public void 上下两排界面兜得住那几块_中间那一块不压界面()
    {
        // 屏幕上边那几块的下边、下边那几块的上边，都在两排界面以内。
        Assert.True(BattleScreenLayout.TurnOrderRect(BattleScreenLayout.TurnOrderCapacity, Width).Bottom <= Top);
        Assert.True(BattleScreenLayout.InfoRect.Bottom <= Top);
        Assert.True(BattleScreenLayout.ObjectiveRect(Width).Bottom <= Top);
        // 行动力那一句只改那一行的宽，不改它在哪一行：给多宽都一样。
        Assert.True(BattleScreenLayout.StatusLineRect(5, 9, 60, Width, Height).Y >= Height - Bottom);
        Assert.True(BattleScreenLayout.SkillBarRect(5, Width, Height).Y >= Height - Bottom);
        Assert.True(BattleScreenLayout.ViewsRect(2, Height).Y >= Height - Bottom);
    }

    [Fact]
    public void 要看的都在中间那一块里就不挪()
    {
        var camera = Centered(448, 272);

        Assert.False(camera.Frame([CellAt(448, 272)]));
        Assert.False(camera.IsGliding);
        Assert.Equal((448, 272), (camera.CenterX, camera.CenterY));
    }

    [Fact]
    public void 出去了挪得最少_刚好把它框进中间那一块()
    {
        var camera = Centered(448, 272);

        // 屏幕左边在世界里是 448 − 320，中间那一块的右边在世界里是那里加 MiddleRight；这一格到 816 为止，差多少挪多少。
        var right = CellAt(800, 272);
        Assert.Equal((448 + (816 - (448 - 320 + MiddleRight)), 272), camera.FramedCenter([right]));

        // 往下出去的：屏幕上边在世界里是 272 − 180，这一格到 400 为止。
        var below = CellAt(448, 384);
        Assert.Equal((448, 272 + (400 - (272 - 180 + MiddleBottom))), camera.FramedCenter([below]));
    }

    [Fact]
    public void 几块一起框_都要在里面()
    {
        var camera = Centered(448, 272);
        var actor = CellAt(448, 272);
        var target = CellAt(800, 272);

        var (x, _) = camera.FramedCenter([actor, target]);
        var left = x - (Width / 2);
        Assert.True(actor.X >= left + MiddleLeft && target.Right <= left + MiddleRight);
    }

    [Fact]
    public void 包起来比中间那一块还大_正中对着那一块正中()
    {
        var camera = Centered(448, 272);
        var high = CellAt(448, 100);
        var low = CellAt(448, 400);

        var (_, y) = camera.FramedCenter([high, low]);

        // 包起来那一块正中是 (100 + 416) / 2 = 258，要落在中间那一块正中（屏幕上 (MiddleTop + MiddleBottom) / 2）。
        Assert.Equal(258 - ((MiddleTop + MiddleBottom) / 2) + (Height / 2), y);
    }

    [Fact]
    public void 四边都钳在地图边_贴着地图边的那一头不再挪()
    {
        var camera = Centered(448, 272);

        // 左上角那一格要框进中间那一块得挪出地图，钳住：镜头停在看得到地图左上角的那一处，那一格照样在屏幕里。
        Assert.Equal((Width / 2, Height / 2), camera.FramedCenter([CellAt(16, 16)]));

        camera.DragBy(-10_000, 10_000);
        Assert.Equal((Width / 2, Map.Bottom - (Height / 2)), (camera.CenterX, camera.CenterY));
    }

    [Fact]
    public void 地图比屏幕小的方向一直对着地图正中_拖也拖不动()
    {
        // 讨伐那一间屋：18×12 格，288×192，一屏放得下。
        var room = new WorldRect(0, 0, 18 * Cell, 12 * Cell);
        var camera = new BattleCamera(room, Cell, Width, Height);

        Assert.Equal((144, 96), (camera.CenterX, camera.CenterY));
        Assert.False(camera.Frame([CellAt(256, 160)]));
        camera.DragBy(300, -300);
        Assert.Equal((144, 96), (camera.CenterX, camera.CenterY));
    }

    [Fact]
    public void 拖开以后框什么都不挪_放开了照常()
    {
        var camera = Centered(448, 272);
        camera.DragBy(-40, 0);
        Assert.True(camera.IsFree);
        Assert.Equal(408, camera.CenterX);

        Assert.False(camera.Frame([CellAt(800, 272)]));
        Assert.Equal(408, camera.CenterX);

        camera.Release();
        Assert.True(camera.Frame([CellAt(800, 272)]));
    }

    [Fact]
    public void 正在滑的时候一拖就停下()
    {
        var camera = Centered(448, 272);
        Assert.True(camera.Frame([CellAt(800, 272)]));
        camera.Advance(0.016, BattleSpeed.Normal);
        var stoppedAt = camera.CenterX;

        camera.DragBy(0, 0);
        Assert.False(camera.IsGliding);
        camera.Advance(1, BattleSpeed.Normal);
        Assert.Equal(stoppedAt, camera.CenterX);
    }

    [Fact]
    public void 按空格回到他_放开拖开的那一下_滑到他正中()
    {
        var camera = Centered(448, 272);
        camera.DragBy(200, 0);

        Assert.True(camera.CenterOn(CellAt(448, 272)));
        Assert.False(camera.IsFree);
        GlideToEnd(camera, BattleSpeed.Normal);
        Assert.Equal((456, 280), (camera.CenterX, camera.CenterY));
    }

    [Fact]
    public void 滑得到头_不越过去_每一帧都是整像素()
    {
        var camera = Centered(448, 272);
        var far = CellAt(800, 384);
        var (goalX, goalY) = camera.FramedCenter([far]);
        Assert.True(camera.Frame([far]));
        var frames = 0;
        var last = (camera.CenterX, camera.CenterY);
        while (camera.IsGliding)
        {
            camera.Advance(1 / 60.0, BattleSpeed.Normal);
            Assert.True(camera.CenterX <= goalX && camera.CenterY <= goalY, "越过了要去的那一处");
            Assert.True(camera.CenterX >= last.CenterX && camera.CenterY >= last.CenterY, "往回走了");
            last = (camera.CenterX, camera.CenterY);
            frames++;
            Assert.True(frames < 600, "十秒还没滑到");
        }

        Assert.Equal((goalX, goalY), (camera.CenterX, camera.CenterY));
    }

    [Fact]
    public void 倍速滑得更快()
    {
        var target = CellAt(800, 272);
        var normal = Centered(448, 272);
        var triple = Centered(448, 272);
        normal.Frame([target]);
        triple.Frame([target]);

        Assert.True(GlideToEnd(triple, BattleSpeed.Triple) < GlideToEnd(normal, BattleSpeed.Normal));
    }

    [Fact]
    public void 窗口撑宽了照新的视口钳()
    {
        var camera = new BattleCamera(Map, Cell, Width, Height);
        camera.DragBy(10_000, 0);
        Assert.Equal(Map.Right - (Width / 2), camera.CenterX);

        camera.SetViewport(649, Height);

        Assert.Equal(Map.Right - (649 - (649 / 2)), camera.CenterX);
    }

    [Fact]
    public void 视口小到中间那一块没了当场抛()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BattleCamera(Map, Cell, Width, Top + Bottom + (2 * Margin)));
    }

    [Fact]
    public void 拉近时对准那一块正中_照拉近后看得到的那么大钳进地图()
    {
        var camera = Centered(448, 272);

        // 地图中间那一块：对准它的正中，两个方向都碰不到地图边。
        Assert.Equal((448, 272), camera.CloseUpCenter(new WorldRect(432, 256, 32, 32), 1.5));

        // 贴着左边站的：平时的镜头停在 320，照那一处拉近 1.5 倍，看得到的那一段（320 ± 213.3）够不着他那一块（8 到 40）。
        // 照拉近后看得到的那么宽钳，两头各让 214，镜头停在 214，他那一块在看得到的那一段里面。
        camera.SnapTo(CellAt(16, 272));
        Assert.Equal(320, camera.CenterX);
        var halfSeen = Width / 1.5 / 2;
        Assert.True(8 < camera.CenterX - halfSeen);
        var (x, _) = camera.CloseUpCenter(new WorldRect(8, 264, 32, 32), 1.5);
        Assert.Equal(214, x);
        Assert.True(8 >= x - halfSeen && 40 <= x + halfSeen);
    }

    [Fact]
    public void 拉近后一屏比地图还大的方向对着地图正中()
    {
        // 讨伐那一间屋 288×192：拉近 1.5 倍看得到约 427×240，两个方向都比屋大；拉近 2 倍看得到 320×180，竖着比屋小，照钳。
        var room = new WorldRect(0, 0, 18 * Cell, 12 * Cell);
        var camera = new BattleCamera(room, Cell, Width, Height);
        var top = new WorldRect(120, -16, 32, 32);

        Assert.Equal((144, 96), camera.CloseUpCenter(top, 1.5));
        Assert.Equal((144, 90), camera.CloseUpCenter(top, 2));
    }

    [Fact]
    public void 拉近只算不挪_镜头自己的位置不变()
    {
        var camera = Centered(448, 272);

        camera.CloseUpCenter(new WorldRect(8, 8, 32, 32), 2);

        Assert.Equal((448, 272), (camera.CenterX, camera.CenterY));
        Assert.False(camera.IsGliding);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void 拉近的倍数小于1当场抛(double zoom)
    {
        var camera = Centered(448, 272);

        Assert.Throws<ArgumentOutOfRangeException>(() => camera.CloseUpCenter(CellAt(448, 272), zoom));
    }

    /// <summary>一台对着 (x, y) 的镜头：先对准那一格的正中，那一格左上角就是 (x − 8, y − 8)。</summary>
    private static BattleCamera Centered(int x, int y)
    {
        var camera = new BattleCamera(Map, Cell, Width, Height);
        camera.SnapTo(new WorldRect(x - (Cell / 2), y - (Cell / 2), Cell, Cell));
        Assert.Equal((x, y), (camera.CenterX, camera.CenterY));
        return camera;
    }

    /// <summary>左上角在 (x, y) 的那一格。</summary>
    private static WorldRect CellAt(int x, int y) => new(x, y, Cell, Cell);

    /// <summary>一帧一帧滑到头，交回滑了几帧。</summary>
    private static int GlideToEnd(BattleCamera camera, BattleSpeed speed)
    {
        var frames = 0;
        while (camera.IsGliding)
        {
            camera.Advance(1 / 60.0, speed);
            frames++;
            Assert.True(frames < 600, "十秒还没滑到");
        }

        return frames;
    }
}
