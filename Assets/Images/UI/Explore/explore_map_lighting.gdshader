shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear;

// 0.0 = 晴天正常光线, 1.0 = 雨天阴沉冷色光线（雷雨略深）
uniform float rain_amount : hint_range(0.0, 1.0) = 0.0;
uniform float storm_amount : hint_range(0.0, 1.0) = 0.0;

// 0.0 = 晴天正常光线, 1.0 = 晴天下午黄昏暖色斜阳
uniform float dusk_amount : hint_range(0.0, 1.0) = 0.0;

// 0.0 = 白天/黄昏, 1.0 = 晴天夜晚冷色暮光
uniform float night_amount : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec3 src = texture(screen_texture, SCREEN_UV).rgb;
	float luma = dot(src, vec3(0.299, 0.587, 0.114));
	vec2 centered = SCREEN_UV - vec2(0.5);
	float vig = smoothstep(0.16, 0.86, length(centered));

	vec3 col = src;

	// 1. 雨天阴沉暗化（与基地 rooftop_rain_gloom.gdshader 视觉统一，保持地图可读性）
	if (rain_amount > 0.001) {
		float desat = mix(0.36, 0.44, storm_amount);
		vec3 rain_col = mix(src, vec3(luma), desat);
		vec3 cold_tint = mix(vec3(0.71, 0.80, 0.92), vec3(0.64, 0.74, 0.88), storm_amount);
		rain_col *= cold_tint;
		vec3 haze_color = vec3(0.30, 0.39, 0.50);
		rain_col = mix(rain_col, haze_color, 0.08 + 0.07 * vig);
		float rain_bright = mix(0.74, 0.67, storm_amount);
		rain_col *= rain_bright;
		col = mix(col, rain_col, rain_amount);
	}

	// 2. 晴天下午 → 黄昏（暖金斜阳 + 紫褐暗部 + 柔和暮色暗角）
	if (dusk_amount > 0.001) {
		// 保留暖色饱和度，让高光偏暖金橙、暗部带一丝暮色紫青
		vec3 dusk_col = col * vec3(1.08, 0.82, 0.60);
		vec3 shadow_tint = vec3(0.20, 0.11, 0.19);
		float shadow_mask = (1.0 - smoothstep(0.08, 0.58, luma)) * 0.24;
		dusk_col = mix(dusk_col, shadow_tint, shadow_mask);

		// 左上西斜夕阳暖光洗染，右下微暗
		float sun_grad = clamp(1.0 - dot(SCREEN_UV, vec2(0.62, 0.52)), 0.0, 1.0);
		vec3 sunset_glow = vec3(1.00, 0.56, 0.22);
		dusk_col += sunset_glow * (0.11 * sun_grad * sun_grad);

		// 柔和黄昏边缘暗角与轻度压暗
		vec3 dusk_vig_col = vec3(0.16, 0.09, 0.14);
		dusk_col = mix(dusk_col, dusk_vig_col, 0.16 * vig);
		dusk_col *= 0.89;

		col = mix(col, dusk_col, dusk_amount);
	}

	// 3. 晴天夜晚（冷蓝月光与深暮压暗）
	if (night_amount > 0.001) {
		vec3 night_col = mix(col, vec3(luma), 0.42);
		night_col *= vec3(0.56, 0.68, 0.88);
		night_col = mix(night_col, vec3(0.05, 0.09, 0.16), 0.14 + 0.14 * vig);
		night_col *= 0.64;
		col = mix(col, night_col, night_amount);
	}

	COLOR = vec4(col, 1.0);
}
