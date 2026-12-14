shader_type canvas_item;
render_mode unshaded;

uniform sampler2D motion_map : filter_linear, repeat_disable;
uniform float breath : hint_range(0.0, 1.0) = 0.0;
uniform vec2 wind = vec2(0.0);

varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 pixel = UV / TEXTURE_PIXEL_SIZE;
	vec2 mask_uv = (pixel - vec2(226.0, 875.0)) / vec2(264.0, 316.0);
	vec2 source_uv = UV;
	if (all(greaterThan(mask_uv, vec2(0.0))) && all(lessThan(mask_uv, vec2(1.0)))) {
		// Red weights the head, shoulders and torso. Green isolates the wind at the hair tips.
		vec2 influence = texture(motion_map, mask_uv).rg;
		float flutter = 0.77 + 0.23 * sin(pixel.x * 0.17 + pixel.y * 0.10);
		vec2 lift = vec2(0.9, -8.2) * breath * influence.r;
		vec2 hair = vec2(1.85, 1.28) * wind * flutter * influence.g;
		source_uv -= (lift + hair) * TEXTURE_PIXEL_SIZE;
	}
	COLOR = texture(TEXTURE, source_uv) * tint;
}
