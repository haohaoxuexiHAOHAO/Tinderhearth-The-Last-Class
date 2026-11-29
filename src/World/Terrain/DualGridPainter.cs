using Godot;
using Tinderhearth.Rules.Foundation.Terrain;

namespace Tinderhearth.World.Terrain;

/// <summary>
/// 双网格：作者在数据层刷地形，本类据此把显示层画出来。Godot 原生不支持这种画法，所以要这段代码。
/// </summary>
/// <remarks>
/// 作者刷的是地形编号，不是具体哪一张图。数据层的瓦片只回答「这一格是草还是土」，刷的时候完全
/// 不用管边缘，这正是双网格换来的东西。显示层往左上偏的那半格由代码算（见
/// <see cref="AlignDisplayLayer"/>），不是检查器里的参数。
///
/// 四个角涉及三种以上地形时报错，不猜一张凑上去。素材是按「一对地形」画的，三种碰在一个角上时
/// 没有任何一张是对的。这种情况靠地图纪律避免：让某两种地形之间总隔一圈别的。
///
/// 它是 <c>[Tool]</c> 脚本，因为显示层是算出来的，编辑器里看不见就等于盲刷地形。所以它订阅数据层
/// 的 <c>Changed</c> 信号，刷一笔跟着重画一次。配不全时编辑器里只警告、运行时才抛，理由见
/// <see cref="Report"/>。
/// </remarks>
[Tool]
public partial class DualGridPainter : Node
{
    /// <summary>作者刷的那一层。它自己不显示，存「每格是哪种地形」，水那几张标记瓦片上还挂着碰撞。</summary>
    /// <remarks>
    /// 藏起它用 <c>Visible</c>（场景面板里那只眼睛），不要关 <c>Enabled</c>：关掉的是整层，碰撞也在内，于是地面照常
    /// 画出来、水却走得进去。理由在设计仓 production/场景绘制约定.md 的「俯视里什么挡人」一节，关着时
    /// <see cref="CheckCollisionSetup"/> 报错。代码只读它每格的地形编号，不读那一格用的是哪张图。
    /// </remarks>
    [Export]
    public TileMapLayer? DataLayer { get; set; }

    /// <summary>玩家看到的那一层。代码往它上面画，作者不要手刷。</summary>
    [Export]
    public TileMapLayer? DisplayLayer { get; set; }

    /// <summary>数据层用的是第几个地形集。</summary>
    [Export]
    public int DataTerrainSet { get; set; }

    /// <summary>有哪几对地形各有一套 16 张。</summary>
    [Export]
    public DualGridPair[] Pairs { get; set; } = [];

    /// <summary>每种地形铺哪张纹理图。一项都没有时地面照双网格图原样画。</summary>
    /// <remarks>
    /// 声明了任意一项，数据层地形集里每一种地形都要有一项：一张纹理图，或勾上不铺。判在规则层
    /// （<see cref="TerrainFillCheck"/>），改完之后点「重画显示层」重新挂上。
    /// </remarks>
    [Export]
    public TerrainFill[] Fills { get; set; } = [];

    /// <summary>四角编码到图集格的映射表。下标是编码，值是图集里的格坐标。</summary>
    /// <remarks>
    /// 编码按「左上、右上、左下、右下」四位拼成 0 到 15，左上是最高位，0 表示那个角是
    /// <see cref="DualGridPair.TerrainA"/>。
    ///
    /// 这张表是从素材里量出来的，不是按某种规律排出来的：逐格取四角主色，推出各自是哪种组合，
    /// 各套顺序一致且 16 种恰好各一次。<c>tools/check_dualgrid.py</c> 把这张表解析出来与素材比对，
    /// 所以它仍然只有这一处。
    ///
    /// 所以素材里那 16 张的位置定下来之后不要再调换。调换要跟着改这张表，而漏改不报错，
    /// 表现只是边缘拼错，得对着图找是哪一张错了位。
    /// </remarks>
    private static readonly Vector2I[] CodeToAtlasOffset =
    [
        new(0, 3), // 0000 四角全是 A
        new(1, 3), // 0001
        new(0, 0), // 0010
        new(3, 0), // 0011
        new(0, 2), // 0100
        new(1, 0), // 0101
        new(2, 3), // 0110
        new(1, 1), // 0111
        new(3, 3), // 1000
        new(0, 1), // 1001
        new(3, 2), // 1010
        new(2, 0), // 1011
        new(1, 2), // 1100
        new(2, 2), // 1101
        new(3, 1), // 1110
        new(2, 1), // 1111 四角全是 B
    ];

