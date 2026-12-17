// 岸边：北、西、东岸草边外面一道亮线，南岸崖脚下一道白浪，白浪下面是崖面的倒影。
// 哪个像素画什么由代码照陆地轮廓算好，写成一张图交给这里（rules/Foundation/Terrain/ShoreEffects.cs）：
// 红绿蓝是倒影对着的那个颜色；透明度那一字节低 5 位是离崖脚几个像素，32 亮线，64 上面有崖面，128 有倒影的颜色。
// 这一层夹在浅水与深水之间，所以只画在浅水上。颜色、白浪多厚、浪多快、倒影多长在材质里，这里不给默认值。
// 白浪照两份成熟的做法叠起来：厚薄由随时间慢慢变的噪声定，离崖脚越远越难够着（Roystan 的 Toon Water 那份门槛法）；
// 外面一道道浪推到崖脚，到了就并进白浪、白浪厚一下（Francisco Cidade 的 Pixel Water：离岸的距离加上时间，浪总往岸上走）。
shader_type canvas_item;

/** 岸边亮线。 */
uniform vec3 line_color : source_color;
/** 白浪紧挨着崖脚的那一排，和白浪里头厚的那几排。 */
uniform vec3 foam_near : source_color;
/** 白浪靠外的那一两排。 */
uniform vec3 foam_far : source_color;
/** 浪刚推过来、离崖脚还远的那一半路。 */
uniform vec3 wave_far : source_color;
/** 浪快推到崖脚的那一半路。 */
uniform vec3 wave_near : source_color;
/** 倒影亮的那一档：崖面上比「倒影中间」那一档的界线亮的像素倒成它。 */
uniform vec3 reflection_light : source_color;
/** 倒影中间那一档。 */
uniform vec3 reflection_mid : source_color;
/** 倒影暗的那一档。 */
uniform vec3 reflection_dark : source_color;
/** 崖面上比这个颜色暗（或一样亮）的像素，倒影成暗的那一档。 */
uniform vec3 reflection_dark_limit : source_color;
/** 崖面上比这个颜色暗（或一样亮）、又比上一条亮的像素，倒影成中间那一档。 */
uniform vec3 reflection_mid_limit : source_color;
/** 白浪最薄几行，从崖脚往下数，一直都在。 */
uniform int foam_thinnest : hint_range(0, 8);
/** 白浪最厚几行。 */
uniform int foam_thickest : hint_range(0, 12);
/** 白浪厚薄沿岸起伏多密：越大，一段起伏越短。 */
uniform float foam_wobble_scale : hint_range(0.0, 1.0, 0.001);
/** 白浪厚薄变得多快，0 是不变。 */
uniform float foam_wobble_speed : hint_range(0.0, 5.0, 0.01);
/** 几秒推来一道浪，0 是没有浪。 */
uniform float wave_period : hint_range(0.0, 10.0, 0.01);
/** 浪从白浪最薄那层外面第几行开始往崖脚推。 */
uniform int wave_travel : hint_range(0, 15);
/** 每一道浪断开多少：0 是整条不断，1 是全断。 */
uniform float wave_gaps : hint_range(0.0, 1.0, 0.01);
/** 同一道浪沿岸先到后到差多少，按一道浪的几成算。 */
uniform float wave_spread : hint_range(0.0, 2.0, 0.01);
/** 倒影最短几个像素（白浪最薄那层下面算起），每三列像素随机取一个长度。 */
uniform int reflection_shortest : hint_range(0, 15);
/** 倒影最长几个像素。 */
uniform int reflection_longest : hint_range(0, 15);

// 两个亮度算一样：差不到 8 位的半档。
const float SAME = 0.5 / 255.0;
// 白浪多一行的门槛从这一档排到那一档：噪声高过几档，就比最薄的多几行。
const float FOAM_GATE_LOW = 0.30;
const float FOAM_GATE_HIGH = 0.74;
// 浪推到这一成，就算拍到崖脚：并进白浪，白浪厚一行。
const float WAVE_HIT = 0.86;
// 浪走过这一成，换成靠近崖脚那一半的颜色。
const float WAVE_HALF = 0.45;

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

