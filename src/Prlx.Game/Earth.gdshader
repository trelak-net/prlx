// SPDX-License-Identifier: MIT
shader_type sky;
uniform vec3 earth_axis;
uniform float horizon;
uniform mat3 inertial;
uniform bool transfer = false;
uniform vec3 moon_axis;
uniform float moon_horizon;
uniform float distance_ratio;
uniform mat3 moon_fixed;
uniform mat3 earth_fixed;
uniform vec3 sun_direction;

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

// Generated relief in body coordinates. The orbital view uses no terrain tiles.
float bowls(vec2 p, vec2 light) {
    vec2 cell = floor(p);
    vec2 q = fract(p) - 0.5;
    q -= 0.26 * (vec2(hash(cell), hash(cell + 1.7)) - 0.5);
    float radius = 0.04 + 0.27 * pow(hash(cell - 3.2), 1.5);
    float d = length(q) / radius;
    float rim = 1.0 - smoothstep(0.0, 0.17, abs(d - 1.0));
    float inner = 1.0 - smoothstep(0.55, 1.0, d);
    float slope = dot(q / radius, light);
    float relief = (0.25 - slope * 0.42) * rim - (0.15 + slope) * inner;
    return relief * smoothstep(0.25, 0.7, hash(cell + 73.1));
}

vec3 lunar_surface(vec3 normal) {
    vec3 n = moon_fixed * normal;
    vec3 sun = moon_fixed * sun_direction;
    vec2 p = vec2(atan(n.y, n.x), asin(clamp(n.z, -1.0, 1.0)));
    vec3 east = vec3(-sin(p.x), cos(p.x), 0.0);
    vec2 light = vec2(dot(east, sun), dot(cross(n, east), sun));
    float plains = smoothstep(0.25, 0.62, clouds(p * 3.0) + 0.22 * clouds(p * 8.0));
    float highlands = clouds(p * 42.0);
    float albedo = 0.24 + 0.36 * plains + 0.28 * highlands;
    p += vec2(noise(p * 4.0), noise(p * 5.0)) * 0.022;
    float relief = bowls(p * 12.0, light) + 0.7 * bowls(p * 52.0, light) + 0.44 * bowls(p * 170.0, light);
    float day = max(dot(normal, sun_direction), 0.0);
    float lum = max(0.1, albedo + relief) * (0.028 + sqrt(day));
    return vec3(1.0, 0.97, 0.92) * lum;
}

void sky() {
    vec3 ray = normalize(EYEDIR);
    float c = dot(ray, earth_axis);
    float edge = c - horizon;
    vec3 color = vec3(0.0007, 0.0016, 0.004);
    float limb = transfer ? edge / max(1.0 - horizon*horizon, 0.000001) : edge;
    float m = dot(ray, moon_axis);
    bool lunar = transfer && m > moon_horizon;
    float earth_depth = c - sqrt(max(c*c - horizon*horizon, 0.0));
    float moon_depth = m - sqrt(max(m*m - moon_horizon*moon_horizon, 0.0));
    bool foreground = lunar && (edge <= 0.0 ||
        moon_depth * distance_ratio < earth_depth);
    if (!AT_CUBEMAP_PASS && foreground) {
        color = lunar_surface(normalize(inertial * (ray * moon_depth - moon_axis)));
    } else if (!AT_CUBEMAP_PASS && edge > 0.0) {
        vec3 n = normalize(inertial * (ray * earth_depth - earth_axis));
        vec2 uv = vec2(atan(n.z, n.x), asin(n.y));
        if (transfer) {
            vec3 fixed_n = earth_fixed * n;
            uv = vec2(atan(fixed_n.y, fixed_n.x), asin(clamp(fixed_n.z, -1.0, 1.0)));
        }
        vec2 p = uv * vec2(36.0, 52.0);
        if (transfer) {
            p = uv * vec2(7.5, 23.0);
            p += vec2(noise(p * 0.31), noise(p * 0.19)) * 3.0;
        }
        float cloud = clouds(p + vec2(noise(p * 0.25), noise(p * 0.42)) * 1.9);
        float day = smoothstep(-0.18, 0.65, dot(n, transfer ? sun_direction : normalize(vec3(0.75, 0.2, -0.4))));
        if (transfer) cloud *= 0.45 + 0.7 * clouds(uv * 4.0);
        color = mix(vec3(0.012, 0.072, 0.24), vec3(0.79, 0.87, 0.99), cloud * cloud);
        color = mix(color, vec3(0.12, 0.43, 0.98), exp(-limb * 16.0)) * (0.03 + day);
    }
    if (!foreground) {
        color += vec3(0.06, 0.32, 1.0) * exp(-abs(limb) * 70.0);
        color += vec3(0.72, 1.5, 2.4) * exp(-abs(limb - 0.0015) * 350.0);
    }
    COLOR = color;
}
