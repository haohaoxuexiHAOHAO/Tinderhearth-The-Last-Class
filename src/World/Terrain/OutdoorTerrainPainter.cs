using Godot;
using Tinderhearth.Rules.Foundation.Terrain;

namespace Tinderhearth.World.Terrain;

/// <summary>
/// 室外地形：作者在数据层刷每一格是哪种地形，本类照图块表把显示层画出来，一种地形一层。
/// </summary>
/// <remarks>
/// 四层照叠放顺序从下往上叠，每一层取图块表上哪一格判在规则层（<see cref="OutdoorLayers"/>），排法在 <see cref="OutdoorSheetLayout"/>。
/// 显示层整层往左上错开半格，由代码设，不是检查器里的参数（见 <see cref="Align"/>）。
///
/// 它是 <c>[Tool]</c> 脚本：显示层是算出来的，编辑器里看不见就等于盲刷地形，所以编辑器里刷一笔就重画一次（见 <see cref="_Process"/>）。
/// 接线不对时编辑器里只警告、运行时才抛，几处一次全报，理由见 <see cref="Report"/>。
/// </remarks>
[Tool]
public partial class OutdoorTerrainPainter : Node
{
    /// <summary>作者刷的那一层。它自己不显示，存每格是哪种地形，水那几张标记瓦片上还挂着碰撞。</summary>
    /// <remarks>
    /// 藏起它用 Visible（场景面板里那只眼睛），不要关 Enabled：关掉的是整层，碰撞也在内，于是地面照常画出来、水却走得进去。
    /// 理由在设计仓 production/场景绘制约定.md 的「俯视里什么挡人」一节，关着时载入就报错。代码只读每格标的地形编号。
    /// </remarks>
    [Export]
    public TileMapLayer? DataLayer { get; set; }

    /// <summary>数据层那份 TileSet 里，四种地形在第几个地形集上；-1 是没填。</summary>
    [Export]
    public int DataTerrainSet { get; set; } = -1;

    /// <summary>显示层那份 TileSet 里，图块表那个源的 ID；-1 是没填。</summary>
    [Export]
    public int SheetSourceId { get; set; } = -1;

    /// <summary>画裸土的那一层，四层里最下面那一层。代码往它上面画，作者不要手刷；另外三层同样。</summary>
    [Export]
    public TileMapLayer? DirtLayer { get; set; }

    /// <summary>裸土是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int DirtTerrain { get; set; } = -1;

    /// <summary>画草的那一层，叠在裸土那一层上面。</summary>
    [Export]
    public TileMapLayer? GrassLayer { get; set; }

    /// <summary>草是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int GrassTerrain { get; set; } = -1;

    /// <summary>画浅水的那一层，叠在草那一层上面。</summary>
    [Export]
    public TileMapLayer? ShallowLayer { get; set; }

    /// <summary>浅水是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int ShallowTerrain { get; set; } = -1;

    /// <summary>画深水的那一层，四层里最上面那一层。</summary>
    [Export]
    public TileMapLayer? DeepLayer { get; set; }

    /// <summary>深水是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int DeepTerrain { get; set; } = -1;

    /// <summary>重核接线、重画一次。改完检查器里这几格，或者改了显示层那份 TileSet 之后点它。</summary>
    /// <remarks>刷格子会自己跟着重画；改检查器里的值不会，那时点这个按钮比重开场景快。</remarks>
    [ExportToolButton("重画显示层")]
    public Callable RepaintButton => Callable.From(Bind);

    private static readonly IReadOnlySet<SheetCell> NoCells = new HashSet<SheetCell>();

    /// <summary>核过接线的数据层；没核过、或者没核过去时是 <c>null</c>，那时不画。</summary>
    /// <remarks>
    /// 编辑器重新编译 C# 之后会重建这个实例，只还原类型是 Godot 认得的字段（Godot 4.7.2 源码 ScriptSerializationGenerator.cs）。
    /// 所以字段只留它与 <see cref="_painted"/>，四层与地形编号每次重画从检查器那几格现读：存成元组数组或 C# 字典的话，
    /// 重新编译之后回来是空的，刷一笔不再跟着画，也不报错。
    /// </remarks>
    private TileMapLayer? _data;

    /// <summary>上一次重画时数据层的格子数据，编辑器里每一帧拿它比。</summary>
    private byte[] _painted = [];

    public override void _Ready() => Bind();

