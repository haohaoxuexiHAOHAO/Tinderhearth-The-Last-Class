// 草与土：作者画的整块是平涂的一种颜色，这里只认那两种底色，按世界像素坐标往上加大斑、草芽、土坑与细裂纹。
// 别的颜色（双网格交界的暗边、岸边块的草边、崖面）原样不动。陆地那几层（陆地里头、草与土交界、岸边）都用它。
// 每个参数的值都在材质里（assets/self-drawn/tiles/ 下的 .tres），这里不给默认值；颜色要是色板里的，代码载入时核。
// 草芽与土坑是一格一个、几率够才放的小印章（GPU Gems 第 20 章 texture bombing 的简化做法），各六种样子。
// 草尖跟着一阵阵的风歪：一张风的噪声顺着风向推过去，风大的那一片里草尖错开一个像素
// （Ghost of Tsushima 的风场、godotshaders「2D Wind Sway for Grass & Foliage」的阵风）。
// 土上的细裂纹是 Voronoi 的格界（iquilezles.org「Voronoi - distances」），只露出一部分、断成一小段一小段。
shader_type canvas_item;

/** 草的底色：要与地面图块表上草那块整块一样，着色器只认这个颜色。 */
uniform vec3 grass_base : source_color;
/** 草地上的大斑。 */
uniform vec3 grass_macro : source_color;
/** 草芽的根，暗的那一点。 */
uniform vec3 grass_blade_dark : source_color;
/** 草芽的尖，亮的那一点，风吹过时错开一个像素。 */
uniform vec3 grass_blade_light : source_color;
/** 裸土的底色：要与地面图块表上裸土那块整块一样。 */
uniform vec3 dirt_base : source_color;
/** 裸土上的大斑。 */
uniform vec3 dirt_macro : source_color;
/** 土坑与裂纹暗的那一道。 */
uniform vec3 dirt_pit_dark : source_color;
/** 土坑与裂纹下沿亮的那一道。 */
uniform vec3 dirt_pit_rim : source_color;
/** 大斑有多大：越小斑越大。0 是整片一种噪声值。 */
uniform float macro_scale : hint_range(0.0, 0.1, 0.001);
/** 多少格子里有土坑，0 到 1，0 是没有。 */
uniform float pit_density : hint_range(0.0, 1.0, 0.01);
/** 多少格子里有草芽，0 到 1，0 是没有。 */
uniform float tuft_density : hint_range(0.0, 1.0, 0.01);
/** 风推过去多快，0 是不动。 */
uniform float wind_speed : hint_range(0.0, 3.0, 0.01);
/** 一阵风多宽，以像素计，顺着风向量：越大，一起歪的那一片越大。 */
uniform float gust_size : hint_range(16.0, 256.0, 1.0);
/** 一阵风里歪的草多不多，0 到 1，0 是一根都不歪。 */
uniform float gust_amount : hint_range(0.0, 1.0, 0.01);
/** 土上的细裂纹多不多，0 到 1，0 是没有裂纹。 */
uniform float crack_amount : hint_range(0.0, 1.0, 0.01);

// 两个颜色算一样：8 位色差不到半档。纹理与材质里的颜色都是整档，所以只认得出那一种。
const float SAME = 0.5 / 255.0;
// 大斑盖住多少：噪声值超过这个才画大斑。
const float GRASS_MACRO_ABOVE = 0.56;
const float DIRT_MACRO_ABOVE = 0.58;

// 草芽与土坑每一种样子的像素：x、y 是离印章左上角几个像素，z 是 1 暗的或 2 亮的。
// 草芽暗的是根、亮的是尖，尖随风往右错开一个像素；土坑亮的那一道在暗的下面或右下，光向都一样。
const ivec3 MARK_PIXELS[47] = ivec3[47](
	// 草芽：V、斜着往右、平的一小撮、斜着往左、高一点的 Y、直的一根。
	ivec3(1, 1, 1), ivec3(0, 0, 2), ivec3(2, 0, 2),
	ivec3(0, 1, 1), ivec3(1, 0, 2),
	ivec3(0, 1, 1), ivec3(1, 1, 1),
	ivec3(1, 1, 1), ivec3(0, 0, 2),
	ivec3(1, 2, 1), ivec3(1, 1, 1), ivec3(0, 0, 2), ivec3(2, 0, 2),
	ivec3(0, 1, 1), ivec3(0, 0, 2),
	// 土坑：宽的浅弧、横的一道、一个点、小的 V、斜的一道、长的一道。
	ivec3(0, 0, 1), ivec3(4, 0, 1), ivec3(1, 1, 1), ivec3(2, 1, 1), ivec3(3, 1, 1), ivec3(1, 2, 2), ivec3(2, 2, 2), ivec3(3, 2, 2),
	ivec3(0, 0, 1), ivec3(1, 0, 1), ivec3(2, 0, 1), ivec3(1, 1, 2), ivec3(2, 1, 2), ivec3(3, 1, 2),
	ivec3(0, 0, 1), ivec3(1, 1, 2),
	ivec3(0, 0, 1), ivec3(2, 0, 1), ivec3(1, 1, 1), ivec3(1, 2, 2),
	ivec3(0, 0, 1), ivec3(1, 1, 1), ivec3(2, 1, 2), ivec3(1, 2, 2),
	ivec3(0, 0, 1), ivec3(1, 0, 1), ivec3(2, 0, 1), ivec3(3, 0, 1), ivec3(1, 1, 2), ivec3(2, 1, 2), ivec3(3, 1, 2), ivec3(4, 1, 2));