// 沿岸一维的值噪声：每个整数点掷一个数，中间平滑接起来。
float noise1(float u, float seed) {
	float i = floor(u);
	float f = fract(u);
	return mix(hash21(vec2(i + 0.5, seed)), hash21(vec2(i + 1.5, seed)), f * f * (3.0 - 2.0 * f));
}

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// 这一列白浪现在几行厚。两层噪声都随时间慢慢变，一层管大的起伏、一层管细的毛边；崖脚那一行（离崖脚的行数）也掺进去，
// 不同的两段崖不会一起动。从崖脚往外一行一行数，够不着就停，所以白浪一直连着崖脚、不散成满水面的碎点。
int foam_rows(float x, float foot) {
	float n = value_noise(vec2(x * foam_wobble_scale + foot * 5.7, TIME * foam_wobble_speed + foot * 3.1)) * 0.8
		+ value_noise(vec2(x * foam_wobble_scale * 2.4 + 17.0, TIME * foam_wobble_speed * 2.0 + foot * 1.7)) * 0.2;
	int extra = max(foam_thickest - foam_thinnest, 0);
	int rows = foam_thinnest;
	for (int k = 0; k < 12; k++) {
		if (k >= extra) {
			break;
		}
		float gate = extra > 1 ? mix(FOAM_GATE_LOW, FOAM_GATE_HIGH, float(k) / float(extra - 1)) : mix(FOAM_GATE_LOW, FOAM_GATE_HIGH, 0.5);
		if (n > gate) {
			rows++;
		}
	}
	return rows;
}

void fragment() {
	ivec2 size = textureSize(TEXTURE, 0);
	vec4 m = texelFetch(TEXTURE, clamp(ivec2(floor(UV * vec2(size))), ivec2(0), size - 1), 0);
	int bits = int(round(m.a * 255.0));
	vec2 px = floor(world_pos);
	vec4 col = vec4(0.0);
	if ((bits & 64) != 0) {
		int below = bits & 31;
		float foot = px.y - float(below);

		// 浪：这一列现在推到了一道浪的几成（0 刚出现，1 拍到崖脚）。沿岸的先后慢慢变，同一道浪这一段先到、那一段后到；
		// 每一道断在哪几列每一道各掷各的。
		bool waves = wave_period > 0.0;
		float progress = 0.0;
		int wave_row = -1;
		if (waves) {
			float k = TIME / wave_period + noise1(px.x * 0.012 + foot * 0.37, foot + 0.5) * wave_spread;
			float cycle = floor(k);
			progress = k - cycle;
			if (noise1(px.x * 0.12 + cycle * 7.3, foot + 3.5) >= wave_gaps) {
				wave_row = foam_thinnest + 1 + int(round((1.0 - progress) * float(wave_travel)));
			}
		}
		bool hit = waves && progress >= WAVE_HIT;
		int rows = foam_rows(px.x, foot) + (hit ? 1 : 0);

		int span = max(reflection_longest - reflection_shortest + 1, 1);
		int mirror_length = reflection_shortest + int(floor(hash21(vec2(floor(px.x / 3.0), 7.0)) * float(span)));
		if (below <= rows) {
			col = vec4(below == 1 || rows - below >= 2 ? foam_near : foam_far, 1.0);
		} else if (!hit && below == wave_row) {
			col = vec4(progress >= WAVE_HALF ? wave_near : wave_far, 1.0);
		} else if ((bits & 128) != 0 && below - foam_thinnest <= mirror_length) {
			float l = luma(m.rgb);
			vec3 shade = reflection_light;
			if (l <= luma(reflection_dark_limit) + SAME) {
				shade = reflection_dark;
			} else if (l <= luma(reflection_mid_limit) + SAME) {
				shade = reflection_mid;
			}
			col = vec4(shade, 1.0);
		}
	}
	if (col.a == 0.0 && (bits & 32) != 0) {
		col = vec4(line_color, 1.0);
	}
	COLOR = col;
}
