using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Maps;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>加载页：一整屏，写去哪（出发或回家），图没画写「暂无」；至少停配置里那么久，停够了报一声。作者在 UIRoot 下面摆的，挂在遮罩层。</summary>
/// <remarks>
/// 出发与回家各过一张（工作区根 desc/战斗规则.md 的「准备页」）。它在一个单独的场景里，由基地里的换图那一方造、挂、拿走
/// （<see cref="World.Maps.MapTravel"/>）：往哪去在挂上之前给，停多久从配置读（<see cref="MapConfig.LoadingMinSeconds"/>）。
/// 停够了之后换哪个场景、什么时候换都归换图那一方，这一页只报一声（<see cref="Elapsed"/>）。
///
/// 等的那一段在本节点的每帧回调里数，不另开计时器：这一页拿走了就不再数，关掉游戏时不会有一个等完了的回调落到已经释放的东西上。
/// 下一个场景在这一页挂上之前已经载入、核过了：出发那一下要先核那一块战斗区域装不装得下这一趟，核不过就不出发，人还在酒馆里。
/// 所以这一页只停、不载入，载入用了多久由换图那一方打在日志里。
///
/// 场景里的节点是灰盒，美术画好之后作者照自己的眼光重搭，节点名照旧。那一张图代码不读，没画时挂「暂无」（<see cref="NotDrawnYetRect"/>）。
/// </remarks>
public sealed partial class LoadingScreen : Control, IPlacedUI
{
    private double _minSeconds;
    private double _waited;
    private bool _counting;

    /// <summary>写去哪的那一行。</summary>
    [Export]
    public Label? Title { get; set; }

    /// <summary>素材资源：那一行要像素字体，从这里装（<see cref="PixelTheme"/>）。接的是 <c>assets/self-drawn/ui/ui_art.tres</c>。</summary>
    [Export]
    public UIArt? Art { get; set; }

    /// <summary>这一页挂在遮罩层：换场景时盖住一切。</summary>
    public UILayer Layer => UILayer.Curtain;

    /// <summary>往哪去。挂上场景之前由换图那一方给，没给当场报错。</summary>
    public LoadingDestination? Destination { get; set; }

    /// <summary>停够了配置里那么久：换图那一方接着换下一个场景。一页只报一次。</summary>
    public event Action? Elapsed;

    public override void _Ready()
    {
        // 先停掉每帧回调，全部核过、字也写上了再开始数：_Ready 抛出之后引擎照旧每帧调它。
        SetProcess(false);
        var title = Title ?? throw new InvalidOperationException(
            $"{nameof(LoadingScreen)}（节点 {Name}）的 {nameof(Title)} 没接上 —— 要写去哪的那一行（一个 Label）");
        var art = UIArtGuard.Require(Art, $"{nameof(LoadingScreen)}（节点 {Name}）");
        var destination = Destination ?? throw new InvalidOperationException(
            $"{nameof(LoadingScreen)}（节点 {Name}）挂上之前没给往哪去 —— 加载页由基地里的换图那一方造、挂，单独跑这个场景时没人给，写不出去哪");

        var catalog = ContentBootstrap.BuildCatalog();
        _minSeconds = MapConfig.Load(catalog).LoadingMinSeconds;
        TextCatalog text = ContentBootstrap.LoadText(catalog);

        // 像素主题没有一处替整个场景装，这里不装的话，那一行字退回引擎默认字体，而那不报错。
        Theme = PixelTheme.Install(art, out _);
        title.Text = text[LoadingPage.TitleKeyOf(destination)];
        GD.Print("[加载页] ", title.Text, "：至少停 ", _minSeconds, " 秒");
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        // 头一回调到时，那一帧的时长可能落在这一页画出来之前（在那一帧的处理之前挂上时就是这样），不算它停的：
        // 宁可多停一帧，不少停一帧（实测：连它一起算，屏上画出来的比配置的少一帧）。
        if (!_counting)
        {
            _counting = true;
            return;
        }

        _waited += delta;
        if (_waited < _minSeconds)
        {
            return;
        }

        SetProcess(false);
        GD.Print("[加载页] 停了 ", Math.Round(_waited, 3), " 秒，换下一个场景");
        Elapsed?.Invoke();
    }
}