// 每一种在上面那张表里从第几个起、有几个，次序同上面的注释。
const int TUFT_KINDS = 6;
const ivec2 TUFT_SPAN[6] = ivec2[6](ivec2(0, 3), ivec2(3, 2), ivec2(5, 2), ivec2(7, 2), ivec2(9, 4), ivec2(13, 2));
const int PIT_KINDS = 6;
const ivec2 PIT_SPAN[6] = ivec2[6](ivec2(15, 8), ivec2(23, 6), ivec2(29, 2), ivec2(31, 4), ivec2(35, 4), ivec2(39, 8));

// 风每秒往右推过去几个像素（再乘风推过去多快）。
const float GUST_TRAVEL = 40.0;
// 一阵风横着（跟风向垂直）多宽，按顺着风向那么宽的几成算。
const float GUST_ACROSS = 0.625;
// 风的噪声细的那一层比粗的密几倍、占几成：一阵风的边上不齐。
const float GUST_FINE = 5.0;
const float GUST_FINE_SHARE = 0.15;
// 每一簇草歪的门槛上下差多少：同一阵风里也不是一齐歪。
const float GUST_SPREAD = 0.06;
// 风的噪声顺着风向每这么多个一阵风那么宽就绕一圈，绕回来接得上，时间久了取样坐标也不会大到单精度的哈希变糊。
const float GUST_WRAP = 64.0;

// 裂纹那张 Voronoi 一格多大，以像素计。
const vec2 CRACK_CELL = vec2(20.0, 14.0);
// 离格界不到几个像素的算裂纹：一像素来宽。
const float CRACK_WIDTH = 0.6;
// 裂纹断开多少：细的那层噪声低过这个的地方断开。
const float CRACK_GAPS = 0.40;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

vec2 hash22(vec2 p) {
	return vec2(hash21(p), hash21(p + vec2(41.7, 17.3)));
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

// 横着每 period 格重复一次的值噪声：坐标绕一圈回来接得上。
float value_noise_wrap(vec2 p, float period) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float x0 = mod(i.x, period);
	float x1 = mod(i.x + 1.0, period);
	return mix(
		mix(hash21(vec2(x0, i.y)), hash21(vec2(x1, i.y)), u.x),
		mix(hash21(vec2(x0, i.y + 1.0)), hash21(vec2(x1, i.y + 1.0)), u.x),
		u.y);
}

bool same(vec3 a, vec3 b) {
	return all(lessThan(abs(a - b), vec3(SAME)));
}

// 印章左上角在 anchor 的那一种样子里，px 这个像素是什么：0 不在上面，1 暗的，2 亮的。亮的往右错开 sway 个像素。
int stamp(ivec2 span, vec2 px, vec2 anchor, int sway) {
	ivec2 lp = ivec2(px - anchor);
	for (int i = span.x; i < span.x + span.y; i++) {
		ivec3 p = MARK_PIXELS[i];
		ivec2 at = p.xy + ivec2(p.z == 2 ? sway : 0, 0);
		if (all(equal(lp, at))) {
			return p.z;
		}
	}
	return 0;
}

// 土坑：每 14×10 一格，几率够就在格里随机一处放一个。0 没有，1 暗的那一道，2 下沿亮的那一道。
int dirt_pit(vec2 px) {
	vec2 cell_size = vec2(14.0, 10.0);
	vec2 cid = floor(px / cell_size);
	float r = hash21(cid + vec2(13.0, 7.0));
	if (r > pit_density) {
		return 0;
	}
	vec2 anchor = cid * cell_size + floor(hash22(cid) * vec2(7.0, 5.0));
	int kind = int(floor(fract(r * 19.7) * float(PIT_KINDS)));
	return stamp(PIT_SPAN[kind], px, anchor, 0);
}

