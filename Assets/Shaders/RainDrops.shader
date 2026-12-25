Shader "Chasing Horizon/Rain Drops"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ DRIFT_MIST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(DRIFT_MIST)
                #include "LandscapeWeather.hlsl"
                TEXTURE2D_X_FLOAT(_AlpineWaterSceneDepth);
            #endif
            struct V
            {
                float4 pos:SV_POSITION;
                float4 uv:TEXCOORD0;
                half4 tint:COLOR;
                #if defined(DRIFT_MIST)
                    float2 depthAge:TEXCOORD1;
                #endif
            };
            V Vert(float3 position:POSITION, float4 uv:TEXCOORD0, half4 color:COLOR
                #if defined(DRIFT_MIST)
                    , float age:TEXCOORD1
                #endif
            )
            {
                V o;
                float3 ws = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(ws);
                o.uv = float4(uv.xy * 2 - 1, uv.zw);
                o.tint = color;
                float d = distance(ws, _WorldSpaceCameraPos);
                #if defined(DRIFT_MIST)
                    o.depthAge = float2(-TransformWorldToView(ws).z, age);
                    o.tint.a *= smoothstep(.5, 1.7, d);
                #else
                    // Suppress the fastest near-eye streaks and fade out
                    // before particles reach the edge of the local volume.
                    o.tint.a *= smoothstep(1.5, 4.1, d) * (1 - smoothstep(11, 18, d));
                #endif
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p = i.uv.xy;
                #if defined(DRIFT_MIST)
                    // Roll the spray upwards over its own short lifetime.
                    // Erode the silhouette as well as the density so the
                    // expanding billboards don't read as solid round puffs.
                    float age = i.depthAge.y;
                    float2 flow = p * float2(1.85, 1.35) + i.uv.zw * 47;
                    float2 drift = float2(i.uv.z * 1.6 - .8, -1.35) * age;
                    half broad = LandscapeWeatherNoise(flow + drift);
                    half fine = LandscapeWeatherNoise(flow * 2.7 + drift * 1.5 + broad);
                    half density = broad * .65h + fine * .35h;
                    half body = saturate(1 - dot(p,p));
                    half wisp = smoothstep(.16h + age * .23h, .8h, density);
                    i.tint.a *= body * smoothstep(0, .55, body + density - .64) * (.1h + 1.24h * wisp);
                    i.tint.rgb *= .86h + .24h * broad + .1h * p.y;
                    // Reuse the atmosphere's opaque depth to feather the fan
                    // where it grazes the road, rear bumper and wheel wells.
                    float2 screenUV = GetNormalizedScreenSpaceUV(i.pos);
                    float raw = SAMPLE_TEXTURE2D_X_LOD(_AlpineWaterSceneDepth, sampler_PointClamp, screenUV, 0).r;
                    float scene = LinearEyeDepth(raw, _ZBufferParams);
                    i.tint.a *= smoothstep(0, .36, scene - i.depthAge.x);
                #else
                    i.tint.a *= saturate(1 - dot(p, p));
                #endif
                return i.tint;
            }
            ENDHLSL
        }
    }
}
