Shader "Chasing Horizon/Matte Facets"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _VertexTint ("Use painted vertex colours", Range(0,1)) = 0
        _Cull ("Cull", Float) = 2
        _FillLight ("Painted fill light", Color) = (0,0,0,1)
        [PerRendererData] _NightPoster ("Touge backlit print", Float) = 0
        [Toggle(_SHRINE_GLOW)] _ShrineGlow ("Light the lamp atlas", Float) = 0
        _EmissionMap ("Lamp windows", 2D) = "black" {}
        [HDR] _EmissionColor ("Window light", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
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
            #pragma shader_feature_local_fragment _SHRINE_GLOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NightLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor, _EmissionColor, _FillLight; half _VertexTint; half _Cull;
                half _NightPoster;
            CBUFFER_END
            struct Attributes { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half3 color:COLOR; half fog:TEXCOORD2; };
            Varyings Vert(Attributes i)
            {
                Varyings o; o.ws=TransformObjectToWorld(i.pos); o.pos=TransformWorldToHClip(o.ws);
                o.uv=TRANSFORM_TEX(i.uv,_BaseMap); o.color=lerp(half3(1,1,1),i.color.rgb,_VertexTint);
                o.fog=ComputeFogFactor(o.pos.z); return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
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
                half3 color = paint * (diffuse + _FillLight.rgb);
                #if defined(_SHRINE_GLOW)
                    half window = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).r;
                    color += window * _EmissionColor.rgb;
                #endif
                if (_NightPoster > .5h)
                    color = lerp(color,paint * _CHEmission.z * (.75h + .65h * i.uv.y),_CHNight.x);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
