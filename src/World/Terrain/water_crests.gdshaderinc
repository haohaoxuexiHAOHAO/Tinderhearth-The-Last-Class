// 水面上一道道细的浪尖：浅水（outdoor_water.gdshader）与深水（outdoor_deep.gdshader）共用这一份，各自的材质里填各自的颜色与快慢。
// 照 Francisco Cidade 的 Pixel Water 那份的做法：一张随时间变的噪声当水面的高低，高低刚越过一档的那一行描一道。
// 噪声在原地变、不往哪边漂，所以整片水看不出在流；各处变的先后错开，整片水也没有一起变快、一起变慢的拍子。
// 只换颜色、不挪取样位置（设计仓 production/场景绘制约定.md 的「动态水」一节）。

// 浪尖淡的那一档画在高过多少的地方：浪尖最少时是前一个数，最多时是后一个数。
const float CREST_FEW = 0.80;
const float CREST_MANY = 0.45;
// 亮的那一档比淡的那一档高这么多。
const float CREST_PEAK_ABOVE = 0.11;
// 换一张噪声的次数绕这么多圈回来，免得时间久了取样坐标太大、单精度的哈希变糊。
const float SLICES = 64.0;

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
float water_height(vec2 px, float t, float size) {
	float p = value_noise(px / vec2(53.0, 31.0) + vec2(7.0, 3.0)) * 3.0;
	return noise_in_place(px / (vec2(14.0, 6.0) * size), t * 0.25 / size + p) * 0.65
		+ noise_in_place(px / (vec2(7.0, 3.0) * size) + vec2(5.3, 2.1), t * 0.45 / size + 3.7 + p) * 0.35;
}

// 这个像素是不是浪尖：0 不是，1 淡的那一档，2 亮的那一档。t 是已经乘过快慢的时间，density 是浪多密，amount 是浪尖多不多。
// 只描上沿：这一行高过那一档、上面一行还没有，于是是一道道浪尖，不是一圈圈等高线。
int water_crest(vec2 px, float t, float density, float amount) {
	if (amount <= 0.0) {
		return 0;
	}
	float size = 1.0 / max(density, 0.01);
	float soft = mix(CREST_FEW, CREST_MANY, amount);
	float peak = soft + CREST_PEAK_ABOVE;
	float h = water_height(px, t, size);
	float above = water_height(px - vec2(0.0, 1.0), t, size);
	if (h >= peak && above < peak) {
		return 2;
	}
	if (h >= soft && above < soft) {
		return 1;
	}
	return 0;
}
