#ifndef CHASING_HORIZON_LANDSCAPE_WEATHER_INCLUDED
#define CHASING_HORIZON_LANDSCAPE_WEATHER_INCLUDED

// Broad, world-anchored weather, shared by the 3D hills and distant art.
// Never animate the UVs of the mountains or use per-frame random dithering.
float LandscapeWeatherNoise(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float4 h = frac(sin(float4(dot(cell, float2(127.1, 311.7)),
        dot(cell + float2(1, 0), float2(127.1, 311.7)),
        dot(cell + float2(0, 1), float2(127.1, 311.7)),
        dot(cell + 1, float2(127.1, 311.7)))) * 43758.5453);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}

float LandscapeCloudLight(float3 positionWS, float time)
{
    float2 drift = float2(-1.6, .48) * time;
    float broad = LandscapeWeatherNoise((positionWS.xz + drift) * .0021 + 31);
    float soft = LandscapeWeatherNoise((positionWS.xz + drift) * .0043 + 73);
    return lerp(.77, 1, smoothstep(.27, .72, broad * .78 + soft * .22));
}

// Analytic integral of exp(-max(height, 0) / scaleHeight), including
// horizontal rays and rays crossing the mist floor. Units are world metres.
float LandscapeHeightIntegral(float y, float dy, float length, float scaleHeight)
{
    scaleHeight = max(1, scaleHeight);
    if (abs(dy) < .0001) return length * exp(-max(y, 0) / scaleHeight);
    float endY = y + dy * length;
    if (y < 0 && endY < 0) return length;
    float below = (y < 0 || endY < 0) ? -min(y, endY) / abs(dy) : 0;
    return max(0, below + scaleHeight *
        (exp(-max(y, 0) / scaleHeight) - exp(-max(endY, 0) / scaleHeight)) / dy);
}

#endif
