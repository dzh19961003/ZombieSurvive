shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear;
uniform float desaturate : hint_range(0.0, 1.0) = 0.40;
uniform vec3 cold_tint : source_color = vec3(0.68, 0.77, 0.90);
uniform vec3 haze_color : source_color = vec3(0.36, 0.45, 0.56);
uniform float haze_mix : hint_range(0.0, 0.3) = 0.09;
uniform float brightness : hint_range(0.0, 1.0, 0.01) = 0.70;

void fragment() {
	vec4 src = texture(screen_texture, SCREEN_UV);
	float luma = dot(src.rgb, vec3(0.299, 0.587, 0.114));
	vec3 col = mix(src.rgb, vec3(luma), desaturate);
	col *= cold_tint;

	vec2 centered = SCREEN_UV - vec2(0.5);
	float vig = smoothstep(0.18, 0.82, length(centered));
	col = mix(col, haze_color, haze_mix + 0.06 * vig);

	COLOR = vec4(col * brightness, 1.0);
}