    /// <summary>编辑器里每一帧比一次数据层的格子，变了就重画四层。</summary>
    /// <remarks>
    /// 不订数据层的 Changed 信号：TileMapLayer 的 set_cell 不发它（Godot 4.7.2 源码 scene/2d/tile_map_layer.cpp，无头实测也是），
    /// 而编辑器里刷格子、油漆桶走的都是 set_cell。比的是数据层存进场景文件的那一串格子数据，基地那个格数量级每帧比一次花不了什么。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (_data is not null && IsInstanceValid(_data) && !_data.TileMapData.AsSpan().SequenceEqual(_painted))
        {
            Repaint();
        }
    }

    /// <summary>核接线；对了就把四层画出来。不对的几处连同数据层的碰撞一起报。</summary>
    /// <remarks>
    /// 只在进树时与点按钮时核，不跟着重画核：刷地形时每一笔都要重画，配到一半时输出面板会被同一条警告刷满。
    /// 碰撞判在规则层（<see cref="TerrainCollisionCheck"/>），这里只把数据层的两个开关与 TileSet 里的每一张瓦片交过去。
    /// </remarks>
    private void Bind()
    {
        _data = null;

        // 运行时没有人刷数据层，用不着每一帧比。编辑器里刚挂上脚本时 _Ready 大概不跑（推断），点按钮走到这里也要开起来。
        SetProcess(Engine.IsEditorHint());

        var problems = new List<string>(OutdoorWiringCheck.Problems(ReadWiring()));
        if (problems.Count == 0)
        {
            _data = DataLayer!;
            Align();
            Repaint();
        }

        if (DataLayer?.TileSet is { } dataTiles)
        {
            problems.AddRange(TerrainCollisionCheck.Problems(
                DataLayer.Enabled, DataLayer.CollisionEnabled, DataTerrainSet, [.. TilesOf(dataTiles)]));
        }

        if (problems.Count > 0)
        {
            Report(problems);
        }
    }

    /// <summary>配不对时怎么说：编辑器里只警告，运行时抛。</summary>
    /// <remarks>
    /// 编辑器里可能正配到一半，抛异常会让输出面板一直弹错误、挡住干活。而进了游戏还配不对就是
    /// 真的配错了，那时必须当场停，不许悄悄画一片空地跑下去。
    /// </remarks>
    private void Report(IReadOnlyList<string> problems)
    {
        var message = $"{nameof(OutdoorTerrainPainter)}（节点 {Name}）有 {problems.Count} 处不对：\n  " + string.Join("\n  ", problems);
        if (Engine.IsEditorHint())
        {
            GD.PushWarning(message + "\n  配齐之后点检查器里那个「重画显示层」");
            return;
        }

        throw new InvalidOperationException(message);
    }

    /// <summary>把检查器里接的全部读成规则层看得懂的样子。每一格的叫法照检查器里显示的写，报错里点的名字才对得上。</summary>
    private OutdoorWiring ReadWiring() => new(
        DataField: nameof(DataLayer).Capitalize(), Data: Wire(DataLayer),
        TerrainSetField: nameof(DataTerrainSet).Capitalize(), TerrainSet: DataTerrainSet,
        SheetField: nameof(SheetSourceId).Capitalize(), SheetSource: SheetSourceId,
        Terrains:
        [
            Slot(OutdoorTerrain.Dirt, nameof(DirtLayer), DirtLayer, nameof(DirtTerrain), DirtTerrain),
            Slot(OutdoorTerrain.Grass, nameof(GrassLayer), GrassLayer, nameof(GrassTerrain), GrassTerrain),
            Slot(OutdoorTerrain.Shallow, nameof(ShallowLayer), ShallowLayer, nameof(ShallowTerrain), ShallowTerrain),
            Slot(OutdoorTerrain.Deep, nameof(DeepLayer), DeepLayer, nameof(DeepTerrain), DeepTerrain),
        ]);

    private TerrainSlots Slot(OutdoorTerrain terrain, string layerField, TileMapLayer? layer, string terrainField, int dataTerrain) =>
        new(terrain,
            LayerField: layerField.Capitalize(),
            Layer: layer is null ? null : new WiredLayer(layer.Name, layer.GetInstanceId(), SheetOf(layer.TileSet)),
            TerrainField: terrainField.Capitalize(),
            DataTerrain: dataTerrain);

    private static WiredDataLayer? Wire(TileMapLayer? layer)
    {
        if (layer is null)
        {
            return null;
        }

        if (layer.TileSet is not { } tileSet)
        {
            return new WiredDataLayer(layer.Name, layer.GetInstanceId(), TerrainSets: null, TileWidth: 0, TileHeight: 0);
        }

        IReadOnlyList<string> NamesIn(int set) =>
            [.. Enumerable.Range(0, tileSet.GetTerrainsCount(set)).Select(terrain => tileSet.GetTerrainName(set, terrain))];

        return new WiredDataLayer(
            layer.Name,
            layer.GetInstanceId(),
            TerrainSets: [.. Enumerable.Range(0, tileSet.GetTerrainSetsCount()).Select(NamesIn)],
            TileWidth: tileSet.TileSize.X,
            TileHeight: tileSet.TileSize.Y);
    }

    /// <summary>一层显示层的 TileSet 里，图块表那个源是什么样、建了哪几格；那一层没有 TileSet 是 <c>null</c>。</summary>
    private WiredSheet? SheetOf(TileSet? tileSet)
    {
        if (tileSet is null)
        {
            return null;
        }

        var id = tileSet.GetInstanceId();
        if (SheetSourceId < 0 || !tileSet.HasSource(SheetSourceId))
        {
            return new WiredSheet(id, SheetSourceState.Missing, NoCells);
        }

        if (tileSet.GetSource(SheetSourceId) is not TileSetAtlasSource atlas)
        {
            return new WiredSheet(id, SheetSourceState.NotAtlas, NoCells);
        }

        if (atlas.Texture is null)
        {
            return new WiredSheet(id, SheetSourceState.NoTexture, NoCells);
        }

        HashSet<SheetCell> tiles =
        [
            .. Enumerable.Range(0, atlas.GetTilesCount()).Select(atlas.GetTileId).Select(cell => new SheetCell(cell.X, cell.Y)),
        ];
        return new WiredSheet(id, SheetSourceState.Ready, tiles);
    }

    /// <summary>把四层显示层往左上错开半格，对齐数据层。这是这套画法的关键一步，不是摆位。</summary>
    /// <remarks>
    /// 错开之后，每个显示格的四个角正好落在四个数据格的中心上。对的是数据层在世界里的位置，所以显示层挂在哪个父节点下都一样。
    /// 半格要落在整数像素上；格大小有奇数边的，接线那一步已经报了。
    /// </remarks>
    private void Align()
    {
        Vector2I tile = _data!.TileSet.TileSize;
        var half = new Vector2(tile.X / 2, tile.Y / 2);
        foreach (var (_, layer) in Layers())
        {
            layer.GlobalPosition = _data.GlobalPosition - half;
        }
    }

    /// <summary>四层各画哪一种地形，照叠放顺序，从检查器那几格现读。没接上的那一层跳过：接线核对会报它。</summary>
    private IEnumerable<(OutdoorTerrain Terrain, TileMapLayer Layer)> Layers()
    {
        (OutdoorTerrain Terrain, TileMapLayer? Layer)[] slots =
        [
            (OutdoorTerrain.Dirt, DirtLayer), (OutdoorTerrain.Grass, GrassLayer),
            (OutdoorTerrain.Shallow, ShallowLayer), (OutdoorTerrain.Deep, DeepLayer),
        ];
        foreach (var (terrain, layer) in slots)
        {
            if (layer is not null && IsInstanceValid(layer))
            {
                yield return (terrain, layer);
            }
        }
    }

    /// <summary>照数据层现在的内容把四层整层重画。</summary>
    /// <remarks>
    /// 整层重画，不做增量。改一格数据会动到周围四个显示格，而「哪几格要跟着重画」算错了不报错，
    /// 只表现为某处边缘没跟着变。基地那个格数量级不值得为此优化。
    /// </remarks>
    private void Repaint()
    {
        _painted = _data!.TileMapData;
        foreach (var (_, layer) in Layers())
        {
            layer.Clear();
        }

        Rect2I used = _data.GetUsedRect();
        if (used.Size == Vector2I.Zero)
        {
            return;
        }

        var terrainOf = new Dictionary<int, OutdoorTerrain>
        {
            [DirtTerrain] = OutdoorTerrain.Dirt, [GrassTerrain] = OutdoorTerrain.Grass,
            [ShallowTerrain] = OutdoorTerrain.Shallow, [DeepTerrain] = OutdoorTerrain.Deep,
        };
        var cells = new Dictionary<(int X, int Y), OutdoorTerrain?>();
        foreach (Vector2I cell in _data.GetUsedCells())
        {
            cells[(cell.X, cell.Y)] = TerrainOf(_data.GetCellTileData(cell), terrainOf);
        }

        var paint = new TerrainPaint(
            left: used.Position.X, top: used.Position.Y, width: used.Size.X, height: used.Size.Y, cells);
        foreach (var (terrain, layer) in Layers())
        {
            foreach (var (x, y) in paint.DisplayCells)
            {
                if (OutdoorLayers.CellAt(terrain, paint.CornersOf(x, y), x, y) is { } at)
                {
                    layer.SetCell(new Vector2I(x, y), SheetSourceId, new Vector2I(at.Column, at.Row));
                }
            }
        }
    }

    /// <summary>数据层一格标的是四种里的哪一种：没标、标在别的地形集上、编号没对着哪一种的，都不算。</summary>
    private OutdoorTerrain? TerrainOf(TileData? data, Dictionary<int, OutdoorTerrain> terrainOf) =>
        data is not null && data.TerrainSet == DataTerrainSet && terrainOf.TryGetValue(data.Terrain, out var terrain)
            ? terrain
            : null;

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
}
