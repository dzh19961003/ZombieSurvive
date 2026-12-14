shader_type canvas_item;
render_mode unshaded;

uniform vec2 region_size = vec2(172.0, 112.0);
uniform vec2 origin = vec2(39.0, 88.0);
uniform vec2 drift = vec2(83.0, -54.0);
uniform vec2 puff_size = vec2(10.0, 7.0);
uniform float lifetime = 7.5;
uniform float phase = 0.0;
uniform vec4 smoke_color : source_color = vec4(0.36, 0.23, 0.27, 0.34);

float hash(vec2 cell) {
	vec2 p = fract(cell * vec2(0.1031, 0.11369));
	p += dot(p, p.yx + 19.19);
	return fract((p.x + p.y) * p.x);
}

float noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 blend = fract(p);
	blend *= blend * (3.0 - 2.0 * blend);
	return mix(
		mix(hash(cell), hash(cell + vec2(1.0, 0.0)), blend.x),
		mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0)), blend.x),
		blend.y
	);
}

void fragment() {
	vec2 pixel = UV * region_size;
	vec2 along = normalize(drift);
	vec2 across = vec2(-along.y, along.x);
	float transparency = 1.0;
	for (int i = 0; i < 5; i++) {
		float layer = float(i);
		float age = fract(TIME / lifetime + phase + layer * 0.2);
		vec2 variation = vec2(14.0, 5.0) * (hash(vec2(layer, phase)) - 0.5);
		vec2 center = origin + (drift + variation) * age;
		center += across * (sin(age * 8.0 + layer * 2.4) - sin(layer * 2.4)) * 2.8;
		vec2 delta = pixel - center;
		vec2 radii = puff_size * mix(0.77, 1.82, age);
		vec2 shape = vec2(dot(delta, along), dot(delta, across)) / radii;
		if (dot(shape, shape) > 2.89) {
			continue;
		}
		vec2 sample_point = shape * 1.7 + vec2(layer * 9.3, phase * 5.0 - age * 1.65);
		float billow = 0.69 * noise(sample_point) + 0.31 * noise(sample_point * 2.17);
		float edge = length(shape) + (billow - 0.48) * 0.75;
		float density = (1.0 - smoothstep(0.16, 1.32, edge)) * (0.48 + 0.66 * billow);
		float envelope = smoothstep(0.0, 0.23, age) * (1.0 - smoothstep(0.32, 1.0, age));
		transparency *= 1.0 - smoke_color.a * density * envelope;
	}
	COLOR = vec4(smoke_color.rgb, 1.0 - transparency);
}
