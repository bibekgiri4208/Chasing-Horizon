Shader "Chasing Horizon/Matte Facets Ink"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _VertexTint ("Use painted vertex colours", Range(0,1)) = 0
        _Cull ("Cull", Float) = 2
        _OutlineColor ("Outline ink", Color) = (.105,.079,.106,1)
        _OutlineWidth ("Outline width (world metres)", Range(0,.02)) = .007
        [PerRendererData] _GarageLivery ("Garage livery", Float) = 0
        [PerRendererData] _GaragePaintRegion ("Paint atlas region", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _OutlineColor;
            float _OutlineWidth;
            half _VertexTint, _Cull;
            half _GarageLivery;
            float4 _GaragePaintRegion;
            float4x4 _GaragePaintProjection;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Matte daylight"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half3 color:COLOR; half fog:TEXCOORD2; float3 model:TEXCOORD3; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.ws=TransformObjectToWorld(i.pos);
                o.pos=TransformWorldToHClip(o.ws);
                o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
                o.model=mul(_GaragePaintProjection,float4(i.pos,1)).xyz;
                o.color=lerp(half3(1,1,1),i.color.rgb,_VertexTint);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                // Same palette and faceted lighting as the non-ink material.
                float3 face = SafeNormalize(cross(ddy(i.ws),ddx(i.ws)));
                if(dot(face,GetWorldSpaceViewDir(i.ws))<0) face=-face;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(sc);
                half light=saturate(dot(face,sun.direction)*.88h+.12h)*sun.shadowAttenuation;
                half3 shade=lerp(half3(.34,.38,.45),half3(.52,.57,.62),saturate(face.y*.5h+.5h));
                half3 diffuse=shade + sun.color * light * .66h;
                half3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb*i.color;
                if (_GarageLivery > .5 && all(i.uv >= _GaragePaintRegion.xy) && all(i.uv <= _GaragePaintRegion.zw))
                {
                    // Project the graphics onto the body rather than across the palette swatches.
                    float3 p = i.model;
                    float2 stripeUV = _GarageLivery < 1.5 ? float2(p.x, p.z + p.y * .75) : float2(p.x, p.y + p.z);
                    float span = max(fwidth(stripeUV.x), .00001);
                    float width = .085;
                    float t = abs(stripeUV.x + (_GarageLivery > 1.5 ? .28 * stripeUV.y : 0));
                    float a = 1 - smoothstep(width - span, width + span, t);
                    float b = 1 - smoothstep(width * .28 - span, width * .28 + span, abs(t - width * 1.55));
                    paint = lerp(paint * .39, _GarageLivery < 1.5 ? half3(.89,.85,.75) : half3(.78,.02,.06), max(a,b));
                }
                return half4(MixFog(paint*diffuse,i.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Car ink outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog

            struct InkVaryings { float4 pos : SV_POSITION; half fog : TEXCOORD0; };
            InkVaryings OutlineVert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                InkVaryings o;
                float3 positionWS = TransformObjectToWorld(positionOS);
                // Depth bias toward the far side, as on the rider, keeps ink
                // from bleeding through the paint at hard trim and UV seams.
                float3 away = -GetWorldSpaceNormalizeViewDir(positionWS);
                positionWS += (TransformObjectToWorldNormal(normalOS) + away * 1.25) * _OutlineWidth;
                o.pos = TransformWorldToHClip(positionWS);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 OutlineFrag(InkVaryings i) : SV_Target
            {
                clip(_OutlineWidth - .00001);
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
