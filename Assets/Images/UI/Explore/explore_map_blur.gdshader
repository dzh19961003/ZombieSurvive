shader_type canvas_item;
render_mode unshaded;

uniform sampler2D base_screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform float blur_radius : hint_range(1.0, 48.0) = 18.0;

void fragment() {
	float radius_pixels = blur_radius / (1920.0 * SCREEN_PIXEL_SIZE.y);
	float mip_level = log2(max(1.0, radius_pixels));
	vec3 base_color = textureLod(base_screen, SCREEN_UV, mip_level).rgb;

	float top_shade = 1.0 - smoothstep(0.0, 0.19, SCREEN_UV.y);
	float bottom_shade = smoothstep(0.80, 1.0, SCREEN_UV.y);
	float shade = 0.38 + 0.48 * max(top_shade, bottom_shade);
	COLOR = vec4(mix(base_color, vec3(0.034, 0.080, 0.12), shade), 1.0);
}