    /// <summary>手动重画一次。改完 <see cref="Pairs"/> 或者图集之后点它。</summary>
    /// <remarks>
    /// 刷格子有 <c>Changed</c> 信号自动接住，但改导出属性不发信号，那时点这个按钮比重开场景快。
    /// </remarks>
    [ExportToolButton("重画显示层")]
    public Callable RepaintButton => Callable.From(RepaintFromButton);

    private TileMapLayer? _data;
    private TileMapLayer? _display;
    private bool _repaintQueued;
    private bool _reportedUncoveredCorner;

    /// <summary>编辑器存场景那一下先摘下来的纹理材质，存完挂回去。</summary>
    private Material? _heldForSave;

    /// <summary>这次重画时数据层占的范围。<see cref="TerrainAt"/> 拿它把范围外的角钳到边缘上。</summary>
    private Rect2I _used;

    public override void _Ready()
    {
        if (!TryBind(out var reason))
        {
            Report(reason);
            return;
        }

        _data!.Changed += OnDataLayerChanged;
        AlignDisplayLayer();
        Repaint();
        CheckCollisionSetup();
        ApplyFills();
    }

    // 离开再进树时 _Ready 不再跑：打仗时基地整棵摘下、打完挂回，编辑器里换场景标签页时大概也是这样（推断）。
    // 头一回进树早于 _Ready，那时数据层还没接上，交给 _Ready 订；之后每次进树在这里订回来。
    public override void _EnterTree()
    {
        if (_data is not null)
        {
            _data.Changed += OnDataLayerChanged;
        }
    }

    public override void _ExitTree()
    {
        if (_data is not null)
        {
            _data.Changed -= OnDataLayerChanged;
        }
    }

    /// <summary>编辑器存场景时先把代码挂的纹理材质摘下来，存完再挂回去。</summary>
    /// <remarks>
    /// 那个材质是照 <see cref="Fills"/> 现算的，进树时会重挂一次。存进场景文件只会多出一段跟着声明变的着色器代码，
    /// 改一次纹理场景文件就跟着变，而那一段没有人该手改。
    /// </remarks>
    public override void _Notification(int what)
    {
        if (what == NotificationEditorPreSave && _display is not null && IsFillMaterial(_display.Material))
        {
            _heldForSave = _display.Material;
            _display.Material = null;
        }
        else if (what == NotificationEditorPostSave && _display is not null && _heldForSave is not null)
        {
            _display.Material = _heldForSave;
            _heldForSave = null;
        }
    }

    /// <summary>检查器里那个按钮：重画显示层，并照 <see cref="Fills"/> 重新挂纹理材质。</summary>
    private void RepaintFromButton()
    {
        Repaint();
        if (_data is not null && _display is not null)
        {
            ApplyFills();
        }
    }

    /// <summary>数据层变了。不当场重画，延到这一帧末尾画一次。</summary>
    /// <remarks>
    /// 官方文档说这个信号在批量修改时会发得非常频繁，要求接它的函数别做复杂处理、考虑延到帧末。
    /// 而本类的重画是整层的，正属于复杂处理，所以用一个标记把一帧之内的多次变化合成一次。
    /// </remarks>
    private void OnDataLayerChanged()
    {
        if (_repaintQueued)
        {
            return;
        }

        _repaintQueued = true;
        Callable.From(FlushRepaint).CallDeferred();
    }

    private void FlushRepaint()
    {
        _repaintQueued = false;
        if (_data is not null && _display is not null)
        {
            Repaint();
        }
    }

