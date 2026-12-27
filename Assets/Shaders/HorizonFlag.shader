Shader "Chasing Horizon/Horizon Flag"
{
    Properties
    {
        [NoScaleOffset] _Wordmark ("White print", 2D) = "black" {}
        _ShadowStrength ("Cel fold shadow", Range(0,.5)) = .28
        _HighlightStrength ("Cel fold highlight", Range(0,.25)) = .10
        _OutlineColor ("Toon outline colour", Color) = (.11,.075,.13,1)
        _OutlineWidth ("Toon outline width (1080p pixels)", Range(0,3)) = 1.3
        _OutlineStrength ("Toon outline strength", Range(0,1)) = 1
        [HideInInspector] _WeatherTime ("Weather preview time (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ScreenStyle.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _WeatherTime;
            half _ShadowStrength, _HighlightStrength;
            half4 _OutlineColor;
            float _OutlineWidth;
            half _OutlineStrength;
        CBUFFER_END

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fold : TEXCOORD2;
            half3 fabric : COLOR;
        };

        // The ties at u=0 stay pinned. The long swell and shorter ripples
        // travel out to the fly, carrying the print with the cloth.
        Varyings Vert(float3 p : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
        {
            float t = (_WeatherTime >= 0 ? _WeatherTime : _Time.y) + GetObjectToWorldMatrix()._m03;
            float u = uv.x;
            float phase = 7.8*u - 3.9*t + .85*uv.y + .45*sin(1.3*t);
            float ripple = 16*u - 6.7*t - 1.6*uv.y;
            float2 wave, slope;
            sincos(float2(phase,ripple),wave,slope);
            float billow = dot(wave,float2(.137,.038));
            p.z += u*billow;
            p.y += u*(-.059 + .065*sin(phase-.9) + .021*u*wave.y);
            p.x -= .038*u*u*(1-.5*wave.x);

            // Smooth normals from the depth gradients of the 2.16 x 1.08 sheet.
            float dx = (billow + u*dot(slope,float2(.137*7.8,.038*16))) / 2.16;
            float dy = u*dot(slope,float2(.137*.85,-.038*1.6)) / 1.08;
            Varyings o;
            o.positionCS = TransformObjectToHClip(p);
            o.normalWS = TransformObjectToWorldNormal(float3(dx,dy,-1));
            o.uv = uv;
            o.fabric = SRGBToLinear(color.rgb);
            o.fold = .94 + .27*dx - .17*wave.x*u;
            return o;
        }

        half Depth(Varyings input) : SV_Target { return input.positionCS.z; }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_Wordmark); SAMPLER(sampler_Wordmark);

            half4 Frag(Varyings input, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv = input.uv;
                float2 printUV = float2(IS_FRONT_VFACE(side,uv.x,1-uv.x),uv.y);
                half ink = SAMPLE_TEXTURE2D(_Wordmark,sampler_Wordmark,printUV).r;
                // Three painted values instead of a smooth fabric gradient.
                // Only feather the band transitions enough to prevent shimmer.
                float feather = max(.009,fwidth(input.fold)*.75);
                half mid = smoothstep(.87-feather,.87+feather,input.fold);
                half light = smoothstep(1.055-feather,1.055+feather,input.fold);
                half shade = lerp(1-_ShadowStrength,1,mid)+light*_HighlightStrength;
                half3 cloth = input.fabric*shade;

                float hemWidth = max(.001,fwidth(uv.x));
                half hem = 1-smoothstep(.047-hemWidth,.047+hemWidth,uv.x);
                cloth *= lerp(1,.72h,hem);

                // A solid, narrow ink contour around the cloth only. Its UV
                // border follows the same animated sheet on both sides.
                float2 pixelWidth = max(fwidth(uv),.00001);
                float2 edgePixels = min(uv,1-uv)/pixelWidth;
                float scale = CHRenderPixelsPerReferencePixel();
                float edgeWidth = _OutlineWidth*scale;
                float featherWidth = max(.05,.35*scale);
                half edge = (1-smoothstep(max(0,edgeWidth-featherWidth),edgeWidth+featherWidth,
                    min(edgePixels.x,edgePixels.y)))*step(.001,edgeWidth);
                cloth = lerp(cloth,_OutlineColor.rgb,edge*_OutlineStrength*_OutlineColor.a);

                // Keep the white lettering crisp across both red shade bands.
                half3 print = lerp(.94h,1.0h,mid);
                return half4(lerp(cloth,print,ink),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 Normals(Varyings input, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(input.normalWS) * IS_FRONT_VFACE(side,1,-1);
                return half4(PackNormalWSToTexture(n),0);
            }
            ENDHLSL
        }
    }
}
