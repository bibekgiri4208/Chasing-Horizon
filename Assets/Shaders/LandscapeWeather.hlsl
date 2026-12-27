#ifndef CHASING_HORIZON_LANDSCAPE_WEATHER_INCLUDED
#define CHASING_HORIZON_LANDSCAPE_WEATHER_INCLUDED

// Broad, world-anchored weather, shared by the 3D hills and distant art.
// Never animate the UVs of the mountains or use per-frame random dithering.
float LandscapeWeatherNoise(float2 p)
{
    float2 cell = floor(p);
    precise float2 f = p - cell;
    f = f * f * (3 - 2 * f);
    // Both cells sharing an edge must hash its corners identically. A single
    // rounding difference in the phase becomes a visible jump after the sine.
    float2 lo = cell * float2(127.1, 311.7);
    float2 hi = (cell + 1) * float2(127.1, 311.7);
    precise float4 phase = float4(lo.x, hi.x, lo.x, hi.x) + float4(lo.yy, hi.yy);
    float4 h = frac(sin(phase) * 43758.5453);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}

float LandscapeCloudLight(float3 positionWS, float time)
{
    float2 drift = float2(-1.6, .48) * time;
    float broad = LandscapeWeatherNoise((positionWS.xz + drift) * .0021 + 31);
    float soft = LandscapeWeatherNoise((positionWS.xz + drift) * .0043 + 73);
    return lerp(.77, 1, smoothstep(.27, .72, broad * .78 + soft * .22));
}

// One continuous field over the 3D bank and the sloping foot of the artwork.
// World projection keeps colour and drifting cloud shadows aligned at joins.
half3 TougeBankCanopy(float3 ws, float time)
{
    float2 p = ws.xz + float2(.28, .74) * ws.y;
    float grove = LandscapeWeatherNoise(p * .007 + 17);
    float crowns = LandscapeWeatherNoise(p * .027);
    float lit = smoothstep(.51, .72, grove * .64 + crowns * .36);
    half3 color = lerp(half3(.012, .049, .055), half3(.083, .16, .089), lit);
    return color * (.74 + .46 * crowns) * LandscapeCloudLight(ws, time);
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
