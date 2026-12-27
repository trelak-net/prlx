// SPDX-License-Identifier: MIT
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, fog_disabled, shadows_disabled;

uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec2 source_uv;
uniform float angular_radius;
uniform float visible_fraction;

void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
    // Sample the projected solar disc. In reversed depth, only clear sky has zero depth.
    vec2 focal = 0.5 * abs(vec2(PROJECTION_MATRIX[0][0], PROJECTION_MATRIX[1][1]));
    vec2 radius = max(focal * tan(angular_radius), 0.5 / VIEWPORT_SIZE);
    float clear = 0.0;
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            vec2 tap = source_uv + vec2(float(x), float(y)) * radius * 0.62;
            clear += float(textureLod(scene_depth, tap, 0.0).r == 0.0);
        }
    }

    // A lower apparent area reduces the light scattered inside the camera.
    vec2 edge = min(source_uv, 1.0 - source_uv) / focal;
    float entry = smoothstep(0.0, 0.07, min(edge.x, edge.y));
    float incidence = length((source_uv - 0.5) / focal);
    float flux = visible_fraction * (clear / 9.0) * entry / (1.0 + 2.0 * incidence * incidence);
    float gain = min(1.6, angular_radius / 0.00465) * sqrt(flux);
    vec2 offset = (SCREEN_UV - source_uv) / focal;
    float r = length(offset);
    float bloom = 1.5 * exp(-r * 32.0) + 0.75 * exp(-r * 5.2);
    float veil = 0.39 * exp(-r * 1.15);
    float streak = 0.16 * exp(-abs(offset.y) * 145.0 - abs(offset.x) * 3.2);
    ALBEDO = mix(vec3(1.0, 0.90, 0.76), vec3(1.0), exp(-r * 10.0)) * (1.0 + 3.0 * gain * exp(-r * 13.0));
    ALPHA = min(1.0, gain * (bloom + veil + streak));
}
