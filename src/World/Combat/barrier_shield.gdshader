// 「屏障」的护罩：挂着屏障的人身上罩一个半透明的蓝色穹顶。原稿是作者写的那一份护盾着色器，样子照它：
// 最外一圈深蓝硬描边，往里一道冰青亮边、一层能量壳，中间很淡、不挡人；左上一弯高光，两道光斜着扫过，整个穹顶一起一伏一个像素。
// 屏障剩得少了右上、左下裂开，外圈闪；挨了一下闪白、扩一圈波纹；挡完一块块碎掉，碎口亮一下。
// 与原稿不同的只有这几处：画在 BarrierShield 画的一块方框上（src/World/Combat/BarrierShield.cs），按本地坐标算、不用 UV，
// 原点是站位的脚底，方框照 rect_size 与 center_height 摆；参数都填在材质里（assets/self-drawn/battle_fx/barrier.tres），
// 这里不给默认值；不吃灯光。颜色要取色板里的，开打时核（rules/Combat/BarrierLookCheck.cs）。
// hp_ratio、hit_flash、break_progress 三格由代码照局面设，每个人一份材质。
shader_type canvas_item;
render_mode blend_mix, unshaded;

/** 画护罩的那一块方框多大，以像素计：穹顶在它正中，四周留出起伏与波纹的余地。 */
uniform vec2 rect_size;
/** 穹顶横、竖两个半径，以像素计。 */
uniform vec2 ellipse_radius;
/** 穹顶中心离脚底多高，以像素计：一般是人的一半高。 */
uniform float center_height : hint_range(0.0, 64.0, 1.0);

/** 最外一圈硬描边：草地、土地、水面上都看得清轮廓。 */
uniform vec4 col_outline : source_color;
/** 描边里面那一道亮边；左上那一弯高光与扫过的光也用它。 */
uniform vec4 col_rim : source_color;
/** 亮边再往里那一层能量壳。 */
uniform vec4 col_mid : source_color;
/** 中间那一片：很淡，不挡人的脸。 */
uniform vec4 col_core : source_color;
/** 挨打、剩得少时闪的那一下，与碎开的口子。 */
uniform vec4 col_flash : source_color;

/** 一起一伏多快。 */
uniform float breathe_speed : hint_range(0.0, 6.0);
/** 一起一伏最多挪几个像素：0 不动，1 上下各一个像素。 */
uniform float breathe_px : hint_range(0.0, 1.0);
/** 斜着扫过的光多久一趟，以秒计。 */
uniform float sheen_period : hint_range(0.8, 6.0);
/** 中间那一片画不画很淡的菱形纹。 */
uniform bool show_lattice;
/** 能量壳往里那一圈用不用像素抖动过渡。 */
uniform bool use_dither;

/** 屏障还剩几成，代码照局面设：不到 0.35 时裂开、外圈闪。 */
uniform float hp_ratio : hint_range(0.0, 1.0);
/** 挨了一下的那一闪，代码设成 1 再一点点退回 0：退的时候一圈波纹往外扩。 */
uniform float hit_flash : hint_range(0.0, 1.0);
/** 碎到几成，代码从 0 推到 1：0 是完好，1 是碎完。 */
uniform float break_progress : hint_range(0.0, 1.0);

varying vec2 local;

// 4 × 4 的有序抖动，不用数组。
float bayer2(vec2 a) {
	a = floor(a);
	return fract(a.x * 0.5 + a.y * a.y * 0.75);
}

float bayer4(vec2 a) {
	vec2 m = mod(floor(a), 4.0);
	return bayer2(0.5 * m) * 0.25 + bayer2(m);
}

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

// 椭圆的有向距离，以像素计：里面是负的，外面是正的。
float ellipse_sdf(vec2 p, vec2 r) {
	vec2 pr = p / r;
	float k0 = length(pr);
	if (k0 < 0.0001) {
		return -min(r.x, r.y);
	}
	float k1 = length(p / (r * r));
	return k0 * (k0 - 1.0) / max(k1, 0.0001);
}

void vertex() {
	local = VERTEX;
}

