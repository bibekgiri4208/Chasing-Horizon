Shader "Chasing Horizon/Sakura Pass/Blossom Toon"
{
    Properties
    {
        _Shade ("Lower blossom", Color) = (.73,.32,.48,1)
        _Mid ("Shell pink", Color) = (.96,.56,.68,1)
        _Light ("Sunlit petals", Color) = (1,.78,.82,1)
        _Wood ("Bark", Color) = (.39,.24,.23,1)
        [HideInInspector] _LoosePetal ("Loose petal", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Spring foliage"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/AlpineFoliage.hlsl"
            #include "../Shaders/RainWeather.hlsl"
            #include "../Shaders/NightLighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shade, _Mid, _Light, _Wood;
                float _LoosePetal;
            CBUFFER_END
            struct Attributes
            {
                float3 position : POSITION;
                half3 normal : NORMAL;
                half3 pigment : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 volume : TEXCOORD2;
                half4 paint : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.ws = TransformObjectToWorld(v.position);
                o.clip = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(v.normal);
                // Also light the crown as one volume. This keeps the shaded
                // underside together instead of speckling each tiny triangle.
                o.volume = TransformObjectToWorldNormal(v.position - float3(0,.65,0));
                float3 root = TransformObjectToWorld(float3(0,0,0));
                half tree = frac(dot(root.xz, float2(.127,.067)));
                // Dark twigs can have equal blue and green after quantization.
                // Blossom paint has a distinct blue surplus on both LODs.
                o.paint = half4(step(.025h, v.pigment.b-v.pigment.g), v.pigment.r, v.position.y, tree);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // The particle renderer supplies its own vertex streams; a
                // falling petal has no bark mask or tree-space crown height.
                if (_LoosePetal > .5)
                    return half4(MoonPalette(lerp(_Mid.rgb, _Light.rgb, .5h + .5h * i.normal.y)), 1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half shadow = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(i.ws));
                half3 n = SafeNormalize(i.normal);
                half key = dot(n, sun.direction);
                half3 bark = _Wood.rgb * lerp(.45h, 1.2h, smoothstep(.03h,.18h,key) * shadow);
                bark *= .76h + .58h * i.paint.y + .18h * smoothstep(.02h,.28h,i.paint.z);
                half pigment = saturate((i.paint.y - .45h) * 1.82h);
                half crown = lerp(key, dot(i.volume, sun.direction), .38h)
                    + (i.paint.z - .68h) * .68h + (pigment - .56h) * .37h;
                half3 flower = AlpineFoliageBands(crown, shadow, _Shade.rgb, _Mid.rgb, _Light.rgb);
                // Bounce pink light back into the lower facets. Retain the
                // original cluster paint even in full shadow under the trees.
                half bounce = saturate(.21h + .43h * pigment + .32h * key + .29h * i.volume.y);
                flower = lerp(lerp(_Shade.rgb, _Mid.rgb, bounce), flower, .27h + .73h * shadow);
                flower *= lerp(half3(.79,.70,.83), half3(1.08,1.13,1.09), pigment);
                flower *= lerp(half3(.98,.84,.94), half3(1.03,1.09,1.04), i.paint.w);
                half rim = 1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.ws)));
                flower += half3(.095,.057,.039) * rim * rim * shadow * saturate(crown+.14h);
                half3 color = lerp(bark, flower, i.paint.x) * lerp(1,.78h,_CHWeather.x);
                color = WetVegetation(color,n,i.ws);
                return half4(MoonPalette(color) + NightSpots(i.ws,n,GetNormalizedScreenSpaceUV(i.clip),color,0),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
