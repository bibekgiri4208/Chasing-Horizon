#ifndef CH_ISLAND_LIGHT
#define CH_ISLAND_LIGHT
TEXTURE2D(_GroundLight); SAMPLER(sampler_GroundLight);

// RGB is the hemispherical gather of nearby diffuse reflectance. Alpha
// includes both blocked sky and the footprints of vegetation and buildings.
half4 GroundLight(float3 ws,half3 n,Light sun)
{
    float2 uv=(ws.xz+n.xz*1.25)*_LightScale+.5;
    half4 indirect=SAMPLE_TEXTURE2D_LOD(_GroundLight,sampler_GroundLight,uv,0);
    indirect.rgb*=sun.color*(.42*saturate(sun.direction.y)*(1-.68*indirect.a));
    return indirect;
}

half3 IslandFill(half3 n,half4 indirect)
{
    half up=saturate(n.y);
    half3 sky=lerp(half3(.155,.219,.323),half3(.322,.416,.561),up);
    return sky*(1-.68*indirect.a)+indirect.rgb*(1.08-.81*up+.57*indirect.a);
}
#endif