    /// <summary>接线并校验；说不通就把原因写在 <paramref name="reason"/> 里。</summary>
    private bool TryBind(out string reason)
    {
        _data = null;
        _display = null;

        if (DataLayer is null)
        {
            reason = $"{nameof(DataLayer)} 没接上，它要的是刷地形那一层";
            return false;
        }

        if (DisplayLayer is null)
        {
            reason = $"{nameof(DisplayLayer)} 没接上，它要的是玩家看到那一层，代码往它上面画";
            return false;
        }

        if (DataLayer.TileSet is null || DisplayLayer.TileSet is null)
        {
            reason = "两层都要先有 TileSet";
            return false;
        }

        if (ReferenceEquals(DataLayer, DisplayLayer))
        {
            reason = "两格接的是同一层。双网格要两层，一层存数据、一层显示";
            return false;
        }

        if (Pairs.Length == 0)
        {
            reason = $"{nameof(Pairs)} 是空的。至少要一对地形，每对配一套 16 张";
            return false;
        }

        for (var i = 0; i < Pairs.Length; i++)
        {
            if (Pairs[i] is null)
            {
                reason = $"{nameof(Pairs)} 第 {i} 项是空的";
                return false;
            }

            try
            {
                Pairs[i].RequireConfigured(i);
            }
            catch (InvalidOperationException ex)
            {
                reason = ex.Message;
                return false;
            }
        }

        _data = DataLayer;
        _display = DisplayLayer;
        reason = "";
        return true;
    }

    /// <summary>配不全时怎么说：编辑器里只警告，运行时抛。</summary>
    /// <remarks>
    /// 编辑器里可能正配到一半，抛异常会让输出面板一直弹错误、挡住干活。而进了游戏还缺配置就是
    /// 真的缺，那时必须当场停，不许悄悄用一个兜底值跑下去。
    /// </remarks>
    private void Report(string reason)
    {
        var message = $"{nameof(DualGridPainter)}（节点 {Name}）：{reason}";
        if (Engine.IsEditorHint())
        {
            GD.PushWarning(message + "（配齐之后点检查器里那个「重画显示层」）");
            return;
        }

        throw new InvalidOperationException(message);
    }

