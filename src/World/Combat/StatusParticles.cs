using System.Globalization;
using Godot;
using Tinderhearth.Rules.UI;
using Tinderhearth.UI;

namespace Tinderhearth.World.Combat;

/// <summary>
/// 一个人身边那一块冒小点的地方：着色器照游戏的像素格画点与记号，颜色只取色板里的（设计仓 production/像素绘制原则.md 的「战斗表现」）。
/// 身后、身前各一块，各一份材质；一份材质同时画四份：正在冒的、刚换下去的、回 HP 那一阵、回 MP 那一阵。
/// </summary>
/// <remarks>
/// 参数照工作区根 effect-template.txt 那几样：每人一个种子、那一块多大、跟着战斗走的时间。时间由调用方给，
/// 暂停时不走、倍速时走得快；一颗在哪、什么颜色都由时间与种子算出来，不存状态，所以停住时画面也停住。
/// 两块不挂在那个人下面，挂在站位那一层里、跟着脚底走，排前后照特效那一套（<see cref="BattleEffectLayout.SortBias"/>）：
/// 身后那一块碰到人就被他挡住，只看得见轮廓边上那一圈。
/// 撒在哪贴着他那张图画了的那一块（<see cref="SetFigure"/>），不照整张图：图两边透明的那几列不算他。
/// 火苗、毒泡、血珠再贴着每一行画到哪长出来（<see cref="SetOutline"/>），所以腿细的地方火苗也挨着腿。
/// 头顶的记号上沿在蓝条下面（<see cref="SetMarkTop"/>），不盖住血条。
/// </remarks>
internal sealed class StatusParticles
{
    /// <summary>正在冒的那一种。</summary>
    public const int Current = 0;

    /// <summary>刚换下去的那一种：不再新冒，冒出来的飘完。</summary>
    public const int Previous = 1;

    /// <summary>回 HP 那一阵。</summary>
    public const int HpBurst = 2;

    /// <summary>回 MP 那一阵。</summary>
    public const int MpBurst = 3;

    private const int Slots = 4;

    // 还在冒的那一份，停止新冒的时刻写一个到不了的数。
    private const double Never = 1e9;

    private static Shader? _shader;

    private readonly Layer _behind;
    private readonly Layer _front;
    private readonly IReadOnlyDictionary<string, PixelColor> _palette;

    /// <param name="parent">站位那一层：两块挂在它下面。</param>
    /// <param name="name">节点名的开头，例如站位的名字。</param>
    /// <param name="rect">撒的那一块相对脚底在哪、多大。</param>
    /// <param name="seed">这个人的种子：同一种状态在两个人身上冒得不一样。</param>
    /// <param name="palette">色板：项名与颜色。</param>
    public StatusParticles(Node parent, string name, StatusLookRect rect, float seed, IReadOnlyDictionary<string, PixelColor> palette)
    {
        ArgumentNullException.ThrowIfNull(parent);
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        _shader ??= new Shader { Code = Code };
        _behind = new Layer(parent, $"{name}LooksBehind", EffectLayer.Behind, rect, seed, _shader);
        _front = new Layer(parent, $"{name}LooksFront", EffectLayer.Front, rect, seed, _shader);
    }

