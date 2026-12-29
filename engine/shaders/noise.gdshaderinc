uint mixBits(uint x) {
    x=x^(x>>16u); x*=0x7feb352du;
    x=x^(x>>15u); x*=0x846ca68bu;
    return x^(x>>16u);
}
float hash31(vec3 p){
    uvec3 a=uvec3(ivec3(floor(p)));
    return float(mixBits((a.x*73856093u)^(a.y*19349663u)^(a.z*83492791u)))/4294967296.0;
}
vec3 hash33(vec3 p){
    return vec3(hash31(p+19.),hash31(p-112.),hash31(p+502.));
}
float noise3(vec3 p){
    vec3 i=floor(p);vec3 f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(mix(hash31(i),hash31(i+vec3(1,0,0)),f.x),
                   mix(hash31(i+vec3(0,1,0)),hash31(i+vec3(1,1,0)),f.x),f.y),
               mix(mix(hash31(i+vec3(0,0,1)),hash31(i+vec3(1,0,1)),f.x),
                   mix(hash31(i+vec3(0,1,1)),hash31(i+vec3(1,1,1)),f.x),f.y),f.z);
}
vec3 rotate_octave(vec3 p){
    return mat3(vec3(0,.8,.6),vec3(-.8,.36,-.48),vec3(-.6,-.48,.64))*p;
}
float fbm(vec3 p,int n){
    float a=.5;float v=0.;
    for(int i=0;i<n;i++){v+=noise3(p)*a;p=rotate_octave(p)*2.031+17.53;a*=.508;}
    return v;
}
