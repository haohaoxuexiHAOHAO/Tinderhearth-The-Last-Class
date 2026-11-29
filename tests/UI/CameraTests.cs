using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>
/// 相机：跟随死区、缩放与视野、边界钳制、屏幕震动、演出接管，以及建造时的滚动与边缘推镜。
/// </summary>
/// <remarks>
/// 相机的失效全都不报错。死区写成 0 只表现为镜头有点抖；钳制少一边只表现为地图边上偶尔
/// 露白；演出忘了归还只表现为后面镜头不动了；震动开关没关死只表现为关了还是有点晃。
/// 这些在实机上都要凑巧遇到才看得见。
///
/// 手感数值本身不测，只测量纲与区间 —— 死区取多少屏幕像素只能实机收敛。所以测的是
/// 「演出缩放下除得尽」「落在算得出来的区间里」这类关系：改值不会失败，改坏关系才会。
/// </remarks>
public class CameraTests
{
    private static CameraRig Rig(int logicalWidth = UIMetrics.BaseWidth)
    {
        var rig = new CameraRig();
        rig.SetLogicalViewport(logicalWidth, UIMetrics.BaseHeight);
        return rig;
    }

    // ── 缩放与视野 ──────────────────────────────────────────────────────

    [Fact]
    public void 平时不缩放_有效视野就是逻辑分辨率()
    {
        // 基地、城区与战斗区域都是俯视、相机不缩放，见设计仓 production/像素绘制原则.md 的「像素基准」一节。
        var rig = Rig();

        Assert.Equal(1, rig.Zoom);
        Assert.Equal(UIMetrics.BaseWidth, rig.VisibleWidth);
        Assert.Equal(UIMetrics.BaseHeight, rig.VisibleHeight);
    }

    [Fact]
    public void 逻辑宽度撑开后视野跟着变而不是按六百四十算()
    {
        // 视口按 expand 拉伸时逻辑宽度是下限不是定值（实测 3840×2130 的窗口得到 649×360）。
        // 按 640 算钳制范围会让宽窗口上的镜头停得太早，地图边缘露白。
        var wide = Rig(logicalWidth: 649);

        Assert.Equal(649, wide.VisibleWidth);
        Assert.True(wide.VisibleWidth > UIMetrics.BaseWidth);
    }

    // ── 跟随死区 ────────────────────────────────────────────────────────

    [Fact]
    public void 角色在死区内移动镜头不动出了死区才跟()
    {
        var rig = Rig();
        rig.SnapTo(100, 100);
        var half = rig.DeadzoneHalfWidth;

        Assert.False(rig.Follow(100 + half, 100));      // 正好贴在死区边上：不动
        Assert.Equal(100, rig.CenterX);

        Assert.True(rig.Follow(100 + half + 1, 100));   // 出了一像素：跟一像素
        Assert.Equal(101, rig.CenterX);

        // 反方向同理，且镜头只挪到「目标刚好贴在死区边上」，不多不少。
        Assert.True(rig.Follow(0, 100));
        Assert.Equal(half, rig.CenterX);
    }

    // ── 边界钳制 ────────────────────────────────────────────────────────

    [Fact]
    public void 相机被钳在地图内视口不越出边界()
    {
        var rig = Rig();
        rig.SetWorldBounds(0, 0, 1000, 600);
        Assert.True(rig.ClampsHorizontally);
        Assert.True(rig.ClampsVertically);

        rig.SnapTo(-9999, -9999);
        Assert.Equal(rig.VisibleWidth / 2, rig.CenterX);         // 左上角贴边，视口左边缘正好在 0
        Assert.Equal(rig.VisibleHeight / 2, rig.CenterY);

        rig.SnapTo(9999, 9999);
        Assert.Equal(1000 - (rig.VisibleWidth / 2), rig.CenterX);
        Assert.Equal(600 - (rig.VisibleHeight / 2), rig.CenterY);

        // 断的不是「相机在边界内」而是「视口在边界内」，前者也会露白。
        Assert.True(rig.CenterX + (rig.VisibleWidth / 2) <= 1000);
        Assert.True(rig.CenterY + (rig.VisibleHeight / 2) <= 600);
    }

