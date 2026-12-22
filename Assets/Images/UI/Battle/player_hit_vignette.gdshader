shader_type canvas_item;
render_mode unshaded;

void fragment() {
	vec2 edge = abs(UV * 2.0 - 1.0);
	float distance_to_center = length(edge * vec2(0.91, 0.96));
	float falloff = smoothstep(0.32, 1.14, distance_to_center);
	float rim = smoothstep(0.76, 1.0, max(edge.x, edge.y));
	vec3 red = mix(vec3(0.82, 0.05, 0.10), vec3(0.49, 0.008, 0.025), falloff);
	COLOR = vec4(red, (0.012 + 0.47 * falloff + 0.16 * rim) * COLOR.a);
}
