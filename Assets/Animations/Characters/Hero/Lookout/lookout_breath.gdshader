shader_type canvas_item;

#include "res://Assets/Images/Base/night_light_wave.gdshaderinc"

uniform float breath_phase = 0.0;
uniform float lift_pixels = 5.0;
uniform float lift_rigid_end = 0.38;
uniform float lift_fade_end = 0.66;
uniform bool tent_lighting = false;
uniform float tent_warmth = 1.0;
uniform float tent_left_light = 1.0;
uniform float tent_phase = 0.0;
uniform float tent_flicker_strength = 1.0;
varying vec4 sprite_color;
varying float tent_flicker;

void vertex() {
	sprite_color = COLOR;
	tent_flicker = 1.0 + tent_flicker_strength * night_light_wave(TIME, tent_phase);
	// Extend the top edge so raised hair stays inside the drawn rectangle.
	float headroom = (lift_pixels + 1.0) * (1.0 - UV.y);
	VERTEX.y -= headroom;
	UV.y -= headroom * TEXTURE_PIXEL_SIZE.y;
}

void fragment() {
	float inhale = 0.5 - 0.5 * cos(TAU * breath_phase);
	float lift_weight = 1.0 - smoothstep(lift_rigid_end, lift_fade_end, UV.y);
	float chest_weight = smoothstep(0.32, 0.48, UV.y) * (1.0 - smoothstep(0.54, 0.66, UV.y));
	vec2 offset_px = vec2(3.5 * (UV.x - 0.47) * chest_weight, -lift_pixels * lift_weight);
	vec2 source_uv = UV - offset_px * TEXTURE_PIXEL_SIZE * inhale;
	COLOR = sprite_color * texture(TEXTURE, source_uv);
	if (tent_lighting) {
		float interior = 1.0 - smoothstep(0.55, 0.96, source_uv.y);
		float left_rim = (1.0 - smoothstep(0.20, 0.65, source_uv.x)) * tent_left_light;
		float warm = clamp((0.70 + 0.26 * left_rim) * interior * tent_warmth * tent_flicker, 0.0, 1.0);
		COLOR.rgb *= mix(vec3(0.57, 0.67, 0.86), vec3(1.45, 1.08, 0.66), warm);
	}
}