    [Fact]
    public void 视野比地图宽时居中而不是顶到一边()
    {
        // 这不是补丁：俯视 1 倍缩放下逻辑视野宽度已经是 640 的下限，而可建造区只有 640 世界像素
        // 宽 —— expand 撑开的宽窗口上视野真的会比地图宽。硬钳会把白边全挤到一侧。
        var rig = Rig(logicalWidth: 800);
        rig.SetWorldBounds(0, 0, 640, 480);

        Assert.False(rig.ClampsHorizontally);        // 横向没得钳
        Assert.True(rig.ClampsVertically);          // 纵向 360 < 480，仍要钳

        rig.SnapTo(0, 0);
        Assert.Equal(320, rig.CenterX);             // 居中，白边左右对称
        rig.SnapTo(9999, 9999);
        Assert.Equal(320, rig.CenterX);
        Assert.Equal(480 - (rig.VisibleHeight / 2), rig.CenterY);
    }

    [Fact]
    public void 没设地图边界时不钳制_测试与演出场景可以不设()
    {
        var rig = Rig();

        Assert.False(rig.HasWorldBounds);
        rig.SnapTo(-5000, 7000);
        Assert.Equal(-5000, rig.CenterX);
        Assert.Equal(7000, rig.CenterY);
    }

    // ── 屏幕震动 ────────────────────────────────────────────────────────

    [Fact]
    public void 震动位移是整数世界像素且幅度不超过登记值()
    {
        var rig = Rig();
        rig.Shake();

        Assert.True(rig.IsShaking);
        var maxScreen = 0;
        for (var i = 0; i < 8; i++)
        {
            maxScreen = Math.Max(maxScreen,
                Math.Max(Math.Abs(rig.ShakeOffsetX), Math.Abs(rig.ShakeOffsetY)) * rig.Zoom);
            rig.Advance(CameraFeel.ShakeSeconds / 8);
        }

        Assert.Equal(CameraFeel.ShakeAmplitudeScreenPx, maxScreen);
        Assert.False(rig.IsShaking);                // 到时自己停
        Assert.Equal(0, rig.ShakeOffsetX);
        Assert.Equal(0, rig.ShakeOffsetY);
    }

    [Fact]
    public void 关掉震动后重的那一组也不产生任何位移()
    {
        // 断的是位移恒为零，不是「幅度调小」。对晕动敏感的玩家要的是不动，调小仍然会动。
        var rig = Rig();
        rig.ShakeEnabled = false;
        rig.Shake();

        Assert.False(rig.IsShaking);
        for (var i = 0; i < 8; i++)
        {
            Assert.Equal(0, rig.ShakeOffsetX);
            Assert.Equal(0, rig.ShakeOffsetY);
            rig.Advance(CameraFeel.ShakeSeconds / 8);
        }
    }

    [Fact]
    public void 震动幅度除不尽演出缩放时抛而不是产生半像素()
    {
        // 演出把缩放覆盖成 2 时，奇数屏幕像素的幅度换算成世界像素就是半像素，而半像素会让最近邻采样把
        // 像素块切成宽窄不一的条（实测过）。那看起来只是「画面有点脏」，不报错。
        var zoomed = Rig();
        using var lease = zoomed.TakeOver("特写");
        lease.OverrideZoom(2);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => zoomed.Shake(3, CameraFeel.ShakeSeconds));
        Assert.Contains("除不尽", ex.Message);

