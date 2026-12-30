#ifndef ISLAND_MEADOW_INCLUDED
#define ISLAND_MEADOW_INCLUDED

// Free Roam's copy of the painted meadow path in AlpineSurface. On the
// island the logical UVs are simply world XZ. Keep the alpine track's
// materials, shader variants and geometry independent of the island.
float MeadowHash(float2 p)
{
    return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
}

float MeadowNoise(float2 p)
{
    float filter=saturate(max(length(ddx(p)),length(ddy(p)))-.35);
    return lerp(LandscapeWeatherNoise(p),.5,filter);
}

half4 PaintedSample(TEXTURE2D_PARAM(map,samplerMap),float2 uv,float2 dx,float2 dy)
{
    // Three overlapping offsets per triangle, with continuous derivatives
    // for mip selection even when the lattice cell changes.
    float2 skew=float2(uv.x-uv.y*.57735027,uv.y*1.15470054);
    float2 cell=floor(skew), f=frac(skew);
    float2 a=cell, b=cell+float2(1,0), c=cell+float2(0,1);
    float3 weights=float3(1-f.x-f.y,f.x,f.y);
    if(f.x+f.y>1)
    {
        a=cell+1;
        weights=float3(f.x+f.y-1,1-f.y,1-f.x);
    }
    weights*=weights;
    weights/=dot(weights,float3(1,1,1));
    float2 offsetA=float2(MeadowHash(a),MeadowHash(a+47.3));
    float2 offsetB=float2(MeadowHash(b),MeadowHash(b+47.3));
    float2 offsetC=float2(MeadowHash(c),MeadowHash(c+47.3));
    return SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetA,dx,dy)*weights.x
         + SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetB,dx,dy)*weights.y
         + SAMPLE_TEXTURE2D_GRAD(map,samplerMap,uv+offsetC,dx,dy)*weights.z;
}

// Continue the aggregate through the asphalt boundary. Variation is anchored
// in world space, with fine frequencies filtered out at grazing angles.
half3 RoadFringe(float3 ws, float outside, half3 soil, float opening)
{
    float broad=MeadowNoise(ws.xz*.84+33);
    float coarse=MeadowNoise(ws.xz*4.1);
    float fine=MeadowNoise(ws.xz*14.3);
    float crumble=.29*(broad-.5)+.17*(coarse-.5)+.09*(fine-.5);
    float scatter=smoothstep(-.21,.48,outside+crumble);
    scatter*=lerp(smoothstep(.025,.19,opening),1,smoothstep(0,.46,outside));
    half3 worn=half3(.084,.091,.106)*(.73+.33*coarse+.22*fine);
    return lerp(worn,soil,scatter);
}

half3 PaintedMeadow(float3 ws, half coverage, half shade, out float brush)
{
    float2 p=ws.xz;
    float2 uv=p*_TerrainTiling;
    float2 dx=ddx(uv),dy=ddy(uv);
    half4 turf=PaintedSample(TEXTURE2D_ARGS(_MeadowMap,sampler_MeadowMap),uv,dx,dy);
    half3 mean=SAMPLE_TEXTURE2D_LOD(_MeadowMap,sampler_MeadowMap,float2(.5,.5),10).rgb;
    half3 grass=lerp(turf.rgb,mean,smoothstep(40,180,distance(ws,_WorldSpaceCameraPos))*.65);
    float2 warp=float2(MeadowNoise(p*.009+13),MeadowNoise(p*.009+71))-.5;
    float broad=MeadowNoise(p*.014+warp*1.7);
    float patches=MeadowNoise(p*.043+warp*2.3+29);
    grass*=1+(broad-.5)*.28+(patches-.5)*.14;
    [branch] if(coverage<1)
    {
        half3 dirt=PaintedSample(TEXTURE2D_ARGS(_DirtMap,sampler_DirtMap),
            uv*1.37+17.3,dx*1.37,dy*1.37).rgb;
        half blend=saturate(coverage+(turf.a-.5)*3*coverage*(1-coverage));
        grass=lerp(dirt,grass,smoothstep(.02,.98,blend));
    }

    float2 hillside=p+float2(.27,.63)*ws.y;
    brush=MeadowNoise(hillside*.12+17);
    float grove=MeadowNoise(hillside*.025+brush*.31);
    float warmth=smoothstep(.31,.65,grove*.78+brush*.22);
    half3 clearings=lerp(half3(.38,.61,.73),half3(.85,.94,.86),warmth);
    clearings*=lerp(half3(1,1,1),half3(.4,.64,.86),smoothstep(.02,.35,shade));
    grass*=lerp(half3(1,1,1),clearings,smoothstep(.12,.92,coverage));
    grass*=lerp(half3(.63,.62,.65),half3(1,1,1),smoothstep(.02,.88,coverage));
    return grass*(1-saturate(shade));
}

half3 MeadowSunlight(float3 ws)
{
    float2 p=ws.xz+float2(-1.6,.48)*_Time.y;
    half cloud=LandscapeCloudLight(ws,_Time.y);
    half gap=LandscapeWeatherNoise(p*.056+47)*.72+LandscapeWeatherNoise(p*.14)*.28;
    half sunlight=smoothstep(.32,.62,gap+(cloud-.86)*.72);
    return lerp(half3(.48,.62,.82),half3(.98,.99,1),sunlight);
}
#endif
