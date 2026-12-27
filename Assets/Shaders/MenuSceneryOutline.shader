Shader "Chasing Horizon/Menu Scenery Outline"
{
    Properties
    {
        _InkColor ("Prop ink", Color) = (.012,.020,.025,.95)
        _HillInkColor ("Distant hill ink", Color) = (.08,.16,.20,.85)
        _PropPixels ("Tree/house outline (1080p pixels)", Range(.5,4)) = 2.2
        _HillPixels ("Hill outline (1080p pixels)", Range(.5,2.5)) = 1.2
        [HideInInspector] _TreeInkReach ("Course tree ink fade distance", Float) = 0
        [HideInInspector] _PropHull ("Hard surface silhouette", Float) = 0
        [HideInInspector] _VergeLamp ("Touge verge lamp", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" }
        Pass
        {
            Name "Batched scenery ink hull"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Front
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ScreenStyle.hlsl"
            #include "NightLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _InkColor, _HillInkColor;
                float _PropPixels, _HillPixels, _TreeInkReach, _PropHull, _VergeLamp;
            CBUFFER_END
            #if defined(UNITY_INSTANCING_ENABLED)
                UNITY_INSTANCING_BUFFER_START(InkStyle)
                    UNITY_DEFINE_INSTANCED_PROP(float, _PropPixels)
                    UNITY_DEFINE_INSTANCED_PROP(float, _TreeInkReach)
                    UNITY_DEFINE_INSTANCED_PROP(float, _PropHull)
                    UNITY_DEFINE_INSTANCED_PROP(float, _VergeLamp)
                UNITY_INSTANCING_BUFFER_END(InkStyle)
                #define _PropPixels UNITY_ACCESS_INSTANCED_PROP(InkStyle, _PropPixels)
                #define _TreeInkReach UNITY_ACCESS_INSTANCED_PROP(InkStyle, _TreeInkReach)
                #define _PropHull UNITY_ACCESS_INSTANCED_PROP(InkStyle, _PropHull)
                #define _VergeLamp UNITY_ACCESS_INSTANCED_PROP(InkStyle, _VergeLamp)
            #endif
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 style : COLOR;
                float2 joinMask : TEXCOORD0;
                float3 hullNormal : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 ink : COLOR;
                float lampDepth : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                float3 normal = TransformObjectToWorldNormal(_PropHull > 0 ? input.hullNormal : input.normalOS);
                float4 clip = TransformWorldToHClip(world);
                float4 direction = mul(UNITY_MATRIX_VP,float4(normal,0));
                float w = max(.001,abs(clip.w));
                // Perspective-correct projected width, including off-centre
                // trees. Extrude in 3D, not just clip XY: back faces stay behind
                // the original open hill surfaces rather than blackening them.
                float2 pixelsPerMetre = (direction.xy*clip.w-clip.xy*direction.w) /
                    (w*w) * _ScreenParams.xy*.5;
                // The course draws the original colour mesh again for ink;
                // only the combined menu hull stores style IDs in RGB.
                float hill = _TreeInkReach > 0 ? 0 : input.style.r;
                float width = _TreeInkReach > 0 ? _PropPixels : lerp(_PropPixels,_HillPixels,hill)*input.style.g;
                // Close trees use the parking-lot line weight. Taper the line
                // before small crowns merge into black silhouettes on the pass.
                float strength = _TreeInkReach > 0 ?
                    1-smoothstep(_TreeInkReach*.2,_TreeInkReach,distance(world,_WorldSpaceCameraPos)) : 1;
                if (_TreeInkReach > 0 && _PropHull == 0) strength *= 1-smoothstep(.02,.6,input.joinMask.x);
                width *= strength * CHDisplayScale();
                float eyeDepth = max(.01,-TransformWorldToView(world).z);
                float metresPerPixel = 2*lerp(eyeDepth,1,unity_OrthoParams.w) /
                    max(1,_ScreenParams.y*abs(UNITY_MATRIX_P._m11));
                float extrusion = min(width/max(.001,length(pixelsPerMetre)),metresPerPixel*width*4);
                if (_PropHull > 0) extrusion = min(extrusion,min(.044,metresPerPixel*width*1.35));
                float3 away = -GetWorldSpaceNormalizeViewDir(world);
                world += normal*extrusion + away*max(.0003,eyeDepth*.00001+_PropHull*extrusion);
                output.positionCS = TransformWorldToHClip(world);
                float depth = distance(world,_WorldSpaceCameraPos);
                output.lampDepth = _VergeLamp > .5 ? depth : 0;
                float fade = lerp(1-smoothstep(100,240,depth),
                    lerp(.9,.35,smoothstep(200,2200,depth)),hill);
                output.ink = lerp(_InkColor,_HillInkColor,hill);
                output.ink.a *= fade * strength;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // Do not let fully faded geometry write invisible depth.
                clip(input.ink.a-.005h);
                if (input.lampDepth > 0) ClipVergeLamp(input.positionCS.xy,input.lampDepth);
                return input.ink;
            }
            ENDHLSL
        }
    }
}
