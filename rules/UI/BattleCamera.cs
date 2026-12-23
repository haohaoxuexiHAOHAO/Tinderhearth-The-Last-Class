namespace Tinderhearth.Rules.UI;

/// <summary>世界里的一块矩形，世界像素：左上角加宽高。讨伐时的镜头拿它说要框住哪几格。</summary>
public readonly record struct WorldRect(int X, int Y, int Width, int Height)
{
    /// <summary>右边那条线，不含。</summary>
    public int Right => X + Width;

    /// <summary>下边那条线，不含。</summary>
    public int Bottom => Y + Height;

    /// <summary>把这几块都包进去的最小那一块。一块都没有当场抛。</summary>
    public static WorldRect Union(IReadOnlyList<WorldRect> rects)
    {
        ArgumentNullException.ThrowIfNull(rects);
        ArgumentOutOfRangeException.ThrowIfZero(rects.Count);
        var (left, top) = (rects.Min(r => r.X), rects.Min(r => r.Y));
        return new WorldRect(left, top, rects.Max(r => r.Right) - left, rects.Max(r => r.Bottom) - top);
    }
}

/// <summary>
/// 讨伐时的镜头：跟着轮到的人，要看的都在屏幕中间那一块里就不挪，快出去了才挪、挪到刚好框进来；玩家拖开了不跟他抢；
/// 平时不缩放，拖不出地图边（工作区根 desc/战斗规则.md 的「镜头」）。掉血的状态生效那一下临时拉近，那时镜头中心另算（<see cref="CloseUpCenter"/>）。
/// </summary>
/// <remarks>
/// 中间那一块是屏幕扣掉上下两排界面（<see cref="BattleScreenLayout.HudTopBand"/>、<see cref="BattleScreenLayout.HudBottomBand"/>），
/// 四边再各让 <see cref="BattleFeel.CameraMarginCells"/> 格。要框的几块包起来比那一块还大时，让它们正中对着那一块正中，两头露在外面的一样多。
///
/// 钳在地图里，四边都拖不出地图边（作者定的）：要框的人贴着地图边站时，镜头停在地图边上，他照样在屏幕里，
/// 正好在上下两排界面那几块底下时会被盖住一点。地图比屏幕小的那个方向，镜头一直对着地图正中，不挪，拖也拖不动。
///
/// 挪是滑过去（<see cref="Advance"/>）：每一帧走剩下那一截的一部分，越近越慢，最慢也有 <see cref="BattleFeel.CameraGlideMinPixelsPerSecond"/>，
/// 所以走得到头、不会越过去。要框的人自己在走时，调用方每一帧重新框（<see cref="Frame"/>），镜头跟着他滑。倍速把滑动一起加快。
///
/// 玩家按住中键拖开（<see cref="DragBy"/>）以后，框什么都不挪，直到调用方放开（<see cref="Release"/>）：按空格回到他、他点了走路或放技能、
/// 轮到下一个人。拖的那一下镜头正在滑也就地停下。
///
/// 规则层不认引擎：引擎层每一帧把视口多大告诉它（视口照窗口撑宽，宽不是定值，理由同 <see cref="CameraRig.SetLogicalViewport"/>），
/// 把中心抄进 Camera2D。中心一律交整像素，理由同 <see cref="CameraRig"/>：落在半个像素上像素格会画歪。
/// </remarks>
public sealed class BattleCamera
{
    private readonly WorldRect _world;
    private readonly int _margin;
    private int _viewWidth;
    private int _viewHeight;
    private double _x;
    private double _y;
    private (int X, int Y)? _target;

