Shader "Chasing Horizon/Fuji Horizon"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Summer panorama", 2D) = "white" {}
        _Heading ("Heading in degrees", Float) = 196
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Panorama);
            SAMPLER(sampler_Panorama);
            CBUFFER_START(UnityPerMaterial)
                float _Heading;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.ray = positionOS;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                // The panorama covers 1.08 radians of elevation above -0.253.
                float u = .5 + atan2(ray.x, ray.z) / TWO_PI - _Heading / 360;
                float v = (asin(clamp(ray.y,-1,1)) + .253) / 1.08;
                float2 uv = float2(u, saturate(v));
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half3 color = SAMPLE_TEXTURE2D_GRAD(_Panorama,sampler_Panorama,uv,dx,dy).rgb;
                color = lerp(color,half3(.003,.014,.102),smoothstep(.87,1.08,v));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
