// SPDX-License-Identifier: MIT
shader_type spatial;

void fragment() {
    vec2 grid = UV * vec2(6.0, 14.0);
    vec2 cell = fract(grid);
    vec2 seam = min(cell, 1.0 - cell);
    float line = 1.0 - smoothstep(0.0, 0.04, min(seam.x, seam.y));
    float tint = fract(dot(floor(grid), vec2(0.217, 0.439)));
    ALBEDO = mix(vec3(0.012, 0.041, 0.16) * (0.65 + tint * 0.65), vec3(0.18, 0.29, 0.46), line);
    METALLIC = 0.34;
    ROUGHNESS = 0.47;
}