    /// <param name="world">地图那一块，世界像素：地面与墙合起来。</param>
    /// <param name="cellPixels">一格多少像素。</param>
    /// <param name="viewportWidth">视口宽，世界像素（平时不缩放，一个逻辑像素就是一个世界像素）。</param>
    /// <param name="viewportHeight">视口高。</param>
    public BattleCamera(WorldRect world, int cellPixels, int viewportWidth, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(world.Width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(world.Height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellPixels, 1);
        _world = world;
        _margin = BattleFeel.CameraMarginCells * cellPixels;
        SetViewport(viewportWidth, viewportHeight);
        (_x, _y) = (ClampX(world.X + (world.Width / 2)), ClampY(world.Y + (world.Height / 2)));
    }

    /// <summary>镜头中心的横坐标，整数世界像素。</summary>
    public int CenterX => (int)Math.Round(_x, MidpointRounding.AwayFromZero);

    /// <summary>镜头中心的纵坐标，整数世界像素。</summary>
    public int CenterY => (int)Math.Round(_y, MidpointRounding.AwayFromZero);

    /// <summary>正在滑过去。电脑控制的人等它滑完再动手。</summary>
    public bool IsGliding => _target is not null;

    /// <summary>玩家拖开了：框什么都不挪，直到 <see cref="Release"/>。</summary>
    public bool IsFree { get; private set; }

    /// <summary>
    /// 中间那一块在屏幕上占哪一块，屏幕像素（左上角是 0）：扣掉上下两排界面，四边再各让 <see cref="BattleFeel.CameraMarginCells"/> 格。
    /// </summary>
    public WorldRect MiddleArea => new(
        _margin,
        BattleScreenLayout.HudTopBand + _margin,
        _viewWidth - (2 * _margin),
        _viewHeight - BattleScreenLayout.HudTopBand - BattleScreenLayout.HudBottomBand - (2 * _margin));

    /// <summary>视口多大：每一帧给，窗口撑宽了跟着变。镜头与它正在滑去的那一处照新的视口重新钳进地图。</summary>
    public void SetViewport(int width, int height)
    {
        var middleWidth = width - (2 * _margin);
        var middleHeight = height - BattleScreenLayout.HudTopBand - BattleScreenLayout.HudBottomBand - (2 * _margin);
        if (middleWidth < 1 || middleHeight < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width), $"视口 {width}×{height} 扣掉上下两排界面与四边的留白，中间那一块就没了");
        }

