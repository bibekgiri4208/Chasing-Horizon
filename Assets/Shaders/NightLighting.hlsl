#ifndef CH_TOUGE_NIGHT
#define CH_TOUGE_NIGHT

// Published only by Touge's WeatherManager. Zero mix preserves every day palette.
float4 _CHNight;      // mix, visibility, stars, beam scatter
float4 _CHEmission;   // windows, bulbs, signs, tail lenses
float _CHBrakeBoost;

// Keep the prop, its depth and the ink shell on the same dither pattern.
void ClipVergeLamp(float2 pixel, float distanceToEye)
{
    float fade = smoothstep(0,.55,_CHNight.x) * (1-smoothstep(155,210,distanceToEye));
    clip(fade - frac(52.9829189 * frac(dot(floor(pixel),float2(.06711056,.00583715)))));
}

half3 MoonPalette(half3 color)
{
    half luma = dot(color, half3(.22,.69,.09));
    half3 cool = lerp(color, luma.xxx, .25h) * half3(.088,.157,.315);
    return lerp(color, cool * _CHNight.y, _CHNight.x);
}

#if defined(_ADDITIONAL_LIGHTS) && defined(UNIVERSAL_LIGHTING_INCLUDED)
// Use URP's physical spot attenuation and culling in both Forward and Forward+.
half3 NightSpots(float3 ws, half3 n, float2 screenUV, half3 pigment, half wet)
{
    half3 result = 0;
    [branch] if (_CHNight.x > 0)
    {
        InputData inputData = (InputData)0;
        inputData.positionWS = ws;
        inputData.normalizedScreenSpaceUV = screenUV;
        half3 view = GetWorldSpaceNormalizeViewDir(ws);
        LIGHT_LOOP_BEGIN((uint)GetAdditionalLightsCount())
            Light bulb = GetAdditionalLight(lightIndex, ws);
            half3 irradiance = bulb.color * bulb.distanceAttenuation * bulb.shadowAttenuation;
            half incidence = saturate(dot(n,bulb.direction));
            half3 light = pigment * (.10h + .90h * incidence);
            if (wet > 0)
            {
                half3 h = SafeNormalize(view + bulb.direction);
                half glint = saturate(dot(n,h));
                half spec = Pow4(Pow4(glint));
                light += wet * (.042h * spec + .16h * spec * spec * spec) * saturate(incidence * 5);
            }
            // Compress the near-source hotspot without flattening the
            // penumbra into a hard-edged white cutout on the road.
            result += light * (irradiance / (1 + .19h * irradiance));
        LIGHT_LOOP_END
    }
    return result;
}
#else
half3 NightSpots(float3 ws, half3 n, float2 uv, half3 pigment, half wet) { return 0; }
#endif
#endif