    /// <summary>数据层的碰撞配得对不对。配错时编辑器里警告、运行时抛，几处一次全报。</summary>
    /// <remarks>
    /// 判在规则层（<see cref="TerrainCollisionCheck"/>），这里只把数据层的两个开关与 TileSet 里的每一张瓦片交过去。
    /// 只在进树时核一次，不跟着重画核：刷地形时每一笔都发 Changed，配到一半时输出面板会被同一条警告刷满。
    /// </remarks>
    private void CheckCollisionSetup()
    {
        var problems = TerrainCollisionCheck.Problems(
            _data!.Enabled, _data.CollisionEnabled, DataTerrainSet, [.. TilesOf(_data.TileSet)]);
        if (problems.Count > 0)
        {
            Report($"数据层（{_data.Name}）的碰撞有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
        }
    }

    /// <summary>照 <see cref="Fills"/> 给显示层挂上或摘掉地面纹理的材质。配错时与这个类其余几条同一个口径报。</summary>
    /// <remarks>
    /// 一项都没声明时摘掉代码挂的那一个，地面照双网格图原样画，并在输出面板说一句。声明了就从双网格图里读出各地形的
    /// 主色，连同声明交给 <see cref="TerrainFillCheck"/> 判。规矩在设计仓 production/场景绘制约定.md 的「双网格」一节。
    /// </remarks>
    private void ApplyFills()
    {
        if (Fills.Length == 0)
        {
            if (IsFillMaterial(_display!.Material))
            {
                _display.Material = null;
            }

            GD.Print($"[地形] {Name}：没配地面纹理，地面照双网格图原样画");
            return;
        }

        if (_display!.Material is not null && !IsFillMaterial(_display.Material))
        {
            Report($"显示层（{_display.Name}）上已经挂着一个材质。地面纹理的材质由代码挂，把那个材质清掉");
            return;
        }

        TileSet tileSet = _data!.TileSet;
        if (DataTerrainSet < 0 || DataTerrainSet >= tileSet.GetTerrainSetsCount())
        {
            Report($"{nameof(DataTerrainSet)} 是 {DataTerrainSet}，数据层的 TileSet 里没有这个地形集，读不出有哪几种地形");
            return;
        }

        Dictionary<int, Rgb8> keys = ReadKeys();
        FillTerrain[] terrains =
        [
            .. Enumerable.Range(0, tileSet.GetTerrainsCount(DataTerrainSet)).Select(terrain => new FillTerrain(
                terrain,
                tileSet.GetTerrainName(DataTerrainSet, terrain),
                keys.TryGetValue(terrain, out Rgb8 key) ? key : null)),
        ];
        FillDeclaration[] declarations =
        [
            .. Fills.Select((fill, index) => fill is null
                ? new FillDeclaration(index, Empty: true, Terrain: -1, HasTexture: false, NoFill: false, Width: 0, Height: 0)
                : new FillDeclaration(index, Empty: false, fill.Terrain, HasTexture: fill.Texture is not null, fill.NoFill,
                    Width: fill.Texture?.GetWidth() ?? 0, Height: fill.Texture?.GetHeight() ?? 0)),
        ];

        var problems = TerrainFillCheck.Problems(terrains, declarations, tileSet.TileSize.X);
        if (problems.Count > 0)
        {
            _display.Material = null;
            Report($"地面纹理有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems));
            return;
        }

        TerrainFill[] textured = [.. Fills.Where(fill => fill.Texture is not null)];
        _display.Material = textured.Length == 0 ? null : FillMaterial(textured, keys);
    }

    /// <summary>每种地形的主色：从认得它的第一套双网格图里四角全同那一张读左上角那个像素。</summary>
    /// <remarks>那一张整张纯色（<c>tools/check_dualgrid.py</c> 判），而且同一种地形各套同色，所以哪一套先读到都一样。</remarks>
    private Dictionary<int, Rgb8> ReadKeys()
    {
        var keys = new Dictionary<int, Rgb8>();
        foreach (DualGridPair pair in Pairs)
        {
            if (!_display!.TileSet.HasSource(pair.DisplaySourceId)
                || _display.TileSet.GetSource(pair.DisplaySourceId) is not TileSetAtlasSource { Texture: not null } atlas)
            {
                continue;
            }

            Image image = atlas.Texture.GetImage();
            if (image is null || image.IsCompressed())
            {
                continue;
            }

            foreach (var (terrain, code) in new[] { (pair.TerrainA, 0), (pair.TerrainB, CodeToAtlasOffset.Length - 1) })
            {
                Vector2I coords = pair.AtlasOrigin + CodeToAtlasOffset[code];
                if (keys.ContainsKey(terrain) || !atlas.HasTile(coords))
                {
                    continue;
                }

                Vector2I corner = atlas.GetTileTextureRegion(coords).Position;
                Color color = image.GetPixel(corner.X, corner.Y);
                keys[terrain] = new Rgb8((byte)color.R8, (byte)color.G8, (byte)color.B8);
            }
        }

        return keys;
    }

    /// <summary>按要铺的那几种地形现写一段着色器，填上各自的纹理图与主色。</summary>
    private static ShaderMaterial FillMaterial(TerrainFill[] textured, Dictionary<int, Rgb8> keys)
    {
        var material = new ShaderMaterial { Shader = new Shader { Code = TerrainFillShader.Code(textured.Length) } };
        material.SetMeta(TerrainFillShader.OwnerMeta, true);
        for (var slot = 0; slot < textured.Length; slot++)
        {
            Rgb8 key = keys[textured[slot].Terrain];
            material.SetShaderParameter(TerrainFillShader.TextureParam(slot), textured[slot].Texture!);
            material.SetShaderParameter(TerrainFillShader.KeyParam(slot), new Vector3I(key.R, key.G, key.B));
        }

        return material;
    }

    private static bool IsFillMaterial(Material? material) =>
        material is ShaderMaterial shaderMaterial && shaderMaterial.HasMeta(TerrainFillShader.OwnerMeta);

    /// <summary>TileSet 里每个图集源的每一张瓦片（含备选），各标了什么、带不带碰撞。</summary>
    private static IEnumerable<TerrainTile> TilesOf(TileSet tileSet)
    {
        var physicsLayers = tileSet.GetPhysicsLayersCount();
        for (var sourceIndex = 0; sourceIndex < tileSet.GetSourceCount(); sourceIndex++)
        {
            var sourceId = tileSet.GetSourceId(sourceIndex);
            if (tileSet.GetSource(sourceId) is not TileSetAtlasSource atlas)
            {
                continue;
            }

            for (var tileIndex = 0; tileIndex < atlas.GetTilesCount(); tileIndex++)
            {
                Vector2I coords = atlas.GetTileId(tileIndex);
                for (var altIndex = 0; altIndex < atlas.GetAlternativeTilesCount(coords); altIndex++)
                {
                    var alternative = atlas.GetAlternativeTileId(coords, altIndex);
                    TileData data = atlas.GetTileData(coords, alternative);
                    var marked = data.TerrainSet >= 0 && data.Terrain >= 0;
                    yield return new TerrainTile(
                        data.TerrainSet,
                        data.Terrain,
                        marked ? tileSet.GetTerrainName(data.TerrainSet, data.Terrain) : "",
                        TileLabel(atlas, sourceId, coords, alternative),
                        Enumerable.Range(0, physicsLayers).Any(layer => data.GetCollisionPolygonsCount(layer) > 0));
                }
            }
        }
    }

    /// <summary>一张瓦片在报错里怎么写：哪张图、第几个源、图集里哪一格，与 TileSet 面板里看到的对得上。</summary>
    private static string TileLabel(TileSetAtlasSource atlas, int sourceId, Vector2I coords, int alternative)
    {
        var picture = atlas.Texture is null ? "没有图" : atlas.Texture.ResourcePath.GetFile();
        var label = $"{picture}（源 {sourceId}）的 ({coords.X}, {coords.Y})";
        return alternative == 0 ? label : $"{label} 备选 {alternative}";
    }

    /// <summary>把显示层往左上挪半格。这是双网格的关键一步，不是摆位。</summary>
    /// <remarks>
    /// 这半格必须落在整数像素上。项目的基础格是 16，除得尽；格大小是奇数时会挪出半像素，
    /// 那和最近邻过滤、整数缩放对不上。所以除不尽时报错，不四舍五入过去。
    /// </remarks>
    private void AlignDisplayLayer()
    {
        Vector2I tile = _data!.TileSet.TileSize;
        if (tile.X % 2 != 0 || tile.Y % 2 != 0)
        {
            Report($"格大小 {tile} 有奇数边。双网格要往左上挪半格，奇数会挪出半像素");
            return;
        }

        _display!.Position = new Vector2(-tile.X / 2f, -tile.Y / 2f);
    }

    /// <summary>按数据层现在的内容重画整个显示层。</summary>
    /// <remarks>
    /// 整层重画，不做增量。改一格数据会影响它周围四格的显示，而「哪几格要跟着重画」算错了不报错，
    /// 只表现为某处边缘没跟着变。基地那个格数量级不值得为此优化。
    /// </remarks>
    public void Repaint()
    {
        // 重画按钮可能在还没接线时被点到，所以这里自己接一次，不假定 _Ready 已经跑过。
        if (_data is null || _display is null)
        {
            if (!TryBind(out var reason))
            {
                Report(reason);
                return;
            }

            AlignDisplayLayer();
        }

        _reportedUncoveredCorner = false;
        _display!.Clear();

        Rect2I used = _data!.GetUsedRect();
        if (used.Size == Vector2I.Zero)
        {
            return;
        }

        _used = used;

        // 显示层比数据层多一行一列，且只多在右下。显示格往左上挪了半格，所以第一行第一列那些格
        // 已经盖住了数据区上边与左边探出去的半格；右下那半格要再多一行一列才盖得住。
        // 注意 End 是开区间端点，所以末行末列的下标正好是 End 本身，再往外一格连一个角都挨不上。
        for (var y = used.Position.Y; y <= used.End.Y; y++)
        {
            for (var x = used.Position.X; x <= used.End.X; x++)
            {
                PaintDisplayCell(new Vector2I(x, y));
            }
        }
    }

    private void PaintDisplayCell(Vector2I cell)
    {
        // 显示层整层往左上挪了半格，所以显示格 (x,y) 的四个角正好落在数据层这四格的中心上。
        var corners = new[]
        {
            TerrainAt(cell + new Vector2I(-1, -1)),
            TerrainAt(cell + new Vector2I(0, -1)),
            TerrainAt(cell + new Vector2I(-1, 0)),
            TerrainAt(cell),
        };

        DualGridPair? pair = PairFor(corners, cell);
        if (pair is null)
        {
            return;
        }

        var code = 0;
        foreach (var terrain in corners)
        {
            code = (code << 1) | pair.BitOf(terrain);
        }

        _display!.SetCell(cell, pair.DisplaySourceId, pair.AtlasOrigin + CodeToAtlasOffset[code]);
    }

    /// <summary>某个数据格是哪种地形。范围外的按最近的边缘格算，范围内空着的算 -1。</summary>
    /// <remarks>
    /// 最外一圈显示格有一半角落在数据层范围之外（见 <see cref="Repaint"/>），那些角按最近的边缘格
    /// 取值，等于把地图边缘的地形往外延伸一格。不能让它们算 -1：-1 在
    /// <see cref="DualGridPair.BitOf"/> 那里得到 0，而 0 是地形 A，于是地图边上会凭空多出一条
    /// 地形 A 的镶边 —— 一片贴着地图边的深水，外面会被包上一圈浅水。
    ///
    /// 范围内的空格照旧算 -1。那是作者漏标，该让 <see cref="PairFor"/> 按原样处理，不在这里抹平。
    /// </remarks>
    private int TerrainAt(Vector2I cell)
    {
        Vector2I sample = cell.Clamp(_used.Position, _used.End - Vector2I.One);
        return _data!.GetCellTileData(sample) is TileData data && data.TerrainSet == DataTerrainSet
            ? data.Terrain
            : -1;
    }

    /// <summary>这四个角该用哪一对的素材。四角全空时返回 <c>null</c>，那一格不画。</summary>
    /// <remarks>
    /// 四个角只有一种地形时，任何认得它的那一对都行，所以取第一对。那一张是「四角全同」的图，
    /// 几套素材里画的是同一片地面。
    /// </remarks>
    private DualGridPair? PairFor(int[] corners, Vector2I cell)
    {
        var distinct = new List<int>();
        foreach (var terrain in corners)
        {
            if (terrain >= 0 && !distinct.Contains(terrain))
            {
                distinct.Add(terrain);
            }
        }

        if (distinct.Count == 0)
        {
            return null;
        }

        foreach (DualGridPair pair in Pairs)
        {
            var covered = true;
            foreach (var terrain in distinct)
            {
                if (!pair.Covers(terrain))
                {
                    covered = false;
                    break;
                }
            }

            if (covered)
            {
                return pair;
            }
        }

        // 一整片刷错时每格都报会把输出面板刷满，所以一次重画只报第一处。改完再刷一次就报下一处。
        if (!_reportedUncoveredCorner)
        {
            _reportedUncoveredCorner = true;
            Report($"显示格 {cell} 的四个角涉及地形 [{string.Join(", ", distinct)}]，"
                + "没有哪一对素材同时覆盖它们，因为素材只按成对的交接画。"
                + "要么给这一对补一套 16 张，要么改地图让这两种地形之间隔一圈别的");
        }

        return null;
    }
}
