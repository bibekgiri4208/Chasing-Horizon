Shader "Chasing Horizon/Alpine Sky"
{
    Properties
    {
        _Zenith ("Blue sky", Color) = (.20,.53,.88,1)
        _Horizon ("Milky horizon", Color) = (.81,.89,.90,1)
        _Cloud ("Cloud light", Color) = (.98,.97,.90,1)
        _CloudLayers ("Painted cloud banks", Range(0,1)) = 0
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
            #include "RainWeather.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Cloud;
                half _CloudLayers;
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
                sky=lerp(sky,_Cloud.rgb,cloud*.87*(1-_CloudLayers));
                Light sun=GetMainLight();
                if (_CloudLayers > 0)
                {
                    // Long, tapering banks over the ridges with a cool base
                    // and a smaller sunlit tier. Project onto a high plane.
                    float2 q=d.xz/max(.045,d.y+.055)*float2(.92,1.26);
                    float broad=noise(q*.66+12);
                    float shape=broad*.54+noise(q*1.9+5)*.27+noise(q*4.2)*.13+noise(q*9)*.06;
                    float alpha=smoothstep(.535,.59,shape)*smoothstep(.025,.12,d.y)
                        *(1-smoothstep(.34,.72,d.y));
                    half3 base=lerp(_Horizon.rgb,_Zenith.rgb,.47);
                    half3 top=lerp(_Cloud.rgb,half3(1.1,.95,.76),saturate(dot(sun.direction,d))*.55);
                    half3 bank=lerp(base,top,smoothstep(.58,.65,shape));
                    sky=lerp(sky,bank,alpha*_CloudLayers);
                }
                float dist=length(d-sun.direction);
                sky+=half3(1,.89,.68)*(exp(-dist*dist*28)*.13+(1-smoothstep(.006,.009,dist))*.8);
                [branch] if (_CHWeather.x > 0)
                {
                    // Two cool, stepped cloud decks. Break the silhouette with
                    // a slower layer above the wind-driven lower scud.
                    float2 plane = d.xz * 1.48 / max(.085, d.y + .13);
                    float2 drift = _CHRainField.zw * _Time.y * .0025;
                    float2 low = plane - drift;
                    float deck = noise(plane * .82 - drift * .45) * .52
                               + noise(low * 1.9 + 17) * .31 + noise(low * 4.6) * .17;
                    half3 clouds = lerp(half3(.039,.056,.084), half3(.085,.116,.155),
                        smoothstep(.34,.41,deck));
                    clouds = lerp(clouds, half3(.20,.247,.292), smoothstep(.55,.64,deck));
                    clouds = lerp(half3(.19,.24,.29), clouds, smoothstep(.02,.21,d.y));
                    sky = lerp(sky, clouds, _CHWeather.x);
                }
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
