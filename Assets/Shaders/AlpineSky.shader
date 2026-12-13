Shader "Chasing Horizon/Alpine Sky"
{
    Properties
    {
        _Zenith ("Blue sky", Color) = (.20,.53,.88,1)
        _Horizon ("Milky horizon", Color) = (.81,.89,.90,1)
        _Cloud ("Cloud light", Color) = (.98,.97,.90,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Cloud;
            CBUFFER_END
            struct A { float3 p:POSITION; };
            struct V { float4 p:SV_POSITION; float3 dir:TEXCOORD0; };
            V Vert(A i) { V o; o.p=TransformObjectToHClip(i.p); o.dir=i.p; return o; }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p)
            {
                float2 c=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float3 d=normalize(i.dir);
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(saturate(d.y*2.8),.45));
                float2 p=d.xz/max(.12,d.y+.14)*1.7+float2(3.2,8.4);
                float n=noise(p)*.62+noise(p*2.1)*.26+noise(p*4.3)*.12;
                float cloud=smoothstep(.54,.76,n)*smoothstep(.015,.14,d.y)*(1-smoothstep(.55,.9,d.y));
                sky=lerp(sky,_Cloud.rgb,cloud*.87);
                Light sun=GetMainLight();
                float dist=length(d-sun.direction);
                sky+=half3(1,.89,.68)*(exp(-dist*dist*28)*.13+(1-smoothstep(.006,.009,dist))*.8);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
