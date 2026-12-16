Shader "Chasing Horizon/Alpine Instanced Forest"
{
    Properties
    {
        _BaseColor ("Forest pigment", Color) = (1,1,1,1)
        _ForestShadow ("Pine shadow", Color) = (.23,.34,.25,1)
        _ForestMid ("Pine midtone", Color) = (.43,.52,.29,1)
        _ForestLight ("Pine sunlight", Color) = (.68,.68,.33,1)
        [HideInInspector] _ForestHazeColor ("Shared atmospheric colour", Vector) = (.69,.79,.85,1)
        [HideInInspector] _ForestHazeDensity ("Shared atmospheric density", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ForestRange ("LOD range / blend widths", Vector) = (0,600,0,100)
        [HideInInspector] _ForestWindow ("Detailed / background window", Float) = 0
        [HideInInspector] _ForestCanopy ("Continuous canopy", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ForestShadow,_ForestMid,_ForestLight,_ForestHazeColor;
            float _ForestHazeDensity;
            float4 _ForestRange;
            float _ForestWindow, _ForestCanopy;
        CBUFFER_END
        float4 _AlpineWaterBounds;
        struct Attributes
        {
            float3 positionOS:POSITION;
            float3 normalOS:NORMAL;
            half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS:SV_POSITION;
            float3 positionWS:TEXCOORD0;
            half3 normalWS:TEXCOORD1;
            half3 color:TEXCOORD2;
            float3 rootWS:TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output=(Varyings)0;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.rootWS=TransformObjectToWorld(float3(0,0,0));
            if(_ForestCanopy<.5)
            {
                float d=length(output.rootWS-_WorldSpaceCameraPos);
                float inside=min(min(output.rootWS.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-output.rootWS.x),
                    min(output.rootWS.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-output.rootWS.z));
                if(d<_ForestRange.x||d>=_ForestRange.y||(_ForestWindow>.5&&inside<0)||(_ForestWindow<-.5&&inside>=0))
                {
                    output.positionCS=float4(0,0,2,1);
                    return output;
                }
            }
            output.positionWS=TransformObjectToWorld(input.positionOS);
            output.positionCS=TransformWorldToHClip(output.positionWS);
            output.normalWS=TransformObjectToWorldNormal(input.normalOS);
            output.color=input.color.rgb*_BaseColor.rgb;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                output.color=SRGBToLinear(output.color);
            #endif
            return output;
        }
        void ForestClip(Varyings input)
        {
            float3 anchor=lerp(input.rootWS,input.positionWS,_ForestCanopy);
            float inside=min(min(anchor.x-_AlpineWaterBounds.x,_AlpineWaterBounds.z-anchor.x),
                min(anchor.z-_AlpineWaterBounds.y,_AlpineWaterBounds.w-anchor.z));
            if(_ForestWindow>0.5)clip(inside);
            if(_ForestWindow<-.5)clip(-inside);
            float distance=length(anchor-_WorldSpaceCameraPos);
            float fadeIn=_ForestRange.z>.01?saturate((distance-_ForestRange.x)/_ForestRange.z):1;
            float fadeOut=saturate((_ForestRange.y-distance)/max(1,_ForestRange.w));
            // Spatially stable ordered coverage: no blended alpha sorting,
            // texture atlas, per-frame sparkle or temporal history.
            float dither=frac(52.9829189*frac(dot(floor(input.positionCS.xy),float2(.06711056,.00583715))));
            clip(fadeIn*fadeOut-dither-.0001);
        }
        ENDHLSL
        Pass
        {
            Name "Instanced forest"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ForestClip(input);
                if(max(input.color.r,max(input.color.g,input.color.b))<.012)
                    return half4(input.color*.8,1); // Shared near-tree branch ink.
                Light sun=GetMainLight();
                half fade=GetMainLightShadowFade(input.positionWS);
                half shadow=1;
                [branch] if(fade<1)
                {
                    sun=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                    shadow=lerp(sun.shadowAttenuation,1,fade);
                }
                half key=dot(normalize(input.normalWS),sun.direction);
                bool needles=input.color.g>input.color.r*.96&&input.color.g>input.color.b*1.16;
                half3 result;
                if(needles)
                {
                    half mid=smoothstep(-.08,.02,key),lit=smoothstep(.42,.50,key)*shadow;
                    result=lerp(lerp(_ForestShadow.rgb,_ForestMid.rgb,mid),_ForestLight.rgb,lit);
                    if(_ForestCanopy>.5)
                        result=lerp(_ForestShadow.rgb,_ForestMid.rgb,saturate(.48+key*.22));
                    result*=.94+saturate(input.color.g*2)*.08;
                }
                else result=input.color*lerp(half3(.46,.52,.49),half3(1.04,1,.87),saturate(key)*shadow);
                // Match the air's colour and soften forest contrast BEFORE the
                // shared depth-aware fog composite. No hard dark horizon band.
                float aerial=1-exp(-max(0,length(input.positionWS-_WorldSpaceCameraPos)-200)*_ForestHazeDensity*.7);
                half luma=dot(result,half3(.2126,.7152,.0722));
                result=lerp(result,luma.xxx,aerial*.55);
                result=lerp(result,_ForestHazeColor.rgb,aerial*.30);
                return half4(result,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "Forest depth"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half4 Depth(Varyings input):SV_Target { ForestClip(input);return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
