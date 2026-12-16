// 草与土：作者画的整块是平涂的一种颜色，这里只认那两种底色，按世界像素坐标往上加大斑、草芽与土坑。
// 别的颜色（双网格交界的暗边、岸边块的草边、崖面）原样不动。陆地那几层（陆地里头、草与土交界、岸边）都用它。
// 每个参数的值都在材质里（assets/self-drawn/tiles/ 下的 .tres），这里不给默认值；颜色要是色板里的，代码载入时核。
// 印章的形状、格子大小与哈希常数照作者那份地形方案（工作区根 terrain_system_design.html）里的地面着色器。
shader_type canvas_item;

/** 草的底色：要与地面图块表上草那块整块一样，着色器只认这个颜色。 */
uniform vec3 grass_base : source_color;
/** 草地上的大斑。 */
uniform vec3 grass_macro : source_color;
/** 草芽的根，暗的那一点。 */
uniform vec3 grass_blade_dark : source_color;
/** 草芽的尖，亮的那一点，会随风错开一个像素。 */
uniform vec3 grass_blade_light : source_color;
/** 裸土的底色：要与地面图块表上裸土那块整块一样。 */
uniform vec3 dirt_base : source_color;
/** 裸土上的大斑。 */
uniform vec3 dirt_macro : source_color;
/** 土坑暗的那一道。 */
uniform vec3 dirt_pit_dark : source_color;
/** 土坑下沿亮的那一道。 */
uniform vec3 dirt_pit_rim : source_color;
/** 大斑有多大：越小斑越大。0 是整片一种噪声值。 */
uniform float macro_scale : hint_range(0.0, 0.1, 0.001);
/** 多少格子里有土坑，0 到 1，0 是没有。 */
uniform float pit_density : hint_range(0.0, 1.0, 0.01);
/** 多少格子里有草芽，0 到 1，0 是没有。 */
uniform float tuft_density : hint_range(0.0, 1.0, 0.01);
/** 草尖摆动多快，0 是不动。 */
uniform float wind_speed : hint_range(0.0, 3.0, 0.01);

// 两个颜色算一样：8 位色差不到半档。纹理与材质里的颜色都是整档，所以只认得出那一种。
const float SAME = 0.5 / 255.0;
// 大斑盖住多少：噪声值超过这个才画大斑。
const float GRASS_MACRO_ABOVE = 0.56;
const float DIRT_MACRO_ABOVE = 0.58;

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

bool same(vec3 a, vec3 b) {
	return all(lessThan(abs(a - b), vec3(SAME)));
}

// 三种浅弧土坑：0 没有，1 暗的那一道，2 下沿亮的那一道。
int dirt_pit(vec2 px) {
	vec2 cell_size = vec2(14.0, 10.0);
	vec2 cid = floor(px / cell_size);
	float r = hash21(cid + vec2(13.0, 7.0));
	if (r > pit_density) {
		return 0;
	}
	vec2 jitter = floor(hash22(cid) * vec2(7.0, 5.0));
	ivec2 lp = ivec2(mod(px, cell_size) - jitter);
	int variant = int(floor(fract(r * 19.7) * 3.0));
	if (variant == 0) {
		if ((lp.y == 0 && (lp.x == 0 || lp.x == 4)) || (lp.y == 1 && lp.x >= 1 && lp.x <= 3)) {
			return 1;
		}
		if (lp.y == 2 && lp.x >= 1 && lp.x <= 3) {
			return 2;
		}
	} else if (variant == 1) {
		if (lp.y == 0 && lp.x >= 0 && lp.x <= 2) {
			return 1;
		}
		if (lp.y == 1 && lp.x >= 1 && lp.x <= 3) {
			return 2;
		}
	} else {
		if (lp.y == 0 && lp.x == 0) {
			return 1;
		}
		if (lp.y == 1 && lp.x == 1) {
			return 2;
		}
	}
	return 0;
}

// 三种小草芽：0 没有，1 暗的根，2 亮的尖。草尖每隔一阵错开一个像素。
int tiny_grass(vec2 px, float t) {
	vec2 cell_size = vec2(11.0, 10.0);
	vec2 cid = floor(px / cell_size);
	float r = hash21(cid + vec2(59.0, 23.0));
	if (r > tuft_density) {
		return 0;
	}
	vec2 jitter = floor(hash22(cid) * vec2(6.0, 5.0));
	ivec2 lp = ivec2(mod(px, cell_size) - jitter);
	int variant = int(floor(fract(r * 23.1) * 3.0));
	int sway = (t > 0.001 && sin(t * 2.2 + cid.x * 0.65 + cid.y * 0.25) > 0.68) ? 1 : 0;
	if (variant == 0) {
		if (lp.y == 1 && lp.x == 1) {
			return 1;
		}
		if (lp.y == 0 && (lp.x == sway || lp.x == 2 + sway)) {
			return 2;
		}
	} else if (variant == 1) {
		if (lp.y == 1 && lp.x == 0) {
			return 1;
		}
		if (lp.y == 0 && lp.x == 1 + sway) {
			return 2;
		}
	} else {
		if (lp.y == 1 && (lp.x == 0 || lp.x == 1)) {
			return 1;
		}
	}
	return 0;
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
