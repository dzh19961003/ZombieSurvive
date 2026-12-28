shader_type canvas_item;
render_mode unshaded;

// Coordinates are in the 481 px wide metric card, with an extra 24 px for the glow.
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
uniform float sprite_aspect = 1.0436893;
uniform float height_px = 116.0;
uniform float phase = 0.0;
uniform float beat = 0.0;
uniform float fill_ratio = 0.8;
varying vec2 pos;
varying vec4 tint;

void vertex() {
    pos = VERTEX - vec2(24.0);
    tint = COLOR;
}

float rounded_box(vec2 p, vec2 half_size, float r) {
    vec2 d = abs(p) - half_size + r;
    return min(max(d.x, d.y), 0.0) + length(max(d, vec2(0.0))) - r;
}

vec3 silhouette(vec3 base, vec2 origin, float width, float opacity) {
    vec2 uv = (pos - origin) / vec2(width, width * sprite_aspect);
    if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) {
        return base;
    }
    vec4 art = texture(sprite, uv);
    // Use the original sprite's amber eyes as the only lit pixels.
    float eyes = smoothstep(0.22, 0.45, art.r - art.b);
    vec3 shade = mix(vec3(0.098, 0.059, 0.102), vec3(1.0, 0.67, 0.41) + beat * vec3(0.0, 0.24, 0.29), eyes);
    return mix(base, shade, art.a * opacity);
}

void fragment() {
    vec2 half_size = vec2(240.5, height_px * 0.5);
    float edge = rounded_box(pos - half_size, half_size, 14.0);
    vec3 rim = mix(vec3(0.96, 0.30, 0.28), vec3(1.0, 0.64, 0.49), beat);
    vec4 result = vec4(1.0, 0.18, 0.14, (0.27 + beat * 0.53) * exp(-max(edge, 0.0) / (5.0 + beat * 4.0)));
    if (edge < 1.0) {
        float breathe = 0.5 - 0.5 * cos(phase * TAU);
        float hot = 1.0 - smoothstep(0.0, 226.0, abs(pos.x - 263.0));
        vec3 bg = mix(vec3(0.20, 0.085, 0.13), vec3(0.64, 0.195, 0.21), hot);
        bg += vec3(1.0, 0.36, 0.2) * (0.055 * breathe + 0.12 * beat);
        bg = silhouette(bg, vec2(174.0, 12.0), 78.0, 0.36);
        bg = silhouette(bg, vec2(281.0, 8.0), 79.0, 0.44);
        bg = silhouette(bg, vec2(213.0, -2.0 - 2.0 * breathe), 119.0, 1.0);
        bg = mix(bg, vec3(0.15, 0.055, 0.10), smoothstep(30.0, height_px, pos.y));

        vec2 bar = pos - vec2(19.0, height_px - 31.0);
        float track = rounded_box(bar - vec2(221.5, 0.0), vec2(224.5, 11.0), 11.0);
        if (track < 0.5) {
            bg = mix(vec3(0.09, 0.043, 0.078), vec3(0.67, 0.25, 0.28), smoothstep(-1.5, -0.5, track));
            float w = 443.0 * fill_ratio;
            float dist = rounded_box(bar - vec2(w * 0.5, 0.0), vec2(w * 0.5, 8.0), 8.0);
            vec3 fill = mix(vec3(0.90, 0.21, 0.24), vec3(1.0, 0.48, 0.37), bar.x / 443.0);
            float sweep = bar.x - phase * 540.0 + 16.0;
            fill += vec3(0.18, 0.28, 0.22) * smoothstep(-64.0, 0.0, sweep) * (1.0 - smoothstep(0.0, 16.0, sweep));
            if (bar.y < -6.0) fill = mix(fill, vec3(1.0, 0.83, 0.71), 0.55);
            bg = mix(bg, fill, 1.0 - smoothstep(-0.5, 0.5, dist));
            if (abs(bar.y) < 7.5 && (abs(bar.x - 133.0) < 1.0 || abs(bar.x - 266.0) < 1.0)) bg *= 0.52;
        }
        result = mix(vec4(mix(bg, rim, smoothstep(-3.5, -2.5, edge)), 1.0), result, smoothstep(-0.5, 0.5, edge));
    }
    COLOR = result * tint;
}
