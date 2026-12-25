// SPDX-License-Identifier: MIT
shader_type sky;
uniform vec3 earth_axis;
uniform float horizon;
uniform mat3 inertial;

float hash(vec2 p) {
    vec3 a = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    a += dot(a, a.yzx + 33.33);
    return fract((a.x + a.y) * a.z);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
               mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

float clouds(vec2 p) {
    float cover = 0.0;
    float weight = 0.52;
    for (int i = 0; i < 7; i++) {
        cover += weight * noise(p);
        p = mat2(vec2(1.7, 1.2), vec2(-1.2, 1.7)) * p;
        weight *= 0.5;
    }
    return smoothstep(0.39, 0.79, cover);
}

void sky() {
    vec3 ray = normalize(EYEDIR);
    float c = dot(ray, earth_axis);
    float edge = c - horizon;
    vec3 color = vec3(0.0007, 0.0016, 0.004);
    if (!AT_CUBEMAP_PASS && edge > 0.0) {
        float depth = c - sqrt(max(c*c - horizon*horizon, 0.0));
        vec3 n = normalize(inertial * (ray * depth - earth_axis));
        vec2 uv = vec2(atan(n.z, n.x), asin(n.y));
        vec2 p = uv * vec2(36.0, 52.0);
        float cloud = clouds(p + vec2(noise(p * 0.25), noise(p * 0.42)) * 1.9);
        float day = smoothstep(-0.18, 0.65, dot(n, normalize(vec3(0.75, 0.2, -0.4))));
        color = mix(vec3(0.012, 0.072, 0.24), vec3(0.79, 0.87, 0.99), cloud * cloud);
        color = mix(color, vec3(0.12, 0.43, 0.98), exp(-edge * 16.0)) * (0.03 + day);
    }
    color += vec3(0.06, 0.32, 1.0) * exp(-abs(edge) * 70.0);
    color += vec3(0.72, 1.5, 2.4) * exp(-abs(edge - 0.0015) * 350.0);
    COLOR = color;
}