        // 平时不缩放，任何整数都除得尽，所以同一个值平时合法 —— 抛的理由是缩放而不是奇偶。
        Rig().Shake(3, CameraFeel.ShakeSeconds);
    }

    // ── 演出接管 ────────────────────────────────────────────────────────

    [Fact]
    public void 演出接管期间跟随空转归还后跟随行为与接管前一致()
    {
        var rig = Rig();
        rig.SetWorldBounds(0, 0, 1000, 600);
        rig.SnapTo(500, 300);
        var zoomBefore = rig.Zoom;
        var halfBefore = rig.DeadzoneHalfWidth;

        var lease = rig.TakeOver("开场：主角混在难民里等安全扫描");
        Assert.True(rig.IsUnderCutsceneControl);
        Assert.Equal("开场：主角混在难民里等安全扫描", rig.CutsceneReason);

        // 演出把能改的都改一遍
        lease.OverrideZoom(4);
        rig.ShakeEnabled = false;
        rig.SetWorldBounds(0, 0, 4000, 4000);
        lease.MoveTo(3000, 3000);

        Assert.False(rig.Follow(700, 300));         // 接管期间跟随空转，不排队
        Assert.Equal(3000, rig.CenterX);

        lease.Release();

        Assert.False(rig.IsUnderCutsceneControl);
        Assert.Equal("", rig.CutsceneReason);
        Assert.Equal(zoomBefore, rig.Zoom);         // 缩放还原
        Assert.True(rig.ShakeEnabled);              // 震动开关还原
        Assert.Equal(halfBefore, rig.DeadzoneHalfWidth);

        // 归还后第一次跟随直接对准目标（不补那段横移），且钳制回到接管前那张地图。
        rig.Follow(600, 300);
        Assert.Equal(600, rig.CenterX);
        rig.SnapTo(9999, 9999);
        Assert.Equal(1000 - (rig.VisibleWidth / 2), rig.CenterX);

        // 死区仍是接管前那个：贴边不动，出一像素跟一像素。
        rig.SnapTo(500, 300);
        Assert.False(rig.Follow(500 + halfBefore, 300));
        Assert.True(rig.Follow(500 + halfBefore + 1, 300));
    }

    [Fact]
    public void 重复接管抛而不是让第二段演出静默顶掉第一段()
    {
        var rig = Rig();
        using var first = rig.TakeOver("教学关开场");

        var ex = Assert.Throws<InvalidOperationException>(() => rig.TakeOver("对话特写"));
        Assert.Contains("教学关开场", ex.Message);      // 说得出是谁还握着
        Assert.Contains("对话特写", ex.Message);
    }

    [Fact]
    public void 接管期间绕过凭据驱动相机会抛()
    {
        var rig = Rig();
        using var lease = rig.TakeOver("对话特写");

        var ex = Assert.Throws<InvalidOperationException>(() => rig.SnapTo(0, 0));
        Assert.Contains("凭据", ex.Message);
    }

    [Fact]
    public void 归还幂等且using能让抛异常的演出也归还()
    {
        var rig = Rig();

        var lease = rig.TakeOver("演出脚本中途抛异常");
        lease.Release();
        lease.Release();                                    // 再还一次不抛
        Assert.False(rig.IsUnderCutsceneControl);
        Assert.Throws<InvalidOperationException>(() => lease.MoveTo(0, 0));

        // 写成局部函数而不是 lambda：只含 throw 的块 lambda 会被重载解析挑去
        // Assert.Throws<T>(Func<Task>)，而那个重载已标记 obsolete，编译当场失败。
        void 中途抛异常的演出()
        {
            using (rig.TakeOver("这段演出会抛"))
            {
                throw new InvalidDataException("演出脚本炸了");
            }
        }

        Assert.Throws<InvalidDataException>(中途抛异常的演出);
        Assert.False(rig.IsUnderCutsceneControl);           // using 仍然归还了
    }

    [Fact]
    public void 演出缩放只接受正整数()
    {
        var rig = Rig();
        using var lease = rig.TakeOver("特写");

        lease.OverrideZoom(4);
        Assert.Equal(4, rig.Zoom);
        Assert.Equal(160, rig.VisibleWidth);                // 640 / 4

        Assert.Throws<ArgumentOutOfRangeException>(() => lease.OverrideZoom(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => lease.OverrideZoom(-2));
    }

    [Fact]
    public void 接管必须写明用途()
    {
        // 没有用途的接管在卡住时无法指认责任方 —— 而「忘了归还」正是这套接口要防的头号故障。
        Assert.Throws<ArgumentException>(() => Rig().TakeOver("  "));
    }

    // ── 建造：滚动与边缘推镜 ────────────────────────────────────────────

    [Fact]
    public void 慢速滚动不会卡住不动_不足一像素攒着()
    {
        // 位置只暴露整数世界像素，所以慢速滚动若直接取整就永远是 0 —— 表现为「推方向没反应」。
        var rig = Rig();
        rig.SnapTo(0, 0);

        Assert.False(rig.Scroll(0.4, 0));
        Assert.False(rig.Scroll(0.4, 0));
        Assert.True(rig.Scroll(0.4, 0));
        Assert.Equal(1, rig.CenterX);
    }

    [Fact]
    public void 角色靠近可建造区边缘时朝那条边推镜()
    {
        var rig = Rig();
        rig.SetWorldBounds(-320, -240, 1280, 960);      // 地图比可建造区大，留出推镜的余地
        rig.SetBuildableArea(0, 0, 640, 480);
        rig.SnapTo(320, 240);

        // 角色贴到可建造区左边缘之内 margin 格
        Assert.True(rig.PushFromEdge(actorX: 20, actorY: 240, seconds: 1.0));
        Assert.Equal(320 - CameraFeel.EdgePushPixelsPerSecond, rig.CenterX);
        Assert.Equal(240, rig.CenterY);                 // 纵向没靠近，不动

        // 角色在正中：不推。贴边继续推也不该有反馈，见 GridCursor.Move 的注释。
        rig.SnapTo(320, 240);
        Assert.False(rig.PushFromEdge(320, 240, 1.0));
        Assert.Equal(320, rig.CenterX);

        // 右下角同时靠近两条边，两轴一起推
        rig.SnapTo(320, 240);
        Assert.True(rig.PushFromEdge(640 - 1, 480 - 1, 1.0));
        Assert.Equal(320 + CameraFeel.EdgePushPixelsPerSecond, rig.CenterX);
        Assert.Equal(240 + CameraFeel.EdgePushPixelsPerSecond, rig.CenterY);
    }

    [Fact]
    public void 没设可建造区就推镜会抛而不是静默不动()
    {
        // 静默不动会让「忘了从配置读尺寸」和「角色确实不在边上」长得一模一样。
        var rig = Rig();
        var ex = Assert.Throws<InvalidOperationException>(() => rig.PushFromEdge(0, 0, 1.0));
        Assert.Contains("可建造区", ex.Message);
    }

    [Fact]
    public void 建造靠滚动与推镜而不是缩放()
    {
        // 建造不做缩放。所以除演出接管之外没有任何改缩放的入口 ——
        // 这条测的是接口形状：不握凭据就改不了缩放。
        var rig = Rig();
        Assert.Equal(1, rig.Zoom);
        rig.SetBuildableArea(0, 0, 640, 480);
        rig.Scroll(CameraFeel.ScrollPixelsPerSecond * 0.5, 0);
        rig.PushFromEdge(10, 240, 0.1);
        Assert.Equal(1, rig.Zoom);                      // 滚动与推镜都不碰缩放
    }

    [Fact]
    public void 演出接管期间建造滚动与推镜都空转()
    {
        var rig = Rig();
        rig.SetBuildableArea(0, 0, 640, 480);
        using var lease = rig.TakeOver("建造完成的展示镜头");
        lease.MoveTo(100, 100);

        Assert.False(rig.Scroll(50, 50));
        Assert.False(rig.PushFromEdge(0, 0, 1.0));
        Assert.Equal(100, rig.CenterX);
    }

    // ── 手感初值的量纲与区间 ────────────────────────────────────────────

    [Fact]
    public void 死区落在算得出来的区间里()
    {
        // 上限：角色始终留在画面中间那一半，即死区半宽 ≤ 视野半宽的一半。
        var halfViewX = UIMetrics.BaseWidth / 2;
        var halfViewY = UIMetrics.BaseHeight / 2;
        Assert.InRange(CameraFeel.DeadzoneHalfWidthScreenPx, UIMetrics.Grid, halfViewX / 2);
        Assert.InRange(CameraFeel.DeadzoneHalfHeightScreenPx, UIMetrics.Grid, halfViewY / 2);

        // 竖向视野本来就比横向窄，所以竖向死区不该比横向宽。
        Assert.True(CameraFeel.DeadzoneHalfHeightScreenPx <= CameraFeel.DeadzoneHalfWidthScreenPx);
    }

    [Fact]
    public void 震动幅度与时长落在算得出来的区间里()
    {
        // 幅度下限是「表达得出来的最小位移」，一个世界像素；上限是「别把角色晃出死区」。
        Assert.InRange(CameraFeel.ShakeAmplitudeScreenPx, 1, CameraFeel.DeadzoneHalfHeightScreenPx);

        // 时长：短于一个震动周期只会看到一次跳动；长过四分之一秒会盖住玩家下一次操作的反馈。
        Assert.InRange(CameraFeel.ShakeSeconds, 0.05, 0.25);
        Assert.True(CameraFeel.ShakeSeconds * CameraFeel.ShakeHertz >= 2,
            "时长内装不下一个完整震动周期，玩家看到的是一次跳动而不是震动");
    }

    [Fact]
    public void 推镜与滚动速度落在算得出来的区间里()
    {
        // 触发余量必须小于视野的半高（竖向比横向窄），否则一进场就在推镜。
        Assert.True(CameraFeel.EdgePushMarginPixels < UIMetrics.BaseHeight / 2);
        Assert.Equal(CameraFeel.EdgePushMarginCells * UIMetrics.BaseUnit,
            CameraFeel.EdgePushMarginPixels);

        // 推镜是提示不是操作，所以比手动滚动慢。
        Assert.True(CameraFeel.EdgePushPixelsPerSecond < CameraFeel.ScrollPixelsPerSecond);

        // 横穿一屏不该久到让人不耐烦：按这个速度走完 640 世界像素不超过 4 秒。
        Assert.True(CameraFeel.ScrollPixelsPerSecond >= UIMetrics.BaseWidth / 4);
    }
}
