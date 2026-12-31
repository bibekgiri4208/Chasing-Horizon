#ifndef CHASING_HORIZON_TOUGE_PAVEMENT_INCLUDED
#define CHASING_HORIZON_TOUGE_PAVEMENT_INCLUDED

// TougeCarOcclusion: bottom centre/fade, right and forward/half extents,
// then four interpolated contact positions and rolling axes / tyre radius.
int _TougeCarCount;
float4 _TougeContacts[8 * 7];
half ChassisShade(float3 ws)
{
    half shade = 0;
    [loop] for (int car = 0; car < _TougeCarCount; car++)
    {
        int start = car * 7;
        float4 centre = _TougeContacts[start];
        float3 d = ws - centre.xyz;
        [branch] if (dot(d,d) > 16) continue;
        float4 side = _TougeContacts[start+1], front = _TougeContacts[start+2];
        float2 p = float2(dot(d,side.xyz), dot(d,front.xyz));
        float gap = abs(dot(d,cross(front.xyz,side.xyz)));
        // Signed distance to a rounded sill. The tight core opens into a
        // wider, softer penumbra as more of the sky becomes visible.
        float2 q = abs(p) - float2(side.w,front.w) + .24;
        float edge = length(max(q,0)) + min(max(q.x,q.y),0) - .24;
        half core = 1 - smoothstep(-.30,.29,edge);
        half soft = 1 - smoothstep(-.19,.93,edge);
        half body = (1 - (1 - .76h*core) * (1 - .60h*soft)) * (1 - smoothstep(.25,.8,gap));

        half tires = 0;
        [unroll] for (int i = 0; i < 4; i++)
        {
            float4 tread = _TougeContacts[start+3+i];
            float2 delta = ws.xz - tread.xy;
            float2 patch = float2(dot(delta,tread.zw), dot(delta,float2(tread.w,-tread.z)));
            half contact = 1 - smoothstep(.23,1.28,length(patch * float2(.78,1.12)));
            tires = max(tires, any(tread.zw) ? contact : 0);
        }
        tires *= 1 - smoothstep(.3,.65,gap);
        shade = max(shade, centre.w * (1 - (1 - body) * (1 - .91h * tires)));
    }
    return shade;
}

// Wrap the lattice, not the interpolated result, at the floating-origin
// period. Both sides of every seam see the same four seeds.
float PoolNoise(float2 world, float scale)
{
    float period = scale * 1024;
    float2 cell = floor(world * scale);
    float2 f = frac(world * scale);
    f = f * f * (3 - 2 * f);
    float2 a = frac(cell / period) * period;
    float2 b = frac((cell + 1) / period) * period;
    return lerp(lerp(RainSeed(a).x, RainSeed(float2(b.x,a.y)).x, f.x),
                lerp(RainSeed(float2(a.x,b.y)).x, RainSeed(b).x, f.x), f.y);
}

half3 WetPavement(half3 color, float3 ws, half3 normal, float2 screenUV)
{
    half water = _CHWeather.z;
    [branch] if (water <= 0) return color;
    float2 world = ws.xz + _CHRainField.xy;
    float2 cells = world * 2;
    float footprint = length(fwidth(cells));
    half3 view = GetWorldSpaceNormalizeViewDir(ws);
    half grazing = 1 - saturate(dot(normal, view));
    half pool = 0, ring = 0;
    float d = distance(ws, _WorldSpaceCameraPos);
    [branch] if (d < 65 && _CHWeather.w > 0)
    {
        float basin = PoolNoise(world, .5) * .72 + PoolNoise(world, 2) * .28;
        float level = 1.04 - (.27 + .55 * _CHWeather.w) * water;
        pool = smoothstep(level, level + .065, basin) * (1 - smoothstep(32, 65, d));
        [branch] if (_CHWeather.y > 0 && footprint < .24)
        {
            float3 seed = RainSeed(frac(floor(cells) / 2048) * 2048);
            float phase = frac(_Time.y * (.85 + seed.x) + seed.z) * 1.42;
            float2 offset = frac(cells) - (.3 + .4 * seed.xy);
            float radius = length(offset);
            float width = .018 + footprint * .55;
            ring = (1 - smoothstep(.008, width, abs(radius - (.16 + .13 * seed.y) * phase)))
                * saturate(1 - phase) * (1 - smoothstep(.07, .24, footprint)) * _CHWeather.y;
            ring *= .42 + .58 * smoothstep(.012, .07, abs(offset.x + offset.y * .45));
        }
    }
    // A single rough probe lookup, tinted to match the cloud cover. Pooled
    // water reflects a sharper horizon than the thin film over the aggregate.
    half3 reflected = reflect(-view, normal);
    half3 probe = GlossyEnvironmentReflection(reflected, ws, lerp(.48h,.18h,pool), 1, screenUV, true);
    half3 sky = lerp(half3(.29,.37,.45), half3(.09,.13,.19), saturate(reflected.y * 1.5));
    half3 mirror = lerp(sky, min(probe, .6h), .36h);
    half sheen = (.04h + .18h * Pow4(grazing) + pool * .33h) * _CHWetDetail.x;
    half3 wet = color * (.65h - .19h * pool) + mirror * sheen;
    wet += half3(.16h,.21h,.25h) * ring * (.15h + .85h * pool);
    return lerp(color, wet, water);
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
        half coverage = .95h - .32h*(1-smoothstep(.04h,.079h,chips)) + weather*.08h;
        pigment = lerp(pigment, SRGBToLinear(half3(.94,.925,.81)), LaneCoverage(i.uv.x)*coverage);
    }

    // Let trees and rails cast their own soft shadows across asphalt and paint.
    half cloud = TougeSunlight(i.ws);
    half direct = saturate(dot(n,sun.direction)) * shadow;
    direct *= lerp(.30h,1,cloud);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
    #if defined(CH_ISLAND_LIGHT)
        // Preserve the sunlit toon band and highlights at contact edges.
        half3 fill = IslandFill(normal,GroundLight(i.ws,normal,sun))*ao.indirectAmbientOcclusion;
        direct *= ao.directAmbientOcclusion;
    #else
        half3 fill = half3(.32h,.41h,.61h);
    #endif
    half3 lit = fill + sun.color * direct*half3(1.04h,.90h,.76h);
    half3 view = GetWorldSpaceNormalizeViewDir(i.ws);
    half grazing = 1-saturate(dot(n,view));
    half3 sky = half3(.015h,.024h,.038h)*Pow4(grazing);
    // A wide, rough highlight catches the bank as the road turns into the sun.
    half glint = saturate(dot(n, SafeNormalize(view+sun.direction)));
    half3 sheen = sun.color * Pow4(Pow4(glint)) * direct * (.052h+stone*.028h);
    half3 surface = WetPavement(pigment*lit + sky + sheen, i.ws, normal, GetNormalizedScreenSpaceUV(i.p));
    surface = MoonPalette(surface) + NightSpots(i.ws,n,GetNormalizedScreenSpaceUV(i.p),
        pigment, _CHWeather.z * _CHWetDetail.x);
    #if !defined(CH_ISLAND_LIGHT)
        surface *= ao.indirectAmbientOcclusion;
    #endif
    return surface * (1-ChassisShade(i.ws));
}

#endif
