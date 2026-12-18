shader_type canvas_item;

uniform float time_sec = 0.0;
uniform float wind_strength : hint_range(0.0, 2.5, 0.05) = 1.0;

varying vec4 sprite_color;

void vertex() {
	sprite_color = COLOR;
}

float band_mask(float v, float lo, float hi, float feather) {
	return smoothstep(lo, lo + feather, v) * (1.0 - smoothstep(hi - feather, hi, v));
}

void fragment() {
	// Works consistently across tent_1, tent_2, and tent_3 in normalized UV space.
	// Left & right tied entrance drapes (avoiding side crates/chest and central cots/lantern).
	float flap_y = band_mask(UV.y, 0.48, 0.87, 0.07);
	float left_flap  = band_mask(UV.x, 0.32, 0.43, 0.035) * flap_y;
	float right_flap = band_mask(UV.x, 0.57, 0.65, 0.035) * flap_y;

	// Subtle breathing billow on the upper sloped canvas panels.
	float roof_y = band_mask(UV.y, 0.25, 0.50, 0.07);
	float left_slope  = band_mask(UV.x, 0.24, 0.45, 0.05) * roof_y;
	float right_slope = band_mask(UV.x, 0.55, 0.76, 0.05) * roof_y;

	float wave_l = sin(time_sec * 1.65 + UV.y * 5.2) + 0.35 * sin(time_sec * 3.1 - UV.y * 8.0);
	float wave_r = sin(time_sec * 1.55 + UV.y * 5.0 + 1.1) + 0.35 * sin(time_sec * 2.9 - UV.y * 7.5 + 0.7);
	float billow = sin(time_sec * 1.25 - UV.x * 3.5 + UV.y * 2.5);

	vec2 disp_px = wind_strength * (
		left_flap  * vec2(2.3 * wave_l + 0.55, 0.55 * sin(time_sec * 2.4)) +
		right_flap * vec2(2.1 * wave_r + 0.50, 0.55 * cos(time_sec * 2.2)) +
		(left_slope + right_slope) * vec2(0.85 * billow, -0.65 * billow)
	);

	COLOR = sprite_color * texture(TEXTURE, UV - disp_px * TEXTURE_PIXEL_SIZE);
}