        (_viewWidth, _viewHeight) = (width, height);
        (_x, _y) = (ClampX(_x), ClampY(_y));
        if (_target is { } target)
        {
            _target = ((int)ClampX(target.X), (int)ClampY(target.Y));
        }
    }

    /// <summary>当场对准这一块的正中，不滑：开打那一刻用。</summary>
    public void SnapTo(WorldRect focus)
    {
        _target = null;
        (_x, _y) = (ClampX(focus.X + (focus.Width / 2)), ClampY(focus.Y + (focus.Height / 2)));
    }

    /// <summary>
    /// 要看这几块：都在中间那一块里就不挪；有出去的，滑到刚好把它们框进来，挪得最少。玩家拖开了（<see cref="IsFree"/>）什么都不做。
    /// </summary>
    /// <returns>要挪：开始滑了。</returns>
    public bool Frame(IReadOnlyList<WorldRect> focus)
    {
        if (IsFree)
        {
            return false;
        }

        var (x, y) = FramedCenter(focus);
        if (x == CenterX && y == CenterY)
        {
            // 滑着的那一截也停下：要看的已经都在中间那一块里了。
            _target = null;
            (_x, _y) = (x, y);
            return false;
        }

        _target = (x, y);
        return true;
    }

    /// <summary>按空格回来：放开拖开的那一下，滑到这一块正中。</summary>
    /// <returns>要挪：开始滑了。</returns>
    public bool CenterOn(WorldRect focus)
    {
        IsFree = false;
        var x = (int)ClampX(focus.X + (focus.Width / 2));
        var y = (int)ClampY(focus.Y + (focus.Height / 2));
        if (x == CenterX && y == CenterY)
        {
            _target = null;
            return false;
        }

        _target = (x, y);
        return true;
    }

    /// <summary>
    /// 生效那一下拉近时镜头中心该在哪：对准这一块正中，照拉近后看得到的那么大钳进地图；拉近后一屏比地图还大的那个方向对着地图正中。
    /// 只算不挪：镜头自己的位置不变，拉回时回到原处。
    /// </summary>
    /// <remarks>照平时的视口钳不行：他贴着地图边站时，镜头停在离他快半屏的地方，拉近后看得到的那一块变小，他就出了屏幕。</remarks>
    /// <param name="focus">要看的那一块，世界像素。</param>
    /// <param name="zoom">拉近多少倍，至少 1（<see cref="StatusTrigger.ZoomFor"/>）。</param>
    public (int X, int Y) CloseUpCenter(WorldRect focus, double zoom)
    {
        if (!(double.IsFinite(zoom) && zoom >= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "拉近的倍数至少 1");
        }

        return (CloseUpAxis(focus.X + (focus.Width / 2), _viewWidth / zoom, _world.X, _world.Width),
                CloseUpAxis(focus.Y + (focus.Height / 2), _viewHeight / zoom, _world.Y, _world.Height));
    }

    /// <summary>玩家按住中键拖：镜头跟着手挪这么多，正在滑的就地停下，拖开以后框什么都不挪（<see cref="IsFree"/>）。钳在地图里。</summary>
    /// <param name="deltaX">往右挪几个世界像素，可以是小数：拉伸过的视口里一下鼠标挪动不一定是整像素。</param>
    /// <param name="deltaY">往下挪几个世界像素。</param>
    public void DragBy(double deltaX, double deltaY)
    {
        IsFree = true;
        _target = null;
        (_x, _y) = (ClampX(_x + deltaX), ClampY(_y + deltaY));
    }

    /// <summary>放开拖开的那一下：之后框什么照常挪。他点了走路或放技能、轮到下一个人时由调用方调。</summary>
    public void Release() => IsFree = false;

    /// <summary>往要去的那一处滑一帧。</summary>
    /// <param name="seconds">这一帧多久。</param>
    /// <param name="speed">这时候的倍速：滑得跟着快。</param>
    /// <returns>这一帧挪了。</returns>
    public bool Advance(double seconds, BattleSpeed speed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        if (_target is not { } target)
        {
            return false;
        }

        var factor = BattleSpeeds.Factor(speed);
        var (dx, dy) = (target.X - _x, target.Y - _y);
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        var eased = distance * (1 - Math.Exp(-seconds * factor / BattleFeel.CameraGlideTimeConstantSeconds));
        var step = Math.Max(eased, BattleFeel.CameraGlideMinPixelsPerSecond * factor * seconds);
        if (step >= distance)
        {
            (_x, _y) = (target.X, target.Y);
            _target = null;
            return distance > 0;
        }

        (_x, _y) = (_x + (dx / distance * step), _y + (dy / distance * step));
        return step > 0;
    }

    /// <summary>
    /// 要把这几块框进中间那一块，镜头中心该在哪：已经框着的那一个方向不挪；出去了的挪得最少；包起来比中间那一块还大的，
    /// 正中对着那一块正中。最后钳进地图。
    /// </summary>
    public (int X, int Y) FramedCenter(IReadOnlyList<WorldRect> focus)
    {
        var union = WorldRect.Union(focus);
        var middle = MiddleArea;
        var x = FrameAxis(CenterX, union.X, union.Right, _viewWidth / 2, middle.X, middle.Right);
        var y = FrameAxis(CenterY, union.Y, union.Bottom, _viewHeight / 2, middle.Y, middle.Bottom);
        return ((int)ClampX(x), (int)ClampY(y));
    }

    /// <summary>一个方向上：镜头中心落在哪个区间里，这一段就在中间那一块里；已经在区间里不挪，不在就挪到最近那一头。</summary>
    /// <param name="center">镜头中心现在在哪。</param>
    /// <param name="from">要框的那一段从哪起，世界像素。</param>
    /// <param name="to">到哪为止，不含。</param>
    /// <param name="half">视口一半，镜头中心到屏幕那条边多远。</param>
    /// <param name="middleFrom">中间那一块在屏幕上从哪起。</param>
    /// <param name="middleTo">到哪为止，不含。</param>
    internal static int FrameAxis(int center, int from, int to, int half, int middleFrom, int middleTo)
    {
        // 屏幕上的第 s 个像素在世界里是 center − half + s，于是 from ≥ center − half + middleFrom、to ≤ center − half + middleTo。
        var lowest = to + half - middleTo;
        var highest = from + half - middleFrom;
        if (lowest > highest)
        {
            return (int)Math.Round((lowest + highest) / 2.0, MidpointRounding.AwayFromZero);
        }

        return Math.Clamp(center, lowest, highest);
    }

    /// <summary>一个方向上照拉近后看得到的那么长钳进地图：两头各让一半，往大取整，不露出地图外那一条；放不下就对着地图正中。</summary>
    private static int CloseUpAxis(int center, double visible, int boundsFrom, int boundsSize)
    {
        var half = (int)Math.Ceiling(visible / 2);
        var lowest = boundsFrom + half;
        var highest = boundsFrom + boundsSize - half;
        return lowest > highest ? boundsFrom + (boundsSize / 2) : Math.Clamp(center, lowest, highest);
    }

    private double ClampX(double x) => ClampAxis(x, _viewWidth, _world.X, _world.Width);

    private double ClampY(double y) => ClampAxis(y, _viewHeight, _world.Y, _world.Height);

    /// <summary>钳进地图，照 <see cref="CameraRig"/> 的那一道：视口比地图还大的方向对着地图正中。</summary>
    private static double ClampAxis(double center, int visible, int boundsFrom, int boundsSize)
    {
        if (visible >= boundsSize)
        {
            return boundsFrom + (boundsSize / 2);
        }

        var half = visible / 2;
        return Math.Clamp(center, boundsFrom + half, boundsFrom + boundsSize - (visible - half));
    }
}
