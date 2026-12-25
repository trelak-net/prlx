// SPDX-License-Identifier: MIT
shader_type spatial;

uniform vec3 paint : source_color;
uniform float metal;
uniform float glow;
instance uniform vec4 boundary;

varying float distance_to_plane;
void vertex() {
    distance_to_plane = dot(MODEL_MATRIX * vec4(VERTEX, 1.0), boundary);
}

void fragment() {
    if (distance_to_plane < 0.0) discard;
    ALBEDO = paint;
    METALLIC = metal;
    ROUGHNESS = 0.56;
    EMISSION = paint * glow;
}
