// 水面：作者画的浅水、深水整块是平涂的一种颜色，这里只认那一种底色，按世界像素坐标往上加一道道细的浪尖与零星闪光。
// 浅水、深水各用一份材质（assets/self-drawn/tiles/ 下的 .tres），底色与浪尖的颜色各填各的；深水不闪光，闪光的几率填 0。
// 别的颜色（深水那一套交界的过渡色）原样不动。值都在材质里，这里不给默认值；颜色要是色板里的，代码载入时核。
// 浪尖照 Francisco Cidade 的 Pixel Water 那份的做法：一张随时间变的噪声当水面的高低，高低刚越过一档的那一行描一道。
// 噪声在原地变、不往哪边漂，所以整片水看不出在流；各处变的先后错开，整片水也没有一起变快、一起变慢的拍子。
// 只换颜色、不挪取样位置（设计仓 production/场景绘制约定.md 的「动态水」一节）。
shader_type canvas_item;

/** 底色：要与地面图块表上这种水那块整块一样，着色器只认这个颜色。 */
uniform vec3 base_color : source_color;
/** 浪尖淡的那一档。 */
uniform vec3 ripple_soft : source_color;
/** 浪尖亮的那一档，画在高的那几处。 */
uniform vec3 ripple_peak : source_color;
/** 闪光的颜色。闪光的几率是 0 时用不上，照样要填色板里的一种。 */
uniform vec3 sparkle_color : source_color;
/** 水面的高低变得多快，0 是不动。 */
uniform float wave_speed : hint_range(0.0, 3.0, 0.01);
/** 浪多密：越大，一道道浪越小越密。 */
uniform float ripple_density : hint_range(0.5, 2.0, 0.01);
/** 浪尖多不多，0 到 1，0 是没有浪尖。 */
uniform float ripple_amount : hint_range(0.0, 1.0, 0.01);
/** 多少格子会闪光，0 到 1，0 是不闪。 */
uniform float sparkle_chance : hint_range(0.0, 1.0, 0.001);

// 两个颜色算一样：8 位色差不到半档。
const float SAME = 0.5 / 255.0;
// 浪尖淡的那一档画在高过多少的地方：浪尖最少时是前一个数，最多时是后一个数。
const float CREST_FEW = 0.80;
const float CREST_MANY = 0.45;
// 亮的那一档比淡的那一档高这么多。
const float CREST_PEAK_ABOVE = 0.11;
// 换一张噪声的次数绕这么多圈回来，免得时间久了取样坐标太大、单精度的哈希变糊。
const float SLICES = 64.0;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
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

// 随时间原地变的值噪声：时间每过一个整数换一张二维噪声，中间平滑接过去。
float noise_in_place(vec2 p, float t) {
	float t0 = floor(t);
	float f = t - t0;
	float s = f * f * (3.0 - 2.0 * f);
	float a = value_noise(p + vec2(37.1, 11.7) * mod(t0, SLICES));
	float b = value_noise(p + vec2(37.1, 11.7) * mod(t0 + 1.0, SLICES));
	return mix(a, b, s);
}

// 水面这一点有多高：两层，横着拉长，像俯视里一道道横的浪。各处换噪声的先后由一张不动的噪声错开。
float height(vec2 px, float t, float size) {
	float p = value_noise(px / vec2(53.0, 31.0) + vec2(7.0, 3.0)) * 3.0;
	return noise_in_place(px / (vec2(14.0, 6.0) * size), t * 0.25 / size + p) * 0.65
		+ noise_in_place(px / (vec2(7.0, 3.0) * size) + vec2(5.3, 2.1), t * 0.45 / size + 3.7 + p) * 0.35;
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	COLOR = base;
	if (base.a > 0.0 && all(lessThan(abs(base.rgb - base_color), vec3(SAME)))) {
		vec2 px = floor(world_pos);
		float t = TIME * wave_speed;
		float size = 1.0 / max(ripple_density, 0.01);
		vec3 col = base_color;
		bool crest = false;

		// 只描上沿：这一行高过那一档、上面一行还没有，于是是一道道浪尖，不是一圈圈等高线。
		if (ripple_amount > 0.0) {
			float soft = mix(CREST_FEW, CREST_MANY, ripple_amount);
			float peak = soft + CREST_PEAK_ABOVE;
			float h = height(px, t, size);
			float above = height(px - vec2(0.0, 1.0), t, size);
			if (h >= peak && above < peak) {
				col = ripple_peak;
				crest = true;
			} else if (h >= soft && above < soft) {
				col = ripple_soft;
				crest = true;
			}
		}

		if (!crest) {
			float cell = hash21(floor(vec2(px.x * 0.5, px.y) / 6.0));
			float pulse = sin(TIME * (1.2 + cell * 1.6) + cell * 6.2831);
			vec2 local = mod(px, vec2(12.0, 6.0));
			bool spot = (local.x == 4.0 || local.x == 5.0) && local.y == 2.0;
			if (cell >= 1.0 - sparkle_chance && pulse >= 0.86 && spot) {
				col = sparkle_color;
			}
		}
		COLOR = vec4(col, 1.0);
	}
}
