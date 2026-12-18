using Godot;
using Tinderhearth.Platform;
using Tinderhearth.Rules.Foundation.Terrain;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.World.Terrain;

/// <summary>
/// 室外地形：作者在数据层刷每一格是哪种地形，本节点照两张图块表把显示层画出来，岸边的亮线、白浪与倒影，深水的交界也由它算。
/// </summary>
/// <remarks>
/// 显示层是它自己建的几层子节点，不存进场景：哪几层、怎么叠、每一层画哪几格判在规则层（<see cref="OutdoorLayers"/>），
/// 岸边效果与深水的交界也在规则层算（<see cref="ShoreEffects"/>、<see cref="DeepEdges"/>），
/// 草纹、水纹、过渡色与岸边效果的颜色在作者调的四份材质里。崖顶的高台与楼梯不归它，作者在场景里另摆。
///
/// 它是 <c>[Tool]</c> 脚本：显示层是算出来的，编辑器里看不见就等于盲刷地形，所以编辑器里刷一笔就重画一次（见 <see cref="_Process"/>）。
/// 接线不对时编辑器里只警告、运行时才抛，几处一次全报，理由见 <see cref="Report"/>。
/// </remarks>
[Tool]
public partial class OutdoorTerrainPainter : Node2D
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

    /// <summary>裸土是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int DirtTerrain { get; set; } = -1;

    /// <summary>草是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int GrassTerrain { get; set; } = -1;

    /// <summary>浅水是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int ShallowTerrain { get; set; } = -1;

    /// <summary>深水是数据层那个地形集里的第几种；-1 是没填。</summary>
    [Export]
    public int DeepTerrain { get; set; } = -1;

    /// <summary>地面那张图块表：草、裸土、浅水、深水的整块，加草那一套。排法见 <see cref="OutdoorSheetLayout"/>。</summary>
    [Export]
    public Texture2D? GroundSheet { get; set; }

    /// <summary>岸边那张图块表：陆地挨水那一圈，照一格四个角哪几个是陆地挑一格。排法见 <see cref="OutdoorSheetLayout.ShorePieces"/>。</summary>
    [Export]
    public Texture2D? ShoreSheet { get; set; }

    /// <summary>草与土的材质（着色器 outdoor_ground.gdshader）。陆地那几层都用它。</summary>
    [Export]
    public ShaderMaterial? GroundLook { get; set; }

    /// <summary>浅水的材质（着色器 outdoor_water.gdshader）。</summary>
    [Export]
    public ShaderMaterial? ShallowLook { get; set; }

    /// <summary>深水的材质（着色器 outdoor_deep.gdshader）：交界的几档过渡色多宽、什么颜色，里头的底色与水纹。</summary>
    [Export]
    public ShaderMaterial? DeepLook { get; set; }

    /// <summary>岸边亮线、崖脚白浪与倒影的材质（着色器 outdoor_shoreline.gdshader）。</summary>
    [Export]
    public ShaderMaterial? ShorelineLook { get; set; }

    /// <summary>重核接线、重画一次。换了检查器里的图、材质或地形编号，或者改了图块表的图之后点它。</summary>
    /// <remarks>刷格子会自己跟着重画；改检查器里的值不会，那时点这个按钮比重开场景快。材质里的颜色改了不用点，当场就变。</remarks>
    [ExportToolButton("重画显示层")]
    public Callable RepaintButton => Callable.From(Bind);

    private const int GroundSource = 0;
    private const int ShoreSource = 1;

    /// <summary>核过接线的数据层；没核过、或者没核过去时是 <c>null</c>，那时不画。</summary>
    /// <remarks>
    /// 编辑器重新编译 C# 之后会重建这个实例，只还原类型是 Godot 认得的字段（Godot 4.7.2 源码 ScriptSerializationGenerator.cs）。
    /// 所以下面几个字段都是 Godot 的类型：数据层、两张图的像素、自己建的几层与上一次报过的拼不出来的那几处。
    /// 存成元组数组或 C# 字典的话，重新编译之后回来是空的，刷一笔不再跟着画，也不报错。
    /// </remarks>
    private TileMapLayer? _data;

    /// <summary>上一次重画时数据层的格子数据，编辑器里每一帧拿它比。</summary>
    private byte[] _painted = [];

    private Image? _groundImage;
    private Image? _shoreImage;
    private TileMapLayer? _shallow;
    private Sprite2D? _shoreline;
    private Sprite2D? _deep;
    private TileMapLayer? _land;
    private TileMapLayer? _dirtUnder;
    private TileMapLayer? _grass;
    private TileMapLayer? _shore;

    /// <summary>编辑器里上一次报过的拼不出来的那几处，同样的不再报。</summary>
    private string _shapes = "";

    public override void _Ready() => Bind();

    /// <summary>编辑器里每一帧比一次数据层的格子，变了就重画。</summary>
    /// <remarks>
    /// 不订数据层的 Changed 信号：TileMapLayer 的 set_cell 不发它（Godot 4.7.2 源码 scene/2d/tile_map_layer.cpp，无头实测也是），
    /// 而编辑器里刷格子、油漆桶走的都是 set_cell。比的是数据层存进场景文件的那一串格子数据，基地那个格数量级每帧比一次花不了什么。
    /// </remarks>
    public override void _Process(double delta)
    {
        if (_data is not null && IsInstanceValid(_data) && !_data.TileMapData.AsSpan().SequenceEqual(_painted))
        {
            ReportShapes(Repaint());
        }
    }

    /// <summary>核接线与材质；接线对了就建显示层、画出来。不对的几处连同数据层的碰撞与拼不出来的形状一起报。</summary>
    /// <remarks>
    /// 只在进树时与点按钮时核，不跟着重画核：刷地形时每一笔都要重画，配到一半时输出面板会被同一条警告刷满。
    /// 材质不对照样画，只是那几层没有花纹或颜色不对，配的时候看得见画出来的样子。
    /// </remarks>
    private void Bind()
    {
        _data = null;

        // 运行时没有人刷数据层，用不着每一帧比。编辑器里刚挂上脚本时 _Ready 大概不跑（推断），点按钮走到这里也要开起来。
        SetProcess(Engine.IsEditorHint());

        (_groundImage, _shoreImage) = (ImageOf(GroundSheet), ImageOf(ShoreSheet));
        List<string> wiring = [.. OutdoorWiringCheck.Problems(ReadWiring())];
        wiring.AddRange(Unreadable(nameof(GroundSheet), GroundSheet, _groundImage));
        wiring.AddRange(Unreadable(nameof(ShoreSheet), ShoreSheet, _shoreImage));
        var problems = new List<string>(wiring);
        var ground = wiring.Count == 0 ? Pixels(_groundImage!) : null;
        problems.AddRange(OutdoorLookCheck.Problems(ReadLooks(), ground, ContentBootstrap.LoadPalette().Entries.Values.ToHashSet()));
        if (DataLayer?.TileSet is { } dataTiles)
        {
            problems.AddRange(TerrainCollisionCheck.Problems(
                DataLayer.Enabled, DataLayer.CollisionEnabled, DataTerrainSet, [.. TilesOf(dataTiles)]));
        }

        if (wiring.Count == 0)
        {
            _data = DataLayer!;
            Build();
            var shapes = Repaint();
            _shapes = Shapes(shapes);
            problems.AddRange(shapes.Select(Shape));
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

    /// <summary>编辑器里刷完一笔后，拼不出来的那几处变了就报一次：新出了哪几处，或者全改好了。</summary>
    private void ReportShapes(IReadOnlyList<ShapeProblem> shapes)
    {
        var now = Shapes(shapes);
        if (now == _shapes)
        {
            return;
        }

        _shapes = now;
        if (shapes.Count == 0)
        {
            GD.Print($"{nameof(OutdoorTerrainPainter)}（节点 {Name}）：拼不出来的那几处都改好了");
            return;
        }

        GD.PushWarning($"{nameof(OutdoorTerrainPainter)}（节点 {Name}）有 {shapes.Count} 处地形拼不出来，那几格空着：\n  "
            + string.Join("\n  ", shapes.Select(Shape)));
    }

    private static string Shapes(IReadOnlyList<ShapeProblem> shapes) => string.Join("\n", shapes.Select(Shape));

    private static string Shape(ShapeProblem shape) => $"数据层 ({shape.X}, {shape.Y})：{shape.Reason}";

    /// <summary>把检查器里接的读成规则层看得懂的样子。每一格的叫法照检查器里显示的写，报错里点的名字才对得上。</summary>
    private OutdoorWiring ReadWiring() => new(
        DataField: nameof(DataLayer).Capitalize(), Data: Wire(DataLayer),
        TerrainSetField: nameof(DataTerrainSet).Capitalize(), TerrainSet: DataTerrainSet,
        Terrains:
        [
            new(OutdoorTerrain.Dirt, nameof(DirtTerrain).Capitalize(), DirtTerrain),
            new(OutdoorTerrain.Grass, nameof(GrassTerrain).Capitalize(), GrassTerrain),
            new(OutdoorTerrain.Shallow, nameof(ShallowTerrain).Capitalize(), ShallowTerrain),
            new(OutdoorTerrain.Deep, nameof(DeepTerrain).Capitalize(), DeepTerrain),
        ],
        GroundField: nameof(GroundSheet).Capitalize(), Ground: SizeOf(GroundSheet),
        ShoreField: nameof(ShoreSheet).Capitalize(), Shore: SizeOf(ShoreSheet));

    private static WiredSheet? SizeOf(Texture2D? sheet) => sheet is null ? null : new WiredSheet(sheet.GetWidth(), sheet.GetHeight());

    /// <summary>放了图却读不出像素：岸边效果要照图块表的像素算，读不出来就画不了。</summary>
    private static IEnumerable<string> Unreadable(string field, Texture2D? sheet, Image? image) =>
        sheet is not null && image is null ? [$"{field.Capitalize()} 那张图读不出像素：要放导入好的 PNG"] : [];

    private static WiredDataLayer? Wire(TileMapLayer? layer)
    {
        if (layer is null)
        {
            return null;
        }

        if (layer.TileSet is not { } tileSet)
        {
            return new WiredDataLayer(layer.Name, TerrainSets: null, TileWidth: 0, TileHeight: 0);
        }

        IReadOnlyList<string> NamesIn(int set) =>
            [.. Enumerable.Range(0, tileSet.GetTerrainsCount(set)).Select(terrain => tileSet.GetTerrainName(set, terrain))];

        return new WiredDataLayer(
            layer.Name,
            TerrainSets: [.. Enumerable.Range(0, tileSet.GetTerrainSetsCount()).Select(NamesIn)],
            TileWidth: tileSet.TileSize.X,
            TileHeight: tileSet.TileSize.Y);
    }

    /// <summary>四份材质：放了没有，着色器里每个颜色参数填的是什么。</summary>
    private IReadOnlyList<WiredLook> ReadLooks() =>
    [
        Look(OutdoorLook.Ground, nameof(GroundLook), GroundLook),
        Look(OutdoorLook.Shallow, nameof(ShallowLook), ShallowLook),
        Look(OutdoorLook.Deep, nameof(DeepLook), DeepLook),
        Look(OutdoorLook.Shoreline, nameof(ShorelineLook), ShorelineLook),
    ];

    /// <summary>一份材质读成规则层的样子。没填的颜色参数读回来是空的，编辑器里看过一眼的会是透明的黑色，两样都当没填。</summary>
    private static WiredLook Look(OutdoorLook look, string field, ShaderMaterial? material)
    {
        var label = field.Capitalize();
        if (material is null)
        {
            return new WiredLook(look, label, LookState.Missing, new Dictionary<string, PixelColor?>());
        }

        if (material.Shader is not { } shader)
        {
            return new WiredLook(look, label, LookState.NotShader, new Dictionary<string, PixelColor?>());
        }

        var colours = new Dictionary<string, PixelColor?>();
        foreach (var uniform in shader.GetShaderUniformList())
        {
            var entry = uniform.AsGodotDictionary();
            if (entry["type"].AsInt32() == (int)Variant.Type.Color)
            {
                var name = entry["name"].AsString();
                Variant value = material.GetShaderParameter(name);
                colours[name] = value.VariantType == Variant.Type.Color && value.AsColor() is { A: > 0 } colour
                    ? new PixelColor((byte)colour.R8, (byte)colour.G8, (byte)colour.B8)
                    : null;
            }
        }

        return new WiredLook(look, label, LookState.Ready, colours);
    }

    /// <summary>一张图的像素，转成每像素红绿蓝透明各一字节；没放图是 <c>null</c>。</summary>
    private static Image? ImageOf(Texture2D? sheet)
    {
        if (sheet?.GetImage() is not { } image)
        {
            return null;
        }

        if (image.IsCompressed())
        {
            image.Decompress();
        }

        if (image.GetFormat() != Image.Format.Rgba8)
        {
            image.Convert(Image.Format.Rgba8);
        }

        return image;
    }

    /// <summary>一张图的像素读成规则层的样子：透明度是 0 的算透明。</summary>
    private static SheetImage Pixels(Image image)
    {
        byte[] data = image.GetData();
        var pixels = new PixelColor?[data.Length / 4];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = data[(i * 4) + 3] == 0 ? null : new PixelColor(data[i * 4], data[(i * 4) + 1], data[(i * 4) + 2]);
        }

        return new SheetImage(image.GetWidth(), image.GetHeight(), pixels);
    }

    /// <summary>拆掉上一次建的几层，照现在的两张图与四份材质重建：一份 TileSet 两个源，几层照叠放顺序挂在自己下面。</summary>
    /// <remarks>
    /// 挂成内部子节点：场景面板里看不见、不存进场景，作者不会去刷它们。叠放就是子节点的先后，
    /// 岸边效果那一层夹在浅水与深水之间，所以白浪与倒影只画在浅水上。深水与岸边效果都是一张算好的图，不是图块。
    /// </remarks>
    private void Build()
    {
        foreach (var old in GetChildren(includeInternal: true).Except(GetChildren()))
        {
            RemoveChild(old);
            old.QueueFree();
        }

        var unit = UIMetrics.BaseUnit;
        var tiles = new TileSet { TileSize = new Vector2I(unit, unit) };
        tiles.AddSource(Atlas(GroundSheet!, OutdoorSheetLayout.GroundCells), GroundSource);
        tiles.AddSource(Atlas(ShoreSheet!, [.. OutdoorSheetLayout.ShorePieces.Select(p => p.Cell)]), ShoreSource);

        _shallow = Layer(OutdoorLayer.Shallow, tiles, ShallowLook);
        _shoreline = new Sprite2D { Name = "Shoreline", Centered = false, Material = ShorelineLook };
        AddChild(_shoreline, forceReadableName: false, InternalMode.Front);
        _deep = new Sprite2D { Name = "Deep", Centered = false, Material = DeepLook };
        AddChild(_deep, forceReadableName: false, InternalMode.Front);
        _land = Layer(OutdoorLayer.Land, tiles, GroundLook);
        _dirtUnder = Layer(OutdoorLayer.DirtUnder, tiles, GroundLook);
        _grass = Layer(OutdoorLayer.Grass, tiles, GroundLook);
        _shore = Layer(OutdoorLayer.Shore, tiles, GroundLook);
    }

    private static TileSetAtlasSource Atlas(Texture2D sheet, IReadOnlyList<SheetCell> cells)
    {
        var unit = UIMetrics.BaseUnit;
        var atlas = new TileSetAtlasSource { Texture = sheet, TextureRegionSize = new Vector2I(unit, unit) };
        foreach (var cell in cells)
        {
            atlas.CreateTile(new Vector2I(cell.Column, cell.Row));
        }

        return atlas;
    }

    private TileMapLayer Layer(OutdoorLayer which, TileSet tiles, ShaderMaterial? look)
    {
        var layer = new TileMapLayer { Name = which.ToString(), TileSet = tiles, Material = look };
        AddChild(layer, forceReadableName: false, InternalMode.Front);
        return layer;
    }

    private TileMapLayer? LayerOf(OutdoorLayer layer) => layer switch
    {
        OutdoorLayer.Shallow => _shallow,
        OutdoorLayer.Land => _land,
        OutdoorLayer.DirtUnder => _dirtUnder,
        OutdoorLayer.Grass => _grass,
        _ => _shore,
    };

    /// <summary>照数据层现在的内容把每一层整层重画，再算一遍岸边效果与深水的交界。交回拼不出来的那几处。</summary>
    /// <remarks>
    /// 整层重画，不做增量。改一格数据会动到周围好几格（交界与岸边块都看四个角），而「哪几格要跟着重画」算错了不报错，
    /// 只表现为某处边缘没跟着变。基地那个格数量级不值得为此优化。
    /// 显示层对的是数据层在世界里的位置：数据格上那一层（浅水）与它重合，显示格上那几层往左上错开半格。
    /// </remarks>
    private IReadOnlyList<ShapeProblem> Repaint()
    {
        _painted = _data!.TileMapData;
        var layers = Enum.GetValues<OutdoorLayer>().Select(layer => (layer, LayerOf(layer))).ToList();
        if (layers.Any(pair => pair.Item2 is null || !IsInstanceValid(pair.Item2))
            || _shoreline is null || !IsInstanceValid(_shoreline) || _deep is null || !IsInstanceValid(_deep))
        {
            Build();
            layers = [.. Enum.GetValues<OutdoorLayer>().Select(layer => (layer, LayerOf(layer)))];
        }

        foreach (var (_, target) in layers)
        {
            target!.Clear();
        }

        Rect2I used = _data.GetUsedRect();
        if (used.Size == Vector2I.Zero)
        {
            _shoreline!.Texture = null;
            _deep!.Texture = null;
            return [];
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

        var paint = new TerrainPaint(left: used.Position.X, top: used.Position.Y, width: used.Size.X, height: used.Size.Y, cells);
        var plan = OutdoorLayers.Plan(paint);
        Vector2 origin = _data.GlobalPosition;
        var half = new Vector2(UIMetrics.BaseUnit / 2, UIMetrics.BaseUnit / 2);
        foreach (var (layer, target) in layers)
        {
            var source = layer == OutdoorLayer.Shore ? ShoreSource : GroundSource;
            foreach (var tile in plan.TilesOf(layer))
            {
                target!.SetCell(new Vector2I(tile.X, tile.Y), source, new Vector2I(tile.Cell.Column, tile.Cell.Row));
            }

            target!.GlobalPosition = OutdoorLayers.OnDisplayGrid(layer) ? origin - half : origin;
        }

        var mask = ShoreEffects.Compute(paint, plan, Pixels(_groundImage!), Pixels(_shoreImage!));
        _shoreline!.Texture = ImageTexture.CreateFromImage(
            Image.CreateFromData(mask.Width, mask.Height, false, Image.Format.Rgba8, mask.Encode()));
        _shoreline.GlobalPosition = origin + new Vector2(mask.Left, mask.Top);

        var deep = DeepEdges.Compute(paint);
        _deep!.Texture = ImageTexture.CreateFromImage(
            Image.CreateFromData(deep.Width, deep.Height, false, Image.Format.Rgba8, deep.Encode()));
        _deep.GlobalPosition = origin + new Vector2(deep.Left, deep.Top);
        return plan.Problems;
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
