#ifndef CH_VEHICLE_WATER
#define CH_VEHICLE_WATER
#include "IslandNoise.hlsl"
TEXTURE2D(_VehicleWaterMap);
float4 _VehicleWaterPatch; // centre XZ, inverse width (zero while dormant), texel UV
float4 _VehicleWaterGains;

float2 WaterOffset(float2 world)
{
    return (world-_VehicleWaterPatch.xy)*_VehicleWaterPatch.z;
}

float SurfaceHeight(float4 field)
{
    return field.r-field.g+field.a*.32;
}

float WaterDisplacement(float2 world)
{
    float2 p=WaterOffset(world);
    float edge=length(p);
    float displacement=0;
    [branch] if (_VehicleWaterPatch.z>0 && edge<.5)
    {
        float2 h=SAMPLE_TEXTURE2D_LOD(_VehicleWaterMap,sampler_LinearClamp,p+.5,0).rg;
        displacement=(h.x-h.y)*_VehicleWaterGains.x*(1-smoothstep(.40,.5,edge));
    }
    return displacement;
}

// Cubic B-spline reconstruction from four bilinear taps. Share them
// between the height gradient and foam to smooth out the texel grid.
float4 WaveField(float2 uv, out float2 slope)
{
    float texel=_VehicleWaterPatch.w;
    float2 f=frac(uv/texel-.5);
    float2 a=(1-f)*(1-f)*(1-f)/6, b=f*f*f/6;
    float2 left=a+(4-6*f*f+3*f*f*f)/6;
    float2 lo=uv-(f+a/left)*texel, hi=uv+(1-f+b/(1-left))*texel;
    float4 h00=SAMPLE_TEXTURE2D_LOD(_VehicleWaterMap,sampler_LinearClamp,lo,0);
    float4 h10=SAMPLE_TEXTURE2D_LOD(_VehicleWaterMap,sampler_LinearClamp,float2(hi.x,lo.y),0);
    float4 h01=SAMPLE_TEXTURE2D_LOD(_VehicleWaterMap,sampler_LinearClamp,float2(lo.x,hi.y),0);
    float4 h11=SAMPLE_TEXTURE2D_LOD(_VehicleWaterMap,sampler_LinearClamp,hi,0);
    float4 lower=lerp(h10,h00,left.x), upper=lerp(h11,h01,left.x);
    slope=float2(SurfaceHeight(lerp(h11-h01,h10-h00,left.y)),SurfaceHeight(upper-lower));
    slope*=2*texel/(hi-lo);
    return lerp(upper,lower,left.y);
}

// xy: slope, z: aerated wake, w: reflected light along fine ripple arcs.
float4 SampleWake(float2 p, float2 world, float breakup, float footprint)
{
    float2 drift=float2(-.19,.12)*_Time.y;
    float2 q=float2(.8*world.x+.6*world.y,.8*world.y-.6*world.x);
    float2 curl=float2(IslandNoise(q*1.32+drift),IslandNoise(world*1.57-drift+breakup));
    float2 offset=(curl-.5)*_VehicleWaterGains.w;
    float2 slope;
    float4 field=WaveField(p+.5+offset*(.22*_VehicleWaterPatch.z),slope);
    float2 gradient=slope*(_VehicleWaterGains.x*_VehicleWaterGains.y);
    float2 flow=world+offset*.41+drift;
    float lace=lerp(IslandNoise(flow*4.6+curl),.5,smoothstep(.09,.27,footprint));
    float fine=lerp(IslandNoise(q*10.5+drift*2+lace+curl),.5,smoothstep(.035,.12,footprint));
    // A continuous translucent wash underneath thinner, broken white tips.
    float froth=field.b*lerp(1,.32+.98*lace+.52*fine,_VehicleWaterGains.w);
    float pockets=smoothstep(.24,.43,.63*lace+.37*fine);
    float foam=.16*field.b+.74*smoothstep(.35,.65,froth)*lerp(1,pockets,_VehicleWaterGains.w);
    foam+=.32*smoothstep(.56,.75,fine)*smoothstep(.09,.43,field.b);
    float arc=field.a*(.12+.58*smoothstep(.22,.77,curl.y));
    arc+=.42*smoothstep(.11,.32,field.a)*smoothstep(.28,.76,curl.x);
    return float4(gradient,saturate(foam*_VehicleWaterGains.z),saturate(arc));
}

float4 VehicleWaves(float2 world, float breakup, float footprint)
{
    float2 p=WaterOffset(world);
    float edge=length(p);
    float4 waves=0;
    [branch] if (_VehicleWaterPatch.z>0 && edge<.5)
        waves=SampleWake(p,world,breakup,footprint)*(1-smoothstep(.40,.5,edge));
    return waves;
}
#endif
