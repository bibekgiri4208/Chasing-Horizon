Shader "Chasing Horizon/Desert Sand"
{
    Properties
    {
        _SandMap ("Painted apricot sand", 2D) = "white" {}
        _ClayMap ("Painted compacted earth", 2D) = "white" {}
        _Packed ("Packed drift surface", Range(0,1)) = 0
        _Rock ("Sedimentary sandstone", Range(0,1)) = 0
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _ToonStrength ("Illustrated lighting", Range(0,1)) = 1
        [HideInInspector] _Backdrop ("Landscape backdrop", Float) = 0
        [HideInInspector] _DetailedGround ("Detailed landscape window", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Packed, _Rock, _ToonStrength;
            float _Backdrop, _DetailedGround;
        CBUFFER_END
        float4 _AlpineWaterBounds;
        void ClipGround(float3 ws)
        {
            float inside = min(min(ws.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-ws.x),
                min(ws.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-ws.z));
            if (_Backdrop>.5) clip(-inside);
            if (_DetailedGround>.5) clip(inside);
        }
        struct A { float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
        struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2; half alpha:TEXCOORD3; };
        V Vert(A i)
        {
            V o; o.ws=TransformObjectToWorld(i.p); o.p=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.n); o.uv=i.uv; o.alpha=i.color.a; return o;
        }
        ENDHLSL
        Pass
        {
            Name "Desert sun and sky"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
            TEXTURE2D(_ClayMap); SAMPLER(sampler_ClayMap);
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float2 Rotate(float2 p, float id)
            {
                if (id<1) return p;
                if (id<2) return float2(-p.y,p.x);
                if (id<3) return -p;
                return float2(p.y,-p.x);
            }
            half3 Stamp(TEXTURE2D_PARAM(map,sampleMap),float2 uv,float2 dx,float2 dy,float2 vertex)
            {
                float rotation=floor(Hash(vertex+71.3)*4);
                float2 offset=float2(Hash(vertex),Hash(vertex+37.1))*17.3;
                return SAMPLE_TEXTURE2D_GRAD(map,sampleMap,Rotate(uv,rotation)+offset,
                    Rotate(dx,rotation),Rotate(dy,rotation)).rgb;
            }
            half3 Painted(TEXTURE2D_PARAM(map,sampleMap),float2 uv,float2 dx,float2 dy)
            {
                // Three rotated, independently offset paint impressions blend
                // continuously on a triangular lattice. No square UV tiles.
                float2 skew=float2(uv.x-uv.y*.57735027,uv.y*1.15470054);
                float2 cell=floor(skew),f=frac(skew);
                float2 a=cell,b=cell+float2(1,0),c=cell+float2(0,1);
                float3 w=float3(1-f.x-f.y,f.x,f.y);
                if (f.x+f.y>1) { a=cell+1; w=float3(f.x+f.y-1,1-f.y,1-f.x); }
                w*=w; w/=dot(w,float3(1,1,1));
                half3 result=Stamp(TEXTURE2D_ARGS(map,sampleMap),uv,dx,dy,a)*w.x
                    +Stamp(TEXTURE2D_ARGS(map,sampleMap),uv,dx,dy,b)*w.y
                    +Stamp(TEXTURE2D_ARGS(map,sampleMap),uv,dx,dy,c)*w.z;
                half3 mean=SAMPLE_TEXTURE2D_LOD(map,sampleMap,float2(.5,.5),11).rgb;
                return max(0,mean+(result-mean)*1.35);
            }
            half4 Frag(V i):SV_Target
            {
                ClipGround(i.ws);
                float2 dx=ddx(i.uv),dy=ddy(i.uv);
                half packed=max(_Packed,(1-i.alpha)*.78);
                half3 pigment;
                [branch] if (packed>.999)
                    pigment=Painted(TEXTURE2D_ARGS(_ClayMap,sampler_ClayMap),i.uv*.15,dx*.15,dy*.15);
                else
                {
                    half3 fine=Painted(TEXTURE2D_ARGS(_SandMap,sampler_SandMap),i.uv*.10,dx*.10,dy*.10);
                    half3 broad=Painted(TEXTURE2D_ARGS(_SandMap,sampler_SandMap),i.uv*.009+13.7,dx*.009,dy*.009);
                    pigment=fine*.78+broad*.22;
                    [branch] if (packed>.001)
                        pigment=lerp(pigment,Painted(TEXTURE2D_ARGS(_ClayMap,sampler_ClayMap),
                            i.uv*.15,dx*.15,dy*.15),packed);
                }
                half3 n=normalize(i.n);
                if (_Rock>.5)
                {
                    half wash=saturate(dot(pigment,half3(.25,.5,.25))*1.5);
                    pigment=lerp(half3(.30,.16,.085),half3(.55,.34,.18),wash);
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                sun.shadowAttenuation=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                half ndl=saturate(dot(n,sun.direction));
                half key=ndl*sun.shadowAttenuation;
                // Deliberate three-colour cel ramp: warm apricot mids, creamy
                // sun-facing slopes, rose-taupe shadow faces. No wavy decal bands.
                half3 ramp=lerp(half3(.65,.62,.70),half3(1,.98,.95),smoothstep(.19,.27,key));
                ramp=lerp(ramp,half3(1.18,1.12,.98),smoothstep(.63,.71,key));
                half3 fill=lerp(half3(.23,.28,.34),half3(.43,.48,.53),saturate(n.y));
                half3 light=lerp(fill+sun.color*key*.90,ramp,_ToonStrength);
                return half4(pigment*_BaseColor.rgb*light,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(V i):SV_Target { ClipGround(i.ws); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(V i):SV_Target
            {
                ClipGround(i.ws);
                float3 n=normalize(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
