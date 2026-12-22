shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform float progress : hint_range(0.0, 1.0) = 0.0;

// 局部坐标沿刀锋方向，起点与末端都收成尖角。
float streak(vec2 point, vec2 start, vec2 end, float radius) {
	vec2 axis = end - start;
	float t = clamp(dot(point - start, axis) / max(dot(axis, axis), 0.001), 0.0, 1.0);
	float width = radius * min(4.0 * t, 1.3333 * (1.0 - t));
	float d = length(point - mix(start, end, t));
	return 1.0 - smoothstep(max(0.0, width - 1.0), width + 0.8, d);
}

void fragment() {
	// 设计画布上的命中点固定在胸前。斜线从左上延伸至右下，避开部位卡片。
	vec2 delta = (UV - 0.5) * vec2(1024.0, 832.0);
	vec2 axis = normalize(vec2(1.0, 0.8));
	vec2 p = vec2(dot(delta, axis), dot(delta, vec2(-axis.y, axis.x)));
	float fade = 1.0 - progress;
	float travel = 1.0 - fade * fade * fade;
	float flash = exp2(-7.0 * progress);

	// 白色刃口先亮起，背面的蓝色拖尾沿斩击方向迅速收窄。
	float x = p.x - 30.0 * travel;
	float y = p.y - 0.00055 * x * x - 5.0 * travel;
	float t = clamp((x + 445.0) / 880.0, 0.0, 1.0);
	float taper = 4.0 * t * (1.0 - t);
	float strength = taper * (0.4 + 0.72 * t);
	float width = (3.0 + 15.0 * fade * fade) * strength;
	float edge = y + width;
	float dist = abs(y) - width;
	float aa = max(0.6 * fwidth(y), 0.6);
	float visible = smoothstep(0.0, 0.065, taper);
	float blade = (1.0 - smoothstep(-aa, aa, dist)) * visible;
	float contour = (1.0 - smoothstep(-aa, aa, dist - 4.8 * strength)) * visible;
	// 勾边比亮刃先退，从起刀方向消散。
	float outline = max(contour - blade, 0.0) * fade * fade * fade;
	float sweep = smoothstep(-0.46, 0.0, t - 1.08 * progress);
	float blue = smoothstep(0.0, 1.0, edge / max(2.0 * width, 0.1));
	vec3 steel = mix(vec3(1.0), vec3(0.13, 0.74, 1.0), blue * blue);
	vec3 ink = vec3(0.02, 0.10, 0.19);
	vec3 color = ink * outline + steel * blade;
	float glow = exp2(-abs(y) / 15.0) * strength;
	color += vec3(0.05, 0.44, 0.92) * glow * (1.0 - blade - outline);
	float echo = abs(y - (18.0 + 22.0 * travel) * strength);
	color += vec3(0.47, 0.85, 1.0) * (1.0 - smoothstep(0.1, 3.3, echo)) * strength * fade;
	color *= sweep;

	// 命中瞬间的放射光和碎火星分别衰减，避免整条刀光一起漂移。
	vec2 q = p * (1.0 + progress * 2.5);
	float burst = max(streak(q, vec2(0.0), vec2(-24.0, -146.0), 9.0),
		streak(q, vec2(0.0), vec2(18.0, 108.0), 8.0));
	burst = max(burst, streak(q, vec2(0.0), vec2(-68.0, -52.0), 6.0));
	burst = max(burst, streak(q, vec2(0.0), vec2(65.0, 46.0), 6.0));
	float impact = exp2(-length(p) / 25.0);
	color += vec3(1.0, 0.91, 0.65) * (burst * 1.6 + impact * 2.1) * flash;

	float sparks = 0.0;
	if (dot(p, p) < 310.0 * 310.0) {
		for (int i = 0; i < 12; i++) {
			float n = float(i);
			float angle = 2.4 * n + 0.42;
			vec2 ray = vec2(cos(angle), sin(angle));
			float seed = fract(n * 0.618 + 0.33);
			vec2 start = ray * (38.0 + seed * 82.0 + travel * (92.0 + seed * 62.0));
			vec2 end = start + ray * (22.0 + 49.0 * seed) * fade;
			sparks = max(sparks, streak(p, start, end, 1.5 + 3.2 * seed));
		}
	}
	color += vec3(1.7, 1.03, 0.38) * sparks * fade;
	COLOR = vec4(color, (blade + outline) * sweep) * fade;
}
