// SPDX-License-Identifier: MIT
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

varying float axial;

void vertex() {
    axial = VERTEX.y + 0.5;
}

void fragment() {
    float rim = abs(dot(NORMAL, VIEW));
    float core = smoothstep(0.0, 0.5, rim);
    ALBEDO = mix(vec3(2.5, 3.8, 4.0), vec3(0.07, 0.6, 2.6), smoothstep(0.0, 0.45, axial));
    ALPHA = (0.25 + 0.75 * core) * (1.0 - smoothstep(0.08, 1.0, axial));
}
