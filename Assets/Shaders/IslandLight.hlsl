#ifndef CH_ISLAND_LIGHT
#define CH_ISLAND_LIGHT
#include "LandscapeWeather.hlsl"
#include "IslandNoise.hlsl"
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
    half3 sky=lerp(half3(.147,.214,.343),half3(.301,.412,.608),up);
    return sky*(1-.68*indirect.a)+indirect.rgb*(1.08-.81*up+.57*indirect.a);
}

// The surface, shoulder and blades share the same moving cloud shadows.
half3 MeadowSunlight(float3 ws)
{
    float2 p=ws.xz+float2(-1.6,.48)*_Time.y;
    half cloud=LandscapeCloudLight(ws,_Time.y);
    half gap=IslandNoise(p*.056+47)*.72+IslandNoise(p*.14)*.28;
    half sunlight=smoothstep(.32,.62,gap+(cloud-.86)*.72);
    return lerp(half3(.48,.62,.82),half3(.98,.99,1),sunlight);
}

half MeadowKey(half key)
{
    half band=.24+.36*smoothstep(.23,.28,key)+.40*smoothstep(.62,.68,key);
    return lerp(key,band,.58)*.90;
}

// A thin, backlit blade or leaf scatters more light towards the viewer.
// Density and shadowing are applied separately for each plant type.
half LeafTransmission(half facing,half3 sunDir,half3 view)
{
    half forward=Pow4(saturate(dot(-sunDir,view)));
    return saturate(.29-.71*facing)*(.16+.84*forward);
}
#endif
