shader_type canvas_item;
render_mode unshaded;

uniform float elapsed = 0.0;

float hash(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

void fragment() {
    // 两次边缘脉冲，中心保持清晰。随遇敌补间计时，每次打开都从头播放。
    float hit = 1.0 - smoothstep(0.0, 0.21, abs(elapsed - 0.27));
    float pulse = hit + 0.58 * (1.0 - smoothstep(0.0, 0.24, abs(elapsed - 0.95)));
    vec2 p = UV * 2.0 - 1.0;
    vec2 edges = pow(abs(p), vec2(5.0, 6.0));
    float rim = edges.x + edges.y;
    float grain = hash(floor(UV * vec2(720.0, 1280.0)));
    float dust = hash(floor(UV * vec2(235.0, 418.0)));
    float strength = smoothstep(0.32 - pulse * 0.16, 1.85, rim + 0.35 * (grain + dust - 1.0));
    vec3 color = mix(vec3(0.25, 0.005, 0.015), vec3(0.95, 0.075, 0.035), grain * dust + pulse * 0.23);
    float opacity = strength * (0.77 + 0.23 * pulse);

    // 从画面两侧向肩部汇聚的楔形速度线，避开脸和文字。
    float side = abs(p.x);
    if (side > 0.50 && UV.y < 0.69) {
        float slope = (UV.y - 0.36) / side;
        float index = floor(slope * 39.0);
        float seed = hash(vec2(index, sign(p.x)));
        float start = 0.65 + seed * 0.42 - 0.13 * pulse;
        float taper = max(0.0, side - start);
        float distance_to_ray = abs(fract(slope * 39.0) - 0.5);
        float ray = (1.0 - smoothstep(taper, taper + 0.023, distance_to_ray)) * smoothstep(0.0, 0.035, taper);
        bool bright = hash(vec2(index + 17.0, sign(p.x))) > 0.84;
        vec3 ink = bright ? vec3(1.0, 0.84, 0.60) : vec3(0.77, 0.055, 0.025);
        float alpha = ray * (bright ? 0.87 : 0.57) * (0.72 + 0.28 * grain);
        color = mix(color, ink, alpha / max(0.001, alpha + opacity * (1.0 - alpha)));
        opacity = alpha + opacity * (1.0 - alpha);
    }
    COLOR = vec4(color, opacity);
}
