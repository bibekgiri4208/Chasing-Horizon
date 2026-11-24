Shader "Chasing Horizon/Orchard Breeze"
{
    Properties
    {
        _Lean ("Breeze strength", Range(0,1)) = .48
        _Speed ("Breeze speed", Range(.1,3)) = 1
        _FaceLight ("Faceted lighting", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Lean, _Speed, _FaceLight;
        CBUFFER_END
        struct GrassVertex { float3 p:POSITION; half4 c:COLOR; };
        float3 Sway(GrassVertex i)
        {
            // Vertex alpha encodes flex in metres (0..0.32). The roots never move.
            // Coordinates are in the roadside frame shared by all seven grass meshes.
            float t = _Time.y * _Speed;
            float downwind = dot(i.p.xz,float2(.94,.34));
            float across = dot(i.p.xz,float2(-.34,.94));
            float wave = sin(downwind * 1.7 - t * 2.25 + .52*sin(across * 1.2 - t*.41));
            float gust = .5 + .5*sin(downwind * .79 - t * .95 + .6*sin(across * .9));
            float ripple = sin(downwind * 6.5 + across * 3.2 - t * 3.8);
            float bend = _Lean * (.27 + (.55+.58*gust)*wave + .15*ripple);
            float flex = i.c.a * .32;
            float3 p = i.p;
            p.xz += flex * (float2(.94,.34)*bend + float2(-.34,.94)*(.18*_Lean*ripple));
            p.y -= flex * .36*bend*bend;
            return TransformObjectToWorld(p);
        }
        ENDHLSL
        Pass
        {
            Name "Meadow daylight"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Out { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 color:COLOR; half fog:TEXCOORD1; };
            Out Vert(GrassVertex i)
            {
                Out o; o.ws=Sway(i); o.p=TransformWorldToHClip(o.ws);
                o.color=i.c.rgb; o.fog=ComputeFogFactor(o.p.z); return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float3 face=SafeNormalize(cross(ddy(i.ws),ddx(i.ws)));
                if(dot(face,GetWorldSpaceViewDir(i.ws))<0) face=-face;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(sc);
                half3 shade=lerp(half3(.34,.38,.45),half3(.52,.57,.62),saturate(face.y*.5h+.5h));
                half3 light=shade+sun.color*saturate(dot(face,sun.direction)*.88h+.12h)*sun.shadowAttenuation*.66h;
                return half4(MixFog(i.color*lerp(half3(1,1,1),light,_FaceLight),i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(GrassVertex i):SV_POSITION { return TransformWorldToHClip(Sway(i)); }
            half DepthFrag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
