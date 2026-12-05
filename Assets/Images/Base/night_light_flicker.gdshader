shader_type canvas_item;

uniform vec4 main_area;
uniform vec4 spill_area;
uniform vec4 left_area;
uniform vec4 right_area;
uniform float strength : hint_range(0.0, 1.0) = 1.0;
uniform float phase = 0.0;

varying vec3 light_changes;

float area_weight(vec2 pixel, vec4 area) {
	vec2 distance_to_center = (pixel - area.xy) / max(area.zw, vec2(1.0));
	float radius_squared = dot(distance_to_center, distance_to_center);
	return (1.0 - smoothstep(0.13, 1.0, radius_squared)) * step(1.0, area.z);
}

float flicker(float time, float offset) {
	return 0.035 * sin(time * 4.9 + offset)
		+ 0.019 * sin(time * 8.3 + offset * 1.62)
		+ 0.013 * sin(time * 2.31 + offset * 0.73)
		+ 0.007 * sin(time * 13.7 + offset * 2.08);
}

void vertex() {
	light_changes = strength * vec3(
		flicker(TIME, phase),
		flicker(TIME, phase + 2.71),
		flicker(TIME, phase + 5.34)
	);
}

void fragment() {
	vec2 pixel = UV / TEXTURE_PIXEL_SIZE;
	float main_mask = max(area_weight(pixel, main_area), area_weight(pixel, spill_area));
	float left_mask = area_weight(pixel, left_area);
	float right_mask = area_weight(pixel, right_area);

	// Keep orange spill and bright lamp cores while leaving the blue night fill steady.
	float warm = smoothstep(0.012, 0.20, COLOR.r - COLOR.b);
	float lamp_core = smoothstep(0.53, 0.88, min(COLOR.r, COLOR.g));
	float baked_light = max(warm, lamp_core);
	float change = dot(vec3(main_mask, left_mask, right_mask), light_changes);
	COLOR.rgb *= 1.0 + baked_light * change;
}
