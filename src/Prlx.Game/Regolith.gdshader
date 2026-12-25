// SPDX-License-Identifier: MIT
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

uniform sampler2D moon : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D dust : filter_linear_mipmap, repeat_enable;
varying vec3 ground;

void vertex() {
    ground = VERTEX;
}

void fragment() {
    float distance_m = length(VERTEX);
    vec3 albedo = texture(moon, UV).rgb;
    // Sample the generated grain in ground coordinates. Mipmaps filter distant detail.
    vec2 p = ground.xz;
    float grain = texture(dust, p / 43.0).r + texture(dust, p / 371.0).r
                + texture(dust, p / 3511.0).r + texture(dust, p / 30211.0).r;
    float shade = 0.23 + 0.054 * (grain - 2.0);
    ALBEDO = mix(shade * vec3(1.0, 0.97, 0.94), albedo, smoothstep(10000.0, 260000.0, distance_m));
    ROUGHNESS = 1.0;
}