void fragment() {
	// 照整像素算，一个像素一个结果。方框的左上角在脚底往左半个宽、往上中心高再加半个高。
	vec2 origin = vec2(-rect_size.x * 0.5, -center_height - rect_size.y * 0.5);
	vec2 px = clamp(floor(local - origin), vec2(0.0), rect_size - vec2(1.0));
	vec2 center = rect_size * 0.5;

	// 一起一伏只挪整像素：-1、0、+1。
	float breath_offset = floor(sin(TIME * breathe_speed) * breathe_px + 0.5);
	vec2 p = (px + vec2(0.5)) - vec2(center.x, center.y + breath_offset);

	float d = ellipse_sdf(p, ellipse_radius);
	if (d > 0.65) {
		discard;
	}

	float bayer = bayer4(px);
	vec4 out_col = vec4(0.0);

	// 一层一层：描边、亮边、能量壳、中间。
	if (d > -0.35) {
		out_col = col_outline;
	} else if (d > -1.55) {
		out_col = col_rim;
	} else if (d > -2.85) {
		out_col = col_mid;
	} else {
		out_col = col_core;

		if (use_dither && d > -4.6 && bayer > 0.55) {
			out_col = vec4(col_mid.rgb, col_mid.a * 0.52);
		}

		// 每 6 个像素一格的菱形纹，跟着时间一明一暗。
		if (show_lattice) {
			vec2 g = mod(px, vec2(6.0));
			float diamond = abs(g.x - 3.0) + abs(g.y - 3.0);
			float pulse = 0.08 + 0.06 * step(0.3, sin(TIME * 2.0 + px.y * 0.15));
			if (abs(diamond - 3.0) < 0.1 && bayer > 0.45) {
				out_col = vec4(col_rim.rgb, max(out_col.a, pulse + 0.12));
			}
		}
	}

	// 左上那一弯高光：光从左上来。
	if (d >= -2.6 && d <= -1.35 && p.x < -1.5 && p.y < -3.0 && (p.x / ellipse_radius.x + p.y / ellipse_radius.y) < -0.92) {
		out_col = col_rim;
	}

	// 两道斜着扫过的光，只在亮边里面走；一趟的前后留着空当，不一直闪。
	if (d <= -1.55) {
		float cycle = fract(TIME / max(sheen_period, 0.8));
		float sweep_pos = mix(-38.0, 48.0, cycle);
		float diag = p.x + p.y * 0.72;
		bool main_bar = abs(diag - sweep_pos) < 1.5;
		bool tail_bar = abs(diag - (sweep_pos - 4.0)) < 0.65;
		if (main_bar || tail_bar) {
			out_col = vec4(col_rim.rgb, main_bar ? 0.68 : 0.42);
		}
	}

	// 剩得少了：右上、左下两道裂纹，外圈一闪一闪。
	if (hp_ratio < 0.35) {
		float warn_blink = step(0.0, sin(TIME * 10.0));
		bool crack_a = (p.y > -12.0 && p.y < -4.0 && abs(p.x - (p.y * 0.6 + 11.5)) < 0.75);
		bool crack_b = (p.y > 4.0 && p.y < 11.0 && abs(p.x - (p.y * -0.55 - 3.5)) < 0.75);
		if ((crack_a || crack_b) && d <= -0.35) {
			out_col = col_flash;
		} else if (d > -1.55 && warn_blink > 0.5) {
			out_col = vec4(col_flash.rgb, out_col.a);
		}
	}

	// 挨了一下：一圈波纹往外扩，刚挨的那一会儿整个闪白。
	if (hit_flash > 0.02) {
		float max_r = max(ellipse_radius.x, ellipse_radius.y);
		float ripple_r = (1.0 - hit_flash) * max_r * 1.15;
		bool on_ring = abs(length(p) - ripple_r) < 1.4;
		if (on_ring || hit_flash > 0.55) {
			out_col = vec4(col_flash.rgb, max(out_col.a, 0.88));
		} else {
			out_col = vec4(mix(out_col.rgb, col_flash.rgb, hit_flash * 0.65), min(1.0, out_col.a + hit_flash * 0.28));
		}
	}

	// 碎掉：两个像素一块，一块块消失，碎口亮一下。
	if (break_progress > 0.001) {
		float threshold = hash21(floor(px / 2.0)) * 0.72 + bayer * 0.28;
		if (threshold < break_progress) {
			discard;
		}
		if (threshold < break_progress + 0.14) {
			out_col = col_flash;
		}
	}

	COLOR = out_col;
}