// 这一簇草现在歪没歪：风的噪声顺着风向推过去，高过门槛的那一片里的草尖都歪。0 没歪，1 歪了。
int gust(vec2 anchor, float t) {
	if (t <= 0.001 || gust_amount <= 0.0 || gust_size <= 0.0) {
		return 0;
	}
	float u = mod((anchor.x - t * GUST_TRAVEL) / gust_size, GUST_WRAP);
	float v = anchor.y / (gust_size * GUST_ACROSS);
	float wind = value_noise_wrap(vec2(u, v + 4.1), GUST_WRAP) * (1.0 - GUST_FINE_SHARE)
		+ value_noise_wrap(vec2(u, v) * GUST_FINE, GUST_WRAP * GUST_FINE) * GUST_FINE_SHARE;
	float above = 1.0 - gust_amount + (hash21(anchor + vec2(3.3, 1.1)) - 0.5) * GUST_SPREAD;
	return wind > above ? 1 : 0;
}

// 草芽：每 11×10 一格，几率够就在格里随机一处放一簇。0 没有，1 暗的根，2 亮的尖。t 是已经乘过风推过去多快的时间。
int tiny_grass(vec2 px, float t) {
	vec2 cell_size = vec2(11.0, 10.0);
	vec2 cid = floor(px / cell_size);
	float r = hash21(cid + vec2(59.0, 23.0));
	if (r > tuft_density) {
		return 0;
	}
	vec2 anchor = cid * cell_size + floor(hash22(cid) * vec2(6.0, 5.0));
	int kind = int(floor(fract(r * 23.1) * float(TUFT_KINDS)));
	return stamp(TUFT_SPAN[kind], px, anchor, gust(anchor, t));
}

// Voronoi 一格里那个点在哪：格里随机一处，离格边至少留一成半。
vec2 crack_point(vec2 c) {
	return (c + 0.15 + 0.7 * vec2(hash21(c + vec2(21.1, 4.4)), hash21(c + vec2(6.6, 31.3)))) * CRACK_CELL;
}

// p 离最近一条格界几个像素：先找最近的那个点，再量到它跟周围每个点的中垂线的距离，取最小的。
float crack_border(vec2 p) {
	vec2 home = floor(p / CRACK_CELL);
	float best = 1e9;
	vec2 nearest_cell = home;
	vec2 to_nearest = vec2(0.0);
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 c = home + vec2(float(i), float(j));
			vec2 r = crack_point(c) - p;
			float d = dot(r, r);
			if (d < best) {
				best = d;
				nearest_cell = c;
				to_nearest = r;
			}
		}
	}
	float border = 1e9;
	for (int j = -2; j <= 2; j++) {
		for (int i = -2; i <= 2; i++) {
			if (i == 0 && j == 0) {
				continue;
			}
			vec2 r = crack_point(nearest_cell + vec2(float(i), float(j))) - p;
			vec2 n = r - to_nearest;
			border = min(border, dot(0.5 * (to_nearest + r), n) / length(n));
		}
	}
	return border;
}

// 这个像素是不是裂纹暗的那一道。先判两层噪声（便宜），过了才量离格界多远。
bool crack(vec2 px) {
	return crack_amount > 0.0
		&& value_noise(px / vec2(22.0, 16.0) + vec2(5.0, 2.0)) > 1.0 - crack_amount
		&& value_noise(px / 3.5 + vec2(1.3, 7.7)) > CRACK_GAPS
		&& crack_border(px + 0.5) < CRACK_WIDTH;
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	COLOR = base;
	bool dirt = same(base.rgb, dirt_base);
	bool grass = same(base.rgb, grass_base);
	if (base.a > 0.0 && (dirt || grass)) {
		vec2 px = floor(world_pos);
		float macro = value_noise(px * macro_scale) * 0.7 + value_noise(px * macro_scale * 2.3) * 0.3;
		vec3 col = base.rgb;
		if (dirt) {
			if (macro > DIRT_MACRO_ABOVE) {
				col = dirt_macro;
			}
			if (crack(px)) {
				col = dirt_pit_dark;
			} else if (crack(px - vec2(0.0, 1.0))) {
				col = dirt_pit_rim;
			}
			int pit = dirt_pit(px);
			if (pit == 1) {
				col = dirt_pit_dark;
			} else if (pit == 2) {
				col = dirt_pit_rim;
			}
		} else {
			if (macro > GRASS_MACRO_ABOVE) {
				col = grass_macro;
			}
			int tuft = tiny_grass(px, TIME * wind_speed);
			if (tuft == 1) {
				col = grass_blade_dark;
			} else if (tuft == 2) {
				col = grass_blade_light;
			}
		}
		COLOR = vec4(col, 1.0);
	}
}
