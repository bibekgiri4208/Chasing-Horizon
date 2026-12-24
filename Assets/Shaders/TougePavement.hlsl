#ifndef CHASING_HORIZON_TOUGE_PAVEMENT_INCLUDED
#define CHASING_HORIZON_TOUGE_PAVEMENT_INCLUDED

float4 _TougeChassis, _TougeFootprint;
half ChassisShade(float3 ws)
{
    float3 d = ws - _TougeChassis.xyz;
    float2 forward = _TougeFootprint.xy;
    float2 local = float2(dot(d.xz, float2(forward.y,-forward.x)), dot(d.xz,forward));
    float2 edge = max(abs(local) - _TougeFootprint.zw + .18, 0);
    half height = 1-smoothstep(.27,.85,abs(d.y));
    return _TougeChassis.w * height * (1-smoothstep(.02,.61,length(edge)));
}

// World projection keeps the aggregate fixed across curved ribbons, painted
// overlays and the rotated finish apron. Only rubber follows the road UVs.
half3 TougePavement(V i, half3 normal, Light sun, half shadow)
{
    float2 p = i.ws.xz * .47;
    half chips = SAMPLE_TEXTURE2D(_AsphaltMap,sampler_AsphaltMap,p).g;
    half patch = SAMPLE_TEXTURE2D(_AsphaltMap,sampler_AsphaltMap,p*.28).g;
    half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D(_RoadNormalMap,sampler_RoadNormalMap,p),.18h);
    half3 n = normalize(normal + half3(grain.x,0,grain.y));
    half stone = smoothstep(.058h,.14h,chips) - .5h;
    half weather = smoothstep(.078h,.13h,patch) - .5h;
    half3 pigment = half3(.079h,.085h,.104h) * (1 + stone*.32h + weather*.16h);
    if (_Asphalt < .5h)
    {
        half3 paint = SRGBToLinear(i.color.rgb);
        half coverage = .95h - .32h*(1-smoothstep(.04h,.079h,chips)) + weather*.08h;
        if (_FinishPaint > .5h)
        {
            // Enamel over coarse tarmac: exposed aggregate, with two softly
            // worn tyre paths across the stripe. UVs are local metres.
            float x = abs(i.uv.x + .08*sin(i.uv.y*2));
            half rubber = (1-smoothstep(.09,.43,abs(x-.79))) * (1-smoothstep(1,1.2,abs(i.uv.y)));
            half pores = 1-smoothstep(.043h,.083h,chips);
            coverage = saturate(.98h - .43h*pores - rubber*(.19h+.23h*pores) + weather*.065h);
            paint *= 1 + stone*.13h + weather*.09h;
        }
        pigment = lerp(pigment,paint,coverage);
    }
    else if (_RoadHalfWidth > 0)
    {
        // Carry a faded pair of tracks through the apex of each hairpin.
        // Vary the line and pressure over metres, not per tile.
        float s = i.uv.y;
        half bend = i.color.a*2-1;
        float apex = bend*.64 + .17*sin(s*.138) + .11*sin(s*.32);
        float track = abs(i.uv.x - apex);
        float feather = min(.24, fwidth(track));
        half scuff = 1-smoothstep(.055,.16+feather,abs(track-.68));
        half sweep = 1-smoothstep(.12,.52+feather,abs(track-.65));
        half pressure = smoothstep(.22,.76,filteredNoise(float2(s*.105,track*1.7+5)));
        half rubber = (.24h*scuff*pressure+.12h*sweep)*abs(bend);
        pigment *= 1-rubber*(1+stone*.44h);
        float margin = _RoadHalfWidth-abs(i.uv.x);
        half grit = 1-smoothstep(.015,.38,margin+weather*.2+stone*.09);
        pigment = lerp(pigment,half3(.22h,.176h,.118h)*(1+stone*.6h),grit*.57h);
    }

    // Let trees and rails cast their own soft shadows across asphalt and paint.
    half cloud = TougeSunlight(i.ws);
    half direct = saturate(dot(n,sun.direction)) * shadow;
    direct *= lerp(.30h,1,cloud);
    half3 fill = half3(.32h,.41h,.61h);
    half3 lit = fill + sun.color * direct*half3(1.04h,.90h,.76h);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
    half3 view = GetWorldSpaceNormalizeViewDir(i.ws);
    half grazing = 1-saturate(dot(n,view));
    half3 sky = half3(.015h,.024h,.038h)*Pow4(grazing);
    // A wide, rough highlight catches the bank as the road turns into the sun.
    half glint = saturate(dot(n, SafeNormalize(view+sun.direction)));
    half3 sheen = sun.color * Pow4(Pow4(glint)) * direct * (.052h+stone*.028h);
    return (pigment*lit + sky + sheen) * ao.indirectAmbientOcclusion * (1-.78h*ChassisShade(i.ws));
}

#endif