    /// <summary>这一份画什么：<paramref name="look"/> 为空就清掉这一份。从 <paramref name="from"/> 起新冒，到 <paramref name="until"/> 停止新冒。</summary>
    /// <param name="slot">哪一份：<see cref="Current"/>、<see cref="Previous"/>、<see cref="HpBurst"/> 或 <see cref="MpBurst"/>。</param>
    /// <param name="look">那一种的样子，载入时核过。</param>
    /// <param name="count">同时冒几颗。</param>
    /// <param name="big">火苗、毒泡、血珠换不换大一号（<see cref="StatusLookMath.BigAt"/>）；别的形状不看它。</param>
    /// <param name="from">战斗时钟的第几秒起新冒。</param>
    /// <param name="until">第几秒停止新冒；还在冒的不给。</param>
    public void Set(int slot, StatusLook? look, int count, bool big, double from, double until = Never)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, Slots);
        foreach (var layer in new[] { _behind, _front })
        {
            if (look is not null && look.Layer == layer.Which)
            {
                layer.Set(slot, look, count, big, from, until, _palette);
            }
            else
            {
                layer.Clear(slot);
            }
        }
    }

    /// <summary>这一份停止新冒：冒出来的照常飘完。</summary>
    public void Stop(int slot, double at)
    {
        _behind.Stop(slot, at);
        _front.Stop(slot, at);
    }

    /// <summary>四份全清：他倒下了。</summary>
    public void ClearAll()
    {
        for (var slot = 0; slot < Slots; slot++)
        {
            _behind.Clear(slot);
            _front.Clear(slot);
        }
    }

    /// <summary>跟上他此刻的脚底与藏没藏，写进战斗时钟的这一秒。</summary>
    public void Follow(Vector2 feet, bool visible, double time)
    {
        _behind.Follow(feet, visible, time);
        _front.Follow(feet, visible, time);
    }

    /// <summary>两块都从场景树上拿掉。</summary>
    public void Free()
    {
        _behind.Free();
        _front.Free();
    }

    /// <summary>头顶的记号上沿在撒的那一块里第几行（<see cref="StatusLookMath.MarkTop"/>）。</summary>
    public void SetMarkTop(int row)
    {
        _behind.SetMarkTop(row);
        _front.SetMarkTop(row);
    }

    /// <summary>他那张图画了的那一块在撒的那一块里在哪（<see cref="StatusLookMath.FigureIn"/>）：转身换了图就重设。</summary>
    public void SetFigure(StatusFigure figure)
    {
        _behind.SetFigure(figure);
        _front.SetFigure(figure);
    }

    /// <summary>他那张图每一行画到哪（<see cref="StatusLookMath.OutlineIn"/>）：火苗、毒泡、血珠贴着它长；转身换了图就重设。</summary>
    public void SetOutline(IReadOnlyList<(int Left, int Right)?> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var packed = new int[StatusLookMath.MaxRows];
        for (var row = 0; row < rows.Count; row++)
        {
            packed[row] = rows[row] is { } span ? (span.Left + 1) | ((span.Right + 1) << 16) : 0;
        }

        _behind.SetOutline(packed);
        _front.SetOutline(packed);
    }

    /// <summary>一块：一个跟着脚底排前后的节点，下面一个铺满那一块的矩形，矩形上挂着色器。</summary>
    private sealed class Layer
    {
        private readonly Node2D _holder;
        private readonly ShaderMaterial _material;
        private readonly int _bias;
        private readonly int[] _motion = new int[Slots];
        private readonly int[] _area = new int[Slots];
        private readonly int[] _shape = new int[Slots];
        private readonly int[] _count = new int[Slots];
        private readonly float[] _speed = new float[Slots];
        private readonly float[] _life = new float[Slots];
        private readonly int[] _size = new int[Slots];
        private readonly int[] _colors = new int[Slots];
        private readonly Color[] _color0 = new Color[Slots];
        private readonly Color[] _color1 = new Color[Slots];
        private readonly Color[] _color2 = new Color[Slots];
        private readonly Color[] _color3 = new Color[Slots];
        private readonly Color[] _color4 = new Color[Slots];
        private readonly float[] _from = new float[Slots];
        private readonly float[] _until = new float[Slots];
        private readonly int[] _big = new int[Slots];
        private bool _dirty = true;

        public Layer(Node parent, string name, EffectLayer which, StatusLookRect rect, float seed, Shader shader)
        {
            Which = which;
            _bias = BattleEffectLayout.SortBias(which);

            // 编辑器里重新编译之后旧的那一块还挂着：同名的先拿掉，免得叠两份。
            if (parent.GetNodeOrNull(name) is { } stale)
            {
                parent.RemoveChild(stale);
                stale.QueueFree();
            }

            _material = new ShaderMaterial { Shader = shader };
            _material.SetShaderParameter("rect_size", new Vector2(rect.Width, rect.Height));
            _material.SetShaderParameter("body_left_top", new Vector2(rect.BodyLeft, rect.HeadTop));
            _material.SetShaderParameter("body_size", new Vector2(rect.BodyWidth, rect.BodyHeight));
            _material.SetShaderParameter("figure_rect", new Vector4(rect.BodyLeft, rect.HeadTop, rect.BodyWidth, rect.BodyHeight));
            _material.SetShaderParameter("seed", seed);
            _holder = new Node2D { Name = name };
            _holder.AddChild(new ColorRect
            {
                Name = "Area",
                Position = new Vector2(rect.Left, rect.Top - _bias),
                Size = new Vector2(rect.Width, rect.Height),
                Material = _material,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            parent.AddChild(_holder);
        }

        public EffectLayer Which { get; }

        public void SetMarkTop(int row) => _material.SetShaderParameter("mark_top", (float)row);

        public void SetFigure(StatusFigure figure) =>
            _material.SetShaderParameter("figure_rect", new Vector4(figure.Left, figure.Top, figure.Width, figure.Height));

        public void SetOutline(int[] packed) => _material.SetShaderParameter("outline", packed);

        public void Set(
            int slot, StatusLook look, int count, bool big, double from, double until, IReadOnlyDictionary<string, PixelColor> palette)
        {
            _big[slot] = big ? 1 : 0;
            _motion[slot] = (int)look.Motion;
            _area[slot] = (int)look.Area;
            _shape[slot] = (int)look.Shape;
            _count[slot] = count;
            _speed[slot] = (float)look.Speed;
            _life[slot] = (float)look.LifetimeSeconds;
            _size[slot] = look.Size;
            _colors[slot] = look.Colors.Length;
            Color ColorAt(int index) => PixelTheme.ToColor(palette[look.Colors[Math.Min(index, look.Colors.Length - 1)]]);
            _color0[slot] = ColorAt(0);
            _color1[slot] = ColorAt(1);
            _color2[slot] = ColorAt(2);
            _color3[slot] = ColorAt(3);
            _color4[slot] = ColorAt(4);
            _from[slot] = (float)from;
            _until[slot] = (float)until;
            _dirty = true;
        }

        public void Stop(int slot, double at)
        {
            if (_count[slot] > 0 && _until[slot] > at)
            {
                _until[slot] = (float)at;
                _dirty = true;
            }
        }

        public void Clear(int slot)
        {
            if (_count[slot] != 0)
            {
                _count[slot] = 0;
                _dirty = true;
            }
        }

        public void Follow(Vector2 feet, bool visible, double time)
        {
            _holder.Position = feet + new Vector2(0, _bias);
            _holder.Visible = visible && _count.Any(count => count > 0);
            _material.SetShaderParameter("time", (float)time);
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            _material.SetShaderParameter("motion", _motion);
            _material.SetShaderParameter("area", _area);
            _material.SetShaderParameter("shape", _shape);
            _material.SetShaderParameter("count", _count);
            _material.SetShaderParameter("speed", _speed);
            _material.SetShaderParameter("life", _life);
            _material.SetShaderParameter("dot_size", _size);
            _material.SetShaderParameter("ncol", _colors);
            _material.SetShaderParameter("col0", _color0);
            _material.SetShaderParameter("col1", _color1);
            _material.SetShaderParameter("col2", _color2);
            _material.SetShaderParameter("col3", _color3);
            _material.SetShaderParameter("col4", _color4);
            _material.SetShaderParameter("emit_from", _from);
            _material.SetShaderParameter("emit_until", _until);
            _material.SetShaderParameter("big", _big);
        }

        public void Free()
        {
            if (GodotObject.IsInstanceValid(_holder))
            {
                _holder.QueueFree();
            }
        }
    }

    // 枚举的序号照规则层那几个枚举（StatusMotion、StatusArea、StatusShape）生成常量，画好的那几个记号照规则层的格子生成（StatusGlyphs）：
    // 改了那一侧，着色器跟着变。
    private static readonly string Code = BuildCode();

    private static string BuildCode()
    {
        (string Name, int Value)[] constants =
        [
            ("MOTION_RISE", (int)StatusMotion.Rise),
            ("MOTION_FALL", (int)StatusMotion.Fall),
            ("MOTION_ORBIT", (int)StatusMotion.Orbit),
            ("MOTION_FLICKER", (int)StatusMotion.Flicker),
            ("MOTION_STILL", (int)StatusMotion.Still),
            ("MOTION_GROUND", (int)StatusMotion.Ground),
            ("MOTION_HAZE", (int)StatusMotion.Haze),
            ("MOTION_FRAME", (int)StatusMotion.Frame),
            ("MOTION_LICK", (int)StatusMotion.Lick),
            ("MOTION_BUBBLE_UP", (int)StatusMotion.BubbleUp),
            ("MOTION_DRIP", (int)StatusMotion.Drip),
            ("MAX_ROWS", StatusLookMath.MaxRows),
            ("PER_FLAME", StatusLookMath.ParticlesPerFlame),
            ("AREA_HEAD", (int)StatusArea.Head),
            ("SHAPE_DOT", (int)StatusShape.Dot),
            ("SHAPE_PLUS", (int)StatusShape.Plus),
            ("SHAPE_BIG_BRACKETS", (int)StatusShape.BigBrackets),
            ("SHAPE_BUBBLE", (int)StatusShape.Bubble),
            ("SHAPE_HEART", (int)StatusShape.Heart),
            ("SHAPE_VORTEX", (int)StatusShape.Vortex),
            ("SHAPE_RUNE", (int)StatusShape.Rune),
            ("SHAPE_SHIELD", (int)StatusShape.BrokenShield),
            ("SHAPE_STAR", (int)StatusShape.Star),
            ("SHAPE_BOLT", (int)StatusShape.Bolt),
            ("BLOB_SMALL_L", StatusGlyphs.BlobSmall.BesideOffset(left: true)),
            ("BLOB_SMALL_R", StatusGlyphs.BlobSmall.BesideOffset(left: false)),
            ("BLOB_MID_L", StatusGlyphs.BlobMid.BesideOffset(left: true)),
            ("BLOB_MID_R", StatusGlyphs.BlobMid.BesideOffset(left: false)),
            ("BLOB_BIG_L", StatusGlyphs.BlobBig.BesideOffset(left: true)),
            ("BLOB_BIG_R", StatusGlyphs.BlobBig.BesideOffset(left: false)),
        ];
        var header = string.Join("\n", constants.Select(c => $"const int {c.Name} = {c.Value.ToString(CultureInfo.InvariantCulture)};"));
        var glyphs = string.Join("\n\n", StatusGlyphs.All.Select(g => GlyphFunction(g.Name, g.Glyph)));
        return Template.Replace("//CONSTANTS", header, StringComparison.Ordinal).Replace("//GLYPHS", glyphs, StringComparison.Ordinal);
    }

    // 一个画好的记号写成一个函数：d 是这一格相对锚点的偏移，交回第几个颜色，0 是没画。
    private static string GlyphFunction(string name, StatusGlyph glyph)
    {
        var rows = string.Join(", ", glyph.Encoded().Select(row => row.ToString(CultureInfo.InvariantCulture)));
        return $$"""
            int glyph_{{name}}(ivec2 d) {
                ivec2 c = d + ivec2({{glyph.AnchorX}}, {{glyph.AnchorY}});
                if (c.x < 0 || c.y < 0 || c.x >= {{glyph.Width}} || c.y >= {{glyph.Height}}) {
                    return 0;
                }
                int r[{{glyph.Height}}] = int[]({{rows}});
                return (r[c.y] >> ({{StatusGlyph.BitsPerCell}} * c.x)) & {{(1 << StatusGlyph.BitsPerCell) - 1}};
            }
            """;
    }

    private const string Template = """
        shader_type canvas_item;
        render_mode unshaded;

        const int SLOTS = 4;
        const int MAX_COUNT = 32;
        //CONSTANTS

        uniform vec2 rect_size;
        uniform vec2 body_left_top;
        uniform vec2 body_size;
        uniform vec4 figure_rect;
        uniform float mark_top;
        uniform float seed;
        uniform float time;

        uniform int motion[SLOTS];
        uniform int area[SLOTS];
        uniform int shape[SLOTS];
        uniform int count[SLOTS];
        uniform float speed[SLOTS];
        uniform float life[SLOTS];
        uniform int dot_size[SLOTS];
        uniform int ncol[SLOTS];
        uniform vec4 col0[SLOTS] : source_color;
        uniform vec4 col1[SLOTS] : source_color;
        uniform vec4 col2[SLOTS] : source_color;
        uniform vec4 col3[SLOTS] : source_color;
        uniform vec4 col4[SLOTS] : source_color;
        uniform float emit_from[SLOTS];
        uniform float emit_until[SLOTS];
        uniform int big[SLOTS];
        // 撒的那一块每一行他画到哪：左边加 1 在低 16 位，右边加 1 在高位，0 是那一行没画。
        uniform int outline[MAX_ROWS];

        float rand(float n) {
            return fract(sin(n) * 43758.5453);
        }

        bool bit(int row, int x) {
            return x >= 0 && ((row >> x) & 1) == 1;
        }

        //GLYPHS

        // 一个颜色的那几个记号：画上了是 true，颜色照动法换。记号照行存，第 x 位是第 x 列；d 是这一格相对记号中心的偏移。
        bool mono(int s, ivec2 d) {
            if (s == SHAPE_PLUS) {
                return (d.x == 0 && abs(d.y) <= 1) || (d.y == 0 && abs(d.x) <= 1);
            }
            if (s == SHAPE_HEART) {
                int r[4] = int[](10, 31, 14, 4);
                ivec2 c = d + ivec2(2, 2);
                return c.x >= 0 && c.x < 5 && c.y >= 0 && c.y < 4 && bit(r[c.y], c.x);
            }
            if (s == SHAPE_RUNE) {
                int r[4] = int[](3, 5, 3, 1);
                ivec2 c = d + ivec2(1, 2);
                return c.x >= 0 && c.x < 3 && c.y >= 0 && c.y < 4 && bit(r[c.y], c.x);
            }
            return false;
        }

        bool painted_shape(int s) {
            return s == SHAPE_STAR || s == SHAPE_BOLT || s == SHAPE_BUBBLE || s == SHAPE_SHIELD || s == SHAPE_VORTEX;
        }

        // 分几种颜色的那几个记号：0 是没画，1 起是第几个颜色。d 是这一格相对锚点的偏移；back 是星星转到了后面那一半。
        int painted(int s, ivec2 d, float t, bool back) {
            if (s == SHAPE_STAR) {
                return back ? glyph_star_back(d) : glyph_star(d);
            }
            if (s == SHAPE_BOLT) {
                return glyph_bolt(d);
            }
            if (s == SHAPE_BUBBLE) {
                return glyph_bubble(d);
            }
            if (s == SHAPE_SHIELD) {
                return glyph_broken_shield(d);
            }
            if (s == SHAPE_VORTEX) {
                // 锚点在上沿正中：11×7，竖着压扁，两圈，转着；外圈第一个颜色，里圈第二个。
                vec2 q = vec2(float(d.x), (float(d.y) - 3.0) * 5.0 / 3.0);
                float rr = length(q);
                if (d.y < 0 || d.y > 6 || rr < 0.6 || rr > 5.6) {
                    return 0;
                }
                float a = atan(q.y, q.x) / 6.2831853;
                if (fract(rr / 2.6 - a - t) < 0.34) {
                    return rr > 3.0 ? 1 : 2;
                }
                return 0;
            }
            return 0;
        }

        // 框角：四个角各一个 L，两像素粗，交回 1 是外沿、2 是里面；离画了的那一块几像素、一条边多长照形状。
        int frame(ivec2 p, int s, float fx, float fy, float fw, float fh) {
            int arm = s == SHAPE_BIG_BRACKETS ? 5 : 3;
            int gap = s == SHAPE_BIG_BRACKETS ? 3 : 2;
            int x0 = int(fx) - gap;
            int y0 = int(fy) - gap;
            int x1 = int(fx + fw) - 1 + gap;
            int y1 = int(fy + fh) - 1 + gap;
            int dx = min(p.x - x0, x1 - p.x);
            int dy = min(p.y - y0, y1 - p.y);
            if (dx < 0 || dy < 0) {
                return 0;
            }
            bool across = dy <= 1 && dx < arm;
            bool down = dx <= 1 && dy < arm;
            if (!across && !down) {
                return 0;
            }
            return (across && dy == 0) || (down && dx == 0) ? 1 : 2;
        }

        vec4 color_of(int s, float f, int i) {
            int n = max(ncol[s], 1);
            int k = f < 0.0 ? i % n : min(int(f * float(n)), n - 1);
            if (k == 0) {
                return col0[s];
            }
            if (k == 1) {
                return col1[s];
            }
            if (k == 2) {
                return col2[s];
            }
            return k == 3 ? col3[s] : col4[s];
        }

        // 画好的记号那一格是第几个颜色：1 是 Colors 的第一个，往后依次。
        vec4 paint_color(int s, int k) {
            if (k == 1) {
                return col0[s];
            }
            if (k == 2) {
                return col1[s];
            }
            if (k == 3) {
                return col2[s];
            }
            return k == 4 ? col3[s] : col4[s];
        }

        // 轮廓上的一格：frac 是画了的那一块从上往下几成，side 小于 0 取左边那一格。那一行没画往下找，找不到 x 是 -1000。
        ivec2 outline_at(float frac, int side) {
            int row = int(figure_rect.y + floor(frac * (figure_rect.w - 1.0) + 0.5));
            for (int k = 0; k < 8; k++) {
                int r = row + k;
                if (r < 0 || r >= MAX_ROWS) {
                    break;
                }
                int v = outline[r];
                if (v != 0) {
                    return ivec2(side < 0 ? (v & 65535) - 1 : (v >> 16) - 1, r);
                }
            }
            return ivec2(-1000, row);
        }

        void fragment() {
            ivec2 p = ivec2(floor(UV * rect_size));
            float hy = body_left_top.y;
            float feet = hy + body_size.y;
            float fx = figure_rect.x;
            float fy = figure_rect.y;
            float fw = figure_rect.z;
            float fh = figure_rect.w;
            float fcx = fx + floor(fw * 0.5);
            float fcy = fy + floor(fh * 0.5);
            vec4 result = vec4(0.0);
            for (int s = 0; s < SLOTS; s++) {
                if (result.a > 0.0) {
                    break;
                }
                int n = count[s];
                if (n <= 0) {
                    continue;
                }
                int m = motion[s];
                bool aged = m == MOTION_RISE || m == MOTION_FALL || m == MOTION_FLICKER || m == MOTION_HAZE
                    || m == MOTION_LICK || m == MOTION_BUBBLE_UP || m == MOTION_DRIP;
                bool on_now = time >= emit_from[s] && time < emit_until[s];
                if (!aged && !on_now) {
                    continue;
                }
                if (m == MOTION_FRAME) {
                    // 外沿不变；里面那一圈照色板里那三档暗、中、亮、中来回换，一秒来回 speed 趟。每人错开一点，不一齐变。
                    int fk = frame(p, shape[s], fx, fy, fw, fh);
                    if (fk == 1) {
                        result = col0[s];
                    } else if (fk == 2) {
                        float phase = fract(time * speed[s] + rand(seed * 3.7 + float(s)));
                        int tone = min(int((1.0 - abs(2.0 * phase - 1.0)) * 3.0), 2);
                        result = tone == 0 ? col1[s] : (tone == 1 ? col2[s] : col3[s]);
                    }
                    continue;
                }
                // 火苗窜的一簇带两点火星：前 n 颗是火苗，后面的是火星。
                int total = m == MOTION_LICK ? min(n * PER_FLAME, MAX_COUNT) : n;
                for (int i = 0; i < MAX_COUNT; i++) {
                    if (i >= total) {
                        break;
                    }
                    float fi = float(i);
                    float L = max(life[s], 0.01);
                    float offset = rand(fi * 7.31 + seed * 1.7 + float(s) * 3.1) * L;
                    float k = floor((time - offset) / L);
                    float born = k * L + offset;
                    float age = time - born;
                    float f = age / L;
                    if (aged && (born < emit_from[s] || born >= emit_until[s])) {
                        continue;
                    }
                    float h = fi * 12.9898 + k * 78.233 + seed * 37.719 + float(s) * 5.3;
                    float r1 = rand(h);
                    float r2 = rand(h + 1.3);
                    float r3 = rand(h + 2.7);
                    vec2 c;
                    bool back = false;
                    int a = area[s];
                    if (m == MOTION_RISE) {
                        if (a == AREA_HEAD) {
                            c = vec2(fcx - 3.0 + r1 * 6.0, fy + 2.0 - speed[s] * age);
                        } else {
                            c = vec2(fx - 1.0 + r1 * (fw + 2.0), fy + fh - r2 * fh * 0.7 - speed[s] * age);
                            c.x += floor(sin(age * 4.0 + r3 * 6.2831853) + 0.5);
                        }
                    } else if (m == MOTION_FALL) {
                        if (a == AREA_HEAD) {
                            c = vec2(fx - 2.0 + r1 * (fw + 4.0), r2 * 4.0 + speed[s] * age);
                        } else {
                            c = vec2(fx - 1.0 + r1 * (fw + 2.0), fy + r2 * fh * 0.6 + speed[s] * age);
                        }
                    } else if (m == MOTION_ORBIT) {
                        float ang = 6.2831853 * (fi / float(n) + time * speed[s]);
                        if (a == AREA_HEAD) {
                            c = vec2(fcx + cos(ang) * (fw * 0.5 + 3.0), mark_top + 3.0 + sin(ang) * 1.5);
                        } else {
                            c = vec2(fcx + cos(ang) * (fw * 0.5 + 3.0), fcy + sin(ang) * 3.0);
                        }
                        back = sin(ang) < 0.0;
                        f = -1.0;
                    } else if (m == MOTION_FLICKER) {
                        // 时不时闪一下：一颗只在出生后那三成里亮着，亮着时一秒闪 speed 回。
                        if (f > 0.3 || fract(age * speed[s]) > 0.6) {
                            continue;
                        }
                        if (shape[s] == SHAPE_BOLT) {
                            c = vec2(r3 < 0.5 ? fx - 4.0 : fx + fw + 3.0, fy + 4.0 + r2 * max(fh - 12.0, 1.0));
                        } else {
                            c = vec2(fx - 2.0 + r1 * (fw + 4.0), fy + r2 * fh);
                        }
                    } else if (m == MOTION_STILL) {
                        if (shape[s] == SHAPE_BUBBLE) {
                            c = vec2(min(fx + fw + 1.0, rect_size.x - 9.0), mark_top);
                        } else {
                            c = vec2(fcx, painted_shape(shape[s]) ? mark_top : mark_top + 3.0);
                        }
                        f = -1.0;
                    } else if (m == MOTION_LICK) {
                        // 火苗贴着轮廓两边、腰到脚长出来，晃着烧，缩下去；在左边的左右翻过来，尖朝外歪。
                        // 火星从那一带往上飘，照芯、身子、外沿的颜色变暗。
                        int side = i % 2 == 0 ? -1 : 1;
                        if (i < n) {
                            ivec2 root = outline_at(0.45 + 0.5 * r2, side);
                            ivec2 d = p - ivec2(root.x, root.y - int(floor(2.0 * f)));
                            d.x *= side;
                            bool lean = int(floor(age * 10.0)) % 2 == 0;
                            int g;
                            if (f < 0.15 || f > 0.85) {
                                g = glyph_flame_tiny(d);
                            } else if (big[s] == 1) {
                                g = lean ? glyph_flame_big_a(d) : glyph_flame_big_b(d);
                            } else {
                                g = lean ? glyph_flame_mid_a(d) : glyph_flame_mid_b(d);
                            }
                            if (g > 0) {
                                result = paint_color(s, g);
                                break;
                            }
                        } else {
                            ivec2 root = outline_at(0.4 + 0.4 * r2, side);
                            int sx = root.x + side * (1 + int(floor(r3 * 2.0 + 0.5))) + int(floor(sin(age * 5.0 + r3 * 6.2831853) + 0.5));
                            int sy = root.y - 5 - int(floor(speed[s] * age));
                            if (p.x == sx && p.y == sy) {
                                result = paint_color(s, 3 - min(int(f * 3.0), 2));
                                break;
                            }
                        }
                        continue;
                    } else if (m == MOTION_BUBBLE_UP) {
                        // 贴着轮廓两边、腰到大腿冒出来，晃着往上飘，越飘越大，到头破成四个小点。
                        int side = i % 2 == 0 ? -1 : 1;
                        ivec2 root = outline_at(0.55 + 0.3 * r2, side);
                        // 泡的里边挨着轮廓外面那一格，不盖到身子上：让几格照那一颗多大、锚点在哪算（StatusGlyph.BesideOffset）。
                        int wob = int(floor(sin(age * 5.0 + r3 * 6.2831853) + 0.5));
                        bool on_left = side < 0;
                        int off = on_left ? BLOB_MID_L : BLOB_MID_R;
                        if (f < 0.25) {
                            off = on_left ? BLOB_SMALL_L : BLOB_SMALL_R;
                        } else if (big[s] == 1) {
                            off = on_left ? BLOB_BIG_L : BLOB_BIG_R;
                        }
                        ivec2 d = p - ivec2(root.x + side * off + wob, root.y - int(floor(speed[s] * age)));
                        int g = 0;
                        if (f < 0.25) {
                            g = glyph_blob_small(d);
                        } else if (f < 0.75) {
                            g = big[s] == 1 ? glyph_blob_big(d) : glyph_blob_mid(d);
                        } else if (f < 0.83) {
                            g = glyph_pop_near(d);
                        } else if (f < 0.9) {
                            g = glyph_pop_far(d);
                        }
                        if (g > 0) {
                            result = paint_color(s, g);
                            break;
                        }
                        continue;
                    } else if (m == MOTION_DRIP) {
                        // 贴着轮廓两边、胸口到腰先鼓出一颗，停一下往下掉、越掉越快，落到脚边溅开。speed 是往下掉的加速度。
                        int side = i % 2 == 0 ? -1 : 1;
                        ivec2 root = outline_at(0.3 + 0.3 * r2, side);
                        float cling = 0.25 * L;
                        float ground = fy + fh - 1.0;
                        int g = 0;
                        if (age < cling) {
                            if (p == root) {
                                g = 2;
                            } else if (age > cling * 0.5 && p == root + ivec2(0, 1)) {
                                g = 1;
                            }
                        } else {
                            float fall = age - cling;
                            float y = float(root.y) + 0.5 * speed[s] * fall * fall;
                            if (y < ground) {
                                ivec2 d = p - ivec2(root.x, int(floor(y)));
                                g = big[s] == 1 ? glyph_drop_big(d) : glyph_drop_small(d);
                            } else {
                                float since = fall - sqrt(2.0 * max(ground - float(root.y), 0.0) / max(speed[s], 0.01));
                                ivec2 d = p - ivec2(root.x, int(ground));
                                if (since < 0.1) {
                                    g = glyph_splash_near(d);
                                } else if (since < 0.2) {
                                    g = glyph_splash_far(d);
                                }
                            }
                        }
                        if (g > 0) {
                            result = paint_color(s, g);
                            break;
                        }
                        continue;
                    } else if (m == MOTION_GROUND) {
                        float vx = fx + (fi + 0.5) * fw / float(n);
                        float tall = 3.0 + floor(rand(fi + seed) * 3.0);
                        float dy = float(p.y) - (feet + 1.0);
                        if (dy > 0.0 || dy < -tall) {
                            continue;
                        }
                        float sway = floor(sin((dy + fi) * 0.9 + time * speed[s]) + 0.5);
                        if (abs(float(p.x) - (vx + sway)) < 0.5) {
                            result = color_of(s, -1.0, int(-dy));
                            break;
                        }
                        continue;
                    } else {
                        float span = fw + 6.0;
                        c = vec2(fx - 3.0 + fract(r1 + speed[s] * age / span) * span, fy + 5.0 + r2 * 3.0);
                    }
                    ivec2 d = p - ivec2(floor(c));
                    int sh = shape[s];
                    if (sh == SHAPE_DOT) {
                        if (d.x >= 0 && d.y >= 0 && d.x < dot_size[s] && d.y < dot_size[s]) {
                            result = color_of(s, f, i);
                            break;
                        }
                    } else if (painted_shape(sh)) {
                        int pk = painted(sh, d, time * speed[s], back);
                        if (pk > 0) {
                            result = paint_color(s, pk);
                            break;
                        }
                    } else if (mono(sh, d)) {
                        result = color_of(s, f, i);
                        break;
                    }
                }
            }
            COLOR = result;
        }
        """;
}
