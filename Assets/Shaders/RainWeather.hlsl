#ifndef CHASING_HORIZON_RAIN_WEATHER_INCLUDED
#define CHASING_HORIZON_RAIN_WEATHER_INCLUDED

// Driven by WeatherManager, never stored on a material or property block.
half4 _CHWeather;     // overcast, falling rain, retained water, pool coverage
float4 _CHRainField;  // logical XZ origin and wind velocity
half4 _CHWetDetail;   // road reflections, beads, vegetation

half3 WetVegetation(half3 color, half3 normal, float3 ws)
{
    half amount = _CHWeather.z * _CHWetDetail.z;
    [branch] if (amount > 0)
    {
        half3 view = GetWorldSpaceNormalizeViewDir(ws);
        half grazing = 1 - saturate(abs(dot(normal, view)));
        half rim = smoothstep(.63h, .93h, grazing) * saturate(normal.y + .23h);
        half3 wet = color * half3(.59h, .71h, .79h) + half3(.019h, .031h, .036h) * rim;
        color = lerp(color, wet, amount);
    }
    return color;
}

// Small, stable cell seeds for pools, impact rings and individual water beads.
float3 RainSeed(float2 cell)
{
    float3 h = frac(cell.xyx * float3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.xxy + h.yzz) * h.zyx);
}

#endif
