shader_type canvas_item;

uniform vec3 hue : source_color;
uniform int tint_mode;
uniform bool search_card;
uniform vec2 card_origin;
uniform float dissolve : hint_range(0.0, 1.0) = 0.0;
varying vec2 canvas_position;

float hash_cell(vec2 cell) {
    return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

float noise_field(vec2 point) {
    vec2 cell = floor(point);
    vec2 blend = fract(point);
    blend = blend * blend * (3.0 - 2.0 * blend);
    return mix(
        mix(hash_cell(cell), hash_cell(cell + vec2(1.0, 0.0)), blend.x),
        mix(hash_cell(cell + vec2(0.0, 1.0)), hash_cell(cell + vec2(1.0)), blend.x),
        blend.y
    );
}

void vertex() {
    canvas_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
    vec3 base = COLOR.rgb;
    if (tint_mode == 1) {
        COLOR.rgb = search_card ? hue * base.b + vec3(0.18 * base.r)
            : vec3(0.7 * base.r, 0.23 * base.g, 0.0) + hue * base.b;
    } else if (tint_mode == 2) {
        COLOR.rgb = hue * base.r + vec3(0.4 * base.b - 0.04);
    }

    if (dissolve >= 1.0) {
        COLOR.a = 0.0;
    } else if (dissolve > 0.0) {
        vec2 point = canvas_position - card_origin;
        float grain = noise_field(point / 38.0) * 0.30
            + noise_field(point / 11.0) * 0.16 + hash_cell(floor(point / 3.0)) * 0.08;
        float field = (point.y / 696.0 + point.x / 500.0 * 0.23) * 0.37 + grain;
        float distance_to_edge = field - mix(-0.10, 1.09, dissolve);
        COLOR.a *= smoothstep(0.0, 0.02, distance_to_edge);
        float edge = 1.0 - smoothstep(0.02, 0.07, distance_to_edge);
        COLOR.rgb = mix(COLOR.rgb, vec3(0.91, 0.68, 0.41), edge * 0.65);
    }
}
