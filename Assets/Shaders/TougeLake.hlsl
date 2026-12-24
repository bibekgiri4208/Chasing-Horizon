#include "LandscapeWeather.hlsl"
#include "RainWeather.hlsl"

TEXTURE2D(_HillNear); SAMPLER(sampler_HillNear);
TEXTURE2D(_HillMiddle);
TEXTURE2D(_HillFar);
float4 _HillArcs[3];
float _HillCentreZ;

// Intersect a reflected ray with the painted ridges instead of rendering
// another camera. Origin is relative to the common centre of the three arcs.
float2 HillReflectionUV(float2 origin, float2 dir, float slope, float waterY, float4 arc)
{
    float b = dot(origin, dir);
    float t = sqrt(max(0, b*b + arc.x*arc.x - dot(origin, origin))) - b;
    float2 hit = origin + t * dir;
    return float2(atan2(hit.x, hit.y) * arc.z + arc.w, (waterY + t * slope) / max(1, arc.y));
}

half4 PaintedLake(float3 ws, float depth, float time)
{
    float3 ray = ws - _WorldSpaceCameraPos;
    float2 dir = ray.xz / max(.01, length(ray.xz));
    float slope = max(0, -ray.y) / max(1, length(ray.xz));
    float2 origin = ws.xz - float2(0, _HillCentreZ);

    // Brush marks follow the bay, so they read across the lake from both
    // directions on the switchbacks. Both scales fade before going subpixel.
    float2 p = float2(atan2(origin.x, origin.y) * 1050, length(origin));
    float swell = LandscapeWeatherNoise(p * .008 + float2(-.017, .024) * time);
    float2 bands = p / float2(87, 17) + float2(-.047, .053) * time;
    float2 crests = p / float2(26, 3.6) + float2(.12, -.16) * time;
    float broad = LandscapeWeatherNoise(bands + swell * .94);
    float fine = LandscapeWeatherNoise(crests + broad * .43);
    float broadFade = 1 - smoothstep(.55, 1.65, length(fwidth(bands)));
    float fineFade = 1 - smoothstep(.45, 1.4, length(fwidth(crests)));
    float ripple = (broad - .5) * broadFade + (fine - .5) * fineFade * .56;
    float reflectedSlope = max(0, slope + ripple * .057);
    float2 reflectedDir = dir + float2(dir.y, -dir.x) * ripple * .018;
    float2 farUV = HillReflectionUV(origin, reflectedDir, reflectedSlope, ws.y, _HillArcs[2]);
    float2 midUV = HillReflectionUV(origin, reflectedDir, reflectedSlope, ws.y, _HillArcs[1]);
    float2 nearUV = HillReflectionUV(origin, reflectedDir, reflectedSlope, ws.y, _HillArcs[0]);
    half4 farHill = SAMPLE_TEXTURE2D_LOD(_HillFar, sampler_HillNear, farUV, 3);
    half4 midHill = SAMPLE_TEXTURE2D_LOD(_HillMiddle, sampler_HillNear, midUV, 3);
    half4 nearHill = SAMPLE_TEXTURE2D_LOD(_HillNear, sampler_HillNear, nearUV, 3);

    // Reflections are darker than their source. Keep cyan to a narrow
    // shallow band; the deep basin sits in cool, broken cloud shadow.
    half3 mirror = lerp(half3(.16, .34, .47), half3(.025, .11, .22), saturate(reflectedSlope * 2));
    mirror = lerp(mirror, farHill.rgb * .55 + half3(.045, .105, .165), farHill.a);
    mirror = lerp(mirror, midHill.rgb * .51 + half3(.014, .046, .085), midHill.a);
    mirror = lerp(mirror, nearHill.rgb * .44 + half3(.004, .018, .038), nearHill.a);
    half3 basin = lerp(half3(.008, .056, .105), half3(.016, .116, .17), smoothstep(.38, .55, swell));
    half3 color = lerp(basin, mirror, .79 - .45 * smoothstep(.04, .48, slope));
    color = lerp(half3(.035, .19, .163), color, smoothstep(.35, 7.5, depth + ripple));
    color += half3(.019, .044, .057) * smoothstep(.12, .23, ripple);
    half cloud = LandscapeCloudLight(ws, time);
    color *= cloud;

    // Broken, light-catching wave edges and a path of sun glitter. Keep a
    // broad set of marks visible even from the top of the descent.
    Light sun = GetMainLight();
    float towardSun = saturate(dot(dir, normalize(sun.direction.xz + float2(.0001, 0))));
    float path = pow(towardSun, 64);
    float sparkle = smoothstep(.86 - .11 * path, .93 - .11 * path, fine) * fineFade;
    // Taper glints to one edge of the larger swells rather than filling
    // the entire wave with white at the near shore.
    float crest = 1 - smoothstep(.018, .068, abs(broad - .76));
    sparkle += crest * smoothstep(.47, .74, swell + path * .26) * broadFade * .75;
    color += lerp(half3(.095, .14, .16), half3(.42, .36, .23), path) * sparkle * cloud;
    float rim = 1 - smoothstep(.2, 1.0, depth + ripple);
    color = lerp(color, half3(.23, .34, .31), rim * .53);
    half3 rainy = lerp(color * half3(.57,.63,.68), half3(.11,.15,.18), .29);
    rainy += half3(.025,.034,.043) * smoothstep(.52,.7,fine) * fineFade;
    color = lerp(color, rainy, _CHWeather.x);
    return half4(color, 1);
}
