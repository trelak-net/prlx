// SPDX-License-Identifier: MIT
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add, shadows_disabled;
uniform vec4 planet;
uniform vec4 satellite;
uniform int extra_count = 0;
uniform vec4 other_discs[6];
uniform vec3 beta;
uniform float exposure;
varying float strength;
varying vec3 spectrum;

bool covered(vec3 direction,vec4 body) {
    vec3 offset=direction-body.xyz;
    return dot(offset,offset)<body.w;
}

void vertex() {
    vec3 d=normalize(VERTEX+beta);
    vec3 v=mat3(VIEW_MATRIX)*d;
    float mag=UV2.x;
    float b=clamp((UV2.y+0.2)*0.6,0.0,1.0);
    spectrum=mix(vec3(0.54,0.78,1.0),vec3(1.0,0.49,0.24),b);
    spectrum+=0.36*exp(-abs(b-0.28)*6.0);
    float flux=pow(10.0,-0.4*mag)*exposure;
    strength=0.90*pow(flux*180.0,0.76);
    vec4 clip=PROJECTION_MATRIX*vec4(v*90000.0,1.0);
    clip.z=clip.w*(CLIP_SPACE_FAR+0.0000001);
    float radius=clamp(2.8+1.9*log(1.0+flux*24.0),2.6,13.0);
    clip.xy+=UV*radius*clip.w*2.0/VIEWPORT_SIZE*max(1.0,VIEWPORT_SIZE.y/720.0);
    bool blocked=covered(d,planet) || covered(d,satellite);
    for (int i=0;i<extra_count;i++) {
        if (covered(d,other_discs[i])) blocked=true;
    }
    if (blocked || v.z>=0.0) {
        clip=vec4(3,3,3,1);
    }
    POSITION=clip;
}
void fragment() {
    float r=dot(UV,UV);
    ALBEDO=spectrum*strength*(exp(-r*22.0)+0.028*exp(-r*5.0));
    ALPHA=1.0;
}
