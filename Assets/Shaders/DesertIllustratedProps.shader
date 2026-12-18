Shader "Chasing Horizon/Desert Illustrated Props"
{
    Properties
    {
        _OutlineColor ("Dark sage ink", Color) = (.006,.01,.008,1)
        _OutlinePixels ("Illustrated silhouette", Range(0,3)) = 1.5
        _ShadowTint ("Painted shadow pigment", Color) = (.72,.83,.78,1)
        [HideInInspector] _DetailedGround ("Detailed window", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor, _ShadowTint;
            float _OutlinePixels, _DetailedGround;
        CBUFFER_END
        float4 _AlpineWaterBounds;
        void ClipProps(float3 ws)
        {
            if (_DetailedGround>.5)
                clip(min(min(ws.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-ws.x),
                    min(ws.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-ws.z)));
        }
        struct A { float3 p:POSITION; float3 n:NORMAL; half4 color:COLOR; float3 shell:TEXCOORD1; };
        struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half3 color:TEXCOORD2; };
        V Vert(A i)
        {
            V o; o.ws=TransformObjectToWorld(i.p); o.p=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.n); o.color=i.color.rgb; return o;
        }
        ENDHLSL
        Pass
        {
            Name "Painted pigment bands"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 Frag(V i):SV_Target
            {
                ClipProps(i.ws);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half shadow=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                half key=saturate(dot(normalize(i.n),sun.direction))*shadow;
                half3 pigment=i.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    pigment=SRGBToLinear(pigment);
                #endif
                half3 bands=lerp(_ShadowTint.rgb*.52,half3(.92,.96,.88),smoothstep(.20,.28,key));
                bands=lerp(bands,half3(1.22,1.20,1.04),smoothstep(.63,.70,key));
                return half4(pigment*bands,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Illustrated silhouette ink"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma vertex Outline
            #pragma fragment Ink
            V Outline(A i)
            {
                V o=Vert(i);
                float3 n=TransformObjectToWorldNormal(dot(i.shell,i.shell)>.001 ? i.shell : i.n);
                float4 expanded=TransformWorldToHClip(o.ws+n*.05);
                float2 direction=normalize((expanded.xy/expanded.w-o.p.xy/o.p.w)*_ScreenParams.xy+float2(.0001,0));
                float fade=1-smoothstep(45,165,distance(o.ws,_WorldSpaceCameraPos));
                o.p=TransformWorldToHClip(o.ws-GetWorldSpaceNormalizeViewDir(o.ws)*.004);
                o.p.xy+=direction*_OutlinePixels*2*fade/_ScreenParams.xy*o.p.w;
                return o;
            }
            half4 Ink(V i):SV_Target { ClipProps(i.ws); return _OutlineColor; }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(V i):SV_Target { ClipProps(i.ws); return 0; }
            ENDHLSL
        }
    }
}
