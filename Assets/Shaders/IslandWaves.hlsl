#ifndef CH_ISLAND_WAVES
#define CH_ISLAND_WAVES

half3 IslandShallow(float lake) { return lerp(half3(.009,.51,.47),half3(.032,.33,.235),lake); }
half3 IslandDeep(float lake) { return lerp(half3(.003,.061,.154),half3(.007,.091,.116),lake); }

// Use the same wave phases for the drawn surface and the light on the bed.
// Shelf = depth at rest, distance offshore and the outward bank gradient.
float IslandWaveHeight(float2 p,float4 shelf,float exposure,float lake,float t,
    out float4 wave,out float elevation)
{
    float bank=shelf.y;
    float strength=exposure*(1-.78*lake)*(1-smoothstep(105,174,bank))*
        (1-smoothstep(719,768,max(abs(p.x),abs(p.y))));
    const float2 k0=float2(.142,-.087),k1=float2(.199,-.044),k2=float2(-.113,-.292);
    float3 phase=float3(dot(p,k0),dot(p,k1),dot(p,k2))-t*float3(1.28,1.417,1.751);
    float3 tilt=cos(phase);
    float shore=1-smoothstep(4,34,bank);
    float surge=.202*sin(.213*t)+.092*sin(.349*t+1.3);
    float amplitude=strength*(1-.79*shore);
    elevation=amplitude*dot(sin(phase),float3(.37,.21,.155));
    wave.xy=amplitude*(k0*.37*tilt.x+k1*.21*tilt.y+k2*.155*tilt.z);
    wave.zw=0;
    [branch] if(shore>0 && strength>0)
    {
        float depth=smoothstep(0,1.2,shelf.x);
        float bendPhase=dot(p,float2(.047,-.031))+.162*t;
        float bend=1.6*sin(bendPhase);
        float2 bendSlope=1.6*cos(bendPhase)*float2(.047,-.031);
        float set=.68+.32*sin(.314*t+dot(p,float2(.063,.041))+bend*.58);
        float a=bank*.342+1.13*t+bend+dot(p,float2(-.038,.059))+.67*depth;
        float b=bank*.566+1.58*t+dot(p,float2(.107,.023))-.58*bend;
        float sa=sin(a),sb=sin(b);
        float breaker=strength*shore*(.24+.76*smoothstep(-5,5,bank));
        float primary=sa+.21*(sa*sa-.5);
        elevation+=breaker*(.435*set*primary+.144*sb);
        wave.xy+=breaker*((.342*shelf.zw+float2(-.038,.059)+bendSlope)*.435*set*cos(a)*(1+.42*sa)
            +(.566*shelf.zw+float2(.107,.023)-.58*bendSlope)*.144*cos(b));
        wave.z=sa*set+.38*sb;
        wave.w=shore*strength;
    }
    return surge*(1-.91*lake)+elevation;
}
#endif
