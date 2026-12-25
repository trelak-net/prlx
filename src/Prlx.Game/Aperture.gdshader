// SPDX-License-Identifier: MIT
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

uniform sampler2D far_image : source_color, filter_linear, repeat_disable;

void fragment() {
    float r = length(UV - 0.5) * 2.0;
    if (r > 1.0) discard;
    vec3 other = texture(far_image, SCREEN_UV).rgb;
    ALBEDO = other + vec3(0.12, 0.95, 1.0) * pow(r, 80.0);
}
