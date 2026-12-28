// SPDX-License-Identifier: MIT
shader_type sky;
uniform sampler2D planet_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D satellite_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D planet_slopes : filter_linear_mipmap, repeat_enable;
uniform sampler2D satellite_slopes : filter_linear_mipmap, repeat_enable;
uniform bool planet_relief = false;
uniform bool satellite_relief = false;
uniform bool planet_mapped = false;
uniform bool satellite_mapped = false;
uniform mat3 planet_local;
uniform mat3 satellite_local;
uniform vec3 planet_light;
uniform vec3 satellite_light;
uniform float pixel_angle;
uniform vec4 planet;
uniform vec4 satellite;
uniform int extra_count = 0;
uniform vec4 other_discs[6];
uniform bool planet_air = true;
uniform bool satellite_air = false;
uniform bool planet_in_front = false;
uniform vec3 tint;
uniform vec3 moon_tint;
uniform vec3 solar;
uniform float sun_radius;
uniform float visible;
uniform bool camera_glare = false;
uniform float exposure;
uniform vec3 north;
uniform vec3 center;

float hash(vec3 p) {
    p=fract(p*0.1031);
    p+=dot(p,p.yzx+33.33);
    return fract((p.x+p.y)*p.z);
}

float dust(vec3 p) {
    vec3 i=floor(p);
    vec3 u=fract(p);
    u=u*u*(3.0-2.0*u);
    vec3 x=vec3(1,0,0), y=vec3(0,1,0), z=vec3(0,0,1);
    return mix(
        mix(mix(hash(i),hash(i+x),u.x),mix(hash(i+y),hash(i+x+y),u.x),u.y),
        mix(mix(hash(i+z),hash(i+x+z),u.x),mix(hash(i+y+z),hash(i+x+y+z),u.x),u.y),u.z);
}

float clouds(vec3 p) {
    float a=0.0, w=0.5;
    for (int i=0;i<5;i++) {
        a+=dust(p)*w;
        p=p.zxy*2.08+7.13;
        w*=0.58;
    }
    return a;
}

// The signed margin is twice the difference between the ray and limb cosines.
// Measure it with chords to retain the shape of small discs in the telescope.
float margin(vec3 ray,vec4 body) {
    vec3 offset=ray-body.xyz;
    return body.w-dot(offset,offset);
}

vec3 disc(vec3 ray,vec4 body,float edge,vec3 albedo,bool air,
          bool mapped,sampler2D atlas,bool relief,sampler2D slopes,mat3 local_frame,vec3 light_dir) {
    // Factor the ray-sphere discriminant before subtracting near-equal cosines.
    float offset=0.5*(body.w-edge);
    float h=sqrt(max(0.0,edge*(1.0-0.25*body.w-0.5*offset)));
    vec3 n=normalize((ray-body.xyz)-ray*(offset+h));
    float shade=max(0.0,dot(n,mapped ? light_dir : solar));
    float limb=edge/body.w;
    vec3 base;
    if (mapped) {
        vec3 p=local_frame*n;
        float latitude=asin(clamp(p.z,-1.0,1.0));
        float lon=dot(p.xy,p.xy)>1e-14 ? atan(-p.x,p.y) : 0.0;
        vec2 uv=vec2(0.5+lon/TAU,0.5-latitude/PI);
        // Explicit footprint avoids a derivative spike at the longitude wrap.
        float width=float(textureSize(atlas,0).x);
        float footprint=pixel_angle*width/(TAU*sqrt(max(edge,1e-20)));
        float level=max(0.0,log2(max(footprint,0.001)));
        float pad=min(0.5,exp2(level)/width);
        uv.y=clamp(uv.y,pad,1.0-pad);
        base=textureLod(atlas,uv,level).rgb;
        if (relief) {
            float lod=max(0.0,log2(max(footprint*720.0/width,0.001)));
            float rim=min(0.5,exp2(lod)/720.0);
            uv.y=clamp(uv.y,rim,1.0-rim);
            vec2 grade=(textureLod(slopes,uv,lod).rg*255.0-128.0)/512.0;
            vec3 east=vec3(-cos(lon),-sin(lon),0.0);
            vec3 south=cross(east,p);
            vec3 surface=normalize(p-grade.x*east-grade.y*south);
            shade=max(0.0,dot(surface,local_frame*light_dir))*smoothstep(-0.02,0.01,dot(n,light_dir));
        }
    } else {
        float texture_value=clouds(n*12.0);
        base=albedo*(0.43+texture_value)+smoothstep(0.67,1.03,texture_value)*vec3(0.38,0.42,0.46);
    }
    return base*(0.013+shade*0.75)+(air ? albedo*exp(-limb*110.0)*(0.08+shade) : vec3(0.0));
}

void sky() {
    vec3 r=normalize(EYEDIR);
    vec3 c=vec3(0.0006,0.0013,0.0038);
    if (!AT_CUBEMAP_PASS) {
        float e=margin(r,planet);
        float m=margin(r,satellite);
        float a=length(r-solar);
        if(m>0.0 && !(planet_in_front && e>0.0)) {
            c=disc(r,satellite,m,moon_tint,satellite_air,satellite_mapped,satellite_map,satellite_relief,satellite_slopes,satellite_local,satellite_light);
        } else if (e>0.0) {
            c=disc(r,planet,e,tint,planet_air,planet_mapped,planet_map,planet_relief,planet_slopes,planet_local,planet_light);
        } else {
            float lat=dot(north,r);
            float core=pow(max(0.0,dot(r,center)),4.0);
            float haze=clouds(10.0*r);
            float lane=lat+0.095*(haze-0.6);
            float glow=exp(-abs(lat)*8.0)*(0.23+core)*haze*haze;
            float extinction=1.0-0.9*exp(-abs(lane)*55.0)*smoothstep(0.26,0.7,clouds(r*40.0));
            c+=exposure*glow*extinction*mix(vec3(0.11,0.16,0.30),vec3(0.8,0.51,0.29),core);
            if(sun_radius>0.0 && visible>0.0) {
                float chord=2.0*sin(0.5*sun_radius);
                c+=vec3(12.0,9.0,5.0)*(1.0-smoothstep(0.98,1.01,a/chord));
                if(!camera_glare) c+=visible*vec3(1.0,0.6,0.26)*(0.1*exp(-a*12.0)+1.4*exp(-a/(sun_radius*1.7)));
            }
            if (planet_air && planet.w>0.0) c+=tint*0.3*exp(130.0*e/planet.w);
            if (satellite_air && satellite.w>0.0) c+=moon_tint*0.3*exp(130.0*m/satellite.w);
            for (int i=0;i<extra_count;i++) {
                float edge=margin(r,other_discs[i]);
                if (edge>0.0) {
                    c=disc(r,other_discs[i],edge,vec3(0.58,0.54,0.5),false,false,planet_map,planet_relief,planet_slopes,planet_local,solar);
                    break;
                }
            }
        }
        if ((e>0.0 || m>0.0) && exposure>1.0) c*=sqrt(exposure);
    }
    COLOR=c*min(1.0,exposure);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    COLOR=pow(max(COLOR,vec3(0.0)),vec3(1.0/2.2));
#endif
}
