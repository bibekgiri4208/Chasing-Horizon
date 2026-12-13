Shader "Chasing Horizon/Alpine Surface"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Asphalt ("Asphalt grain", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Asphalt;
            CBUFFER_END
            struct A { float3 p:POSITION; float3 n:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float2 uv:TEXCOORD3; };
            V Vert(A i)
            {
                V o;
                o.ws=TransformObjectToWorld(i.p); o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(i.n, false); o.color=i.color; o.uv=i.uv;
                o.fog=ComputeFogFactor(o.p.z); return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p)
            {
                float2 c=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(sc);
                half ndl=saturate(dot(normalize(i.n),sun.direction));
                half3 fill=lerp(half3(.27,.32,.39),half3(.43,.49,.54),saturate(i.n.y));
                half3 light=fill+sun.color*ndl*sun.shadowAttenuation*.95;
                half3 pigment=i.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    pigment=SRGBToLinear(pigment);
                #endif
                pigment*=_BaseColor.rgb;
                // Filtered aggregate and sparse, fine weathering, not a shiny road.
                if (_Asphalt > .5)
                {
                    float2 q=i.uv*1.65, cell=floor(q);
                    float nearest=10, next=10;
                    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
                    {
                        float2 k=cell+float2(x,y);
                        float2 p=k+float2(hash(k),hash(k+19.7));
                        float d=length(p-q);
                        if(d<nearest) { next=nearest; nearest=d; } else next=min(next,d);
                    }
                    float crack=1-smoothstep(.012,.012+max(length(fwidth(q))*.6,.015),next-nearest);
                    float grain=(hash(floor(i.uv*95))-.5)*.09/(1+length(fwidth(i.uv*95)));
                    float weather=(noise(i.uv*.55)-.5)*.16+(noise(i.uv*5)-.5)*.045;
                    pigment*=1+weather+grain-crack*.16;
                }
                else pigment*=.98+noise(i.uv*2.4)*.04;
                return half4(MixFog(pigment*light,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
