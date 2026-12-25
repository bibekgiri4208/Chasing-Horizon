Shader "Chasing Horizon/Alpine Instanced Forest"
{
    Properties
    {
        _BaseColor ("Forest pigment", Color) = (1,1,1,1)
        _TreeAtlas ("Original pine views and crown variants", 2D) = "white" {}
        [HideInInspector] _ForestBillboard ("Original-tree impostor", Float) = 0
        _ForestShadow ("Pine shadow", Color) = (.23,.34,.25,1)
        _ForestMid ("Pine midtone", Color) = (.43,.52,.29,1)
        _ForestLight ("Pine sunlight", Color) = (.68,.68,.33,1)
        [HideInInspector] _ForestHazeColor ("Shared atmospheric colour", Vector) = (.69,.79,.85,1)
        [HideInInspector] _ForestHazeDensity ("Shared atmospheric density", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ForestRange ("LOD range / blend widths", Vector) = (0,600,0,100)
        [HideInInspector] _ForestWindow ("Detailed / background window", Float) = 0
        [HideInInspector] _ForestCanopy ("Continuous canopy", Float) = 0
        [HideInInspector] _ForestShadeStrength ("Baked directional canopy shade", Float) = 1
        [HideInInspector] _ForestPaletteStrength ("Distant grove palette coverage", Range(0,1)) = .30
        [HideInInspector] _TougeToon ("Scene-local unified toon lighting", Range(0,1)) = 0
        [HideInInspector] _RoadsideDepth ("Roadside crown and depth separation", Range(0,1)) = 0
        [HideInInspector] _TerrainMinima ("Solid terrain occluders", 2D) = "black" {}
        [HideInInspector] _TerrainGrid ("Terrain origin, reciprocal spacing, clearance", Vector) = (0,0,0,0)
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
            float _ForestWindow, _ForestCanopy,_ForestBillboard;
            float _ForestShadeStrength;
            float _ForestPaletteStrength;
            float _TougeToon;
            float _RoadsideDepth;
            float4 _TerrainGrid;
        CBUFFER_END
        TEXTURE2D(_TreeAtlas); SAMPLER(sampler_TreeAtlas);
        TEXTURE2D(_TerrainMinima);
        float4 _TerrainMinima_TexelSize;
        float4 _TreeAtlas_TexelSize;
        float4 _AlpineWaterBounds;
        struct Attributes
        {
            float3 positionOS:POSITION;
            float3 normalOS:NORMAL;
            half4 color:COLOR;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS:SV_POSITION;
            float3 positionWS:TEXCOORD0;
            half3 normalWS:TEXCOORD1;
            half3 color:TEXCOORD2;
            float3 rootWS:TEXCOORD3;
            nointerpolation float lodSeed:TEXCOORD4;
            float4 atlasUV:TEXCOORD5;
            nointerpolation float atlasMix:TEXCOORD6;
            half canopyShade:TEXCOORD7;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        // At each slice, the entire camera-to-quad cone fits in the baked
        // footprint. Reject only when even its top edge is below solid ground.
        // This runs identically for all four vertices, including the depth pass.
        bool BehindRidge(float3 root, float height, float widthScale)
        {
            float3 ray = root + float3(0,1.145*height,0) - _WorldSpaceCameraPos;
            float reach = min(.85, _TerrainGrid.w / max(.01,.391*widthScale));
            bool hidden = false;
            [unroll] for (int i=1; i<=5; i++)
            {
                float3 p = _WorldSpaceCameraPos + ray*(reach*(i*.2));
                float2 cell = (p.xz + _TerrainGrid.xy)*_TerrainGrid.z;
                if (all(cell>=0) && all(cell<_TerrainMinima_TexelSize.zw))
                {
                    float ground = LOAD_TEXTURE2D(_TerrainMinima,int2(cell)).r;
                    hidden = hidden || (ground>0 && ground>p.y+.5);
                }
            }
            return hidden;
        }
        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output=(Varyings)0;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.rootWS=TransformObjectToWorld(float3(0,0,0));
            // Rotation, scale and height do not change with camera motion or
            // floating-origin shifts. Both LODs receive precisely the same seed.
            output.lodSeed=frac(abs(UNITY_MATRIX_M[0][0]*.1031+UNITY_MATRIX_M[1][1]*.11369+
                UNITY_MATRIX_M[2][0]*.13787+output.rootWS.y*.0871));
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
            if(_ForestCanopy>.5)
            {
                // Grow out of the terrain beneath overlapping impostors,
                // rather than reveal an elevated shell at a circular clip edge.
                float distance=length(output.positionWS-_WorldSpaceCameraPos);
                output.positionWS.y-=input.color.a*(1-smoothstep(80,130,distance));
            }
            if(_ForestBillboard>.5)
            {
                float4x4 model=GetObjectToWorldMatrix();
                float sx=length(float3(model[0][0],model[1][0],model[2][0]));
                float sy=length(float3(model[0][1],model[1][1],model[2][1]));
                float sz=length(float3(model[0][2],model[1][2],model[2][2]));
                if (_TerrainGrid.w>0 && BehindRidge(output.rootWS,sy,sz))
                {
                    output.positionCS=float4(0,0,2,1);
                    return output;
                }
                float3 away=output.rootWS-_WorldSpaceCameraPos;
                float3 right=normalize(cross(float3(0,1,0),float3(away.x,0,away.z)+float3(.00001,0,0)));
                output.positionWS=output.rootWS+right*input.positionOS.x*sz+float3(0,input.positionOS.y*sy,0);
                // The atlas contains original, world-lit artwork. Rotating the
                // view index by a random stem yaw rotates the BAKED SUN as well,
                // alternating whole yellow-lit and dark-green trees. Keep the
                // baked lighting world-aligned; crown variants supply shape
                // variation without randomly changing the light direction.
                float angle=atan2(-away.x,-away.z);
                float view=frac(angle/6.28318530718+1)*8;
                float first=floor(view),second=fmod(first+1,8);
                float variant=round(saturate((sx/max(.001,sy)-.78)/.36)*3);
                float2 cell=_TreeAtlas_TexelSize.zw/float2(8,4);
                float2 local=.5+saturate(input.uv)*(cell-1);
                output.atlasUV.xy=(float2(first,variant)*cell+local)*_TreeAtlas_TexelSize.xy;
                output.atlasUV.zw=(float2(second,variant)*cell+local)*_TreeAtlas_TexelSize.xy;
                output.atlasMix=frac(view);
            }
            output.positionCS=TransformWorldToHClip(output.positionWS);
            output.normalWS=TransformObjectToWorldNormal(input.normalOS);
            output.color=input.color.rgb*_BaseColor.rgb;
            output.canopyShade=input.color.b;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                output.color=SRGBToLinear(output.color);
            #endif
            return output;
        }
        half4 OriginalTree(Varyings input)
        {
            // Blend adjacent azimuths, never switch pictures abruptly.
            half4 a=SAMPLE_TEXTURE2D(_TreeAtlas,sampler_TreeAtlas,input.atlasUV.xy);
            half4 b=SAMPLE_TEXTURE2D(_TreeAtlas,sampler_TreeAtlas,input.atlasUV.zw);
            return lerp(a,b,input.atlasMix);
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
            if(_ForestCanopy>.5)
            {
                // A continuous opaque forest floor, never a moving screen-door.
                clip(distance-_ForestRange.x);
                clip(_ForestRange.y-distance);
            }
            else if(_ForestBillboard>.5)
            {
                // CPU-owned whole-tree hysteresis. No distance-driven
                // per-pixel mask and no oscillating near/far model swap.
                clip(_ForestRange.y-distance);
            }
            else
            {
                // Whole-tree complementary ownership, not per-pixel stippling.
                // A tree changes LOD once as the camera crosses the transition.
                clip(input.lodSeed-(1-fadeIn));
                clip(fadeOut-input.lodSeed-.000001);
            }
        }
        ENDHLSL
        Pass
        {
            Name "Instanced forest"
            Tags { "LightMode"="UniversalForwardOnly" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ ALPINE_FOREST_COVERAGE
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ForestClip(input);
                #if defined(ALPINE_FOREST_COVERAGE)
                    if(_ForestBillboard>.5)clip(OriginalTree(input).a-.5);
                    return half4(1,1,1,1);
                #endif
                if(_ForestBillboard>.5)
                {
                    half4 original=OriginalTree(input);
                    clip(original.a-.5);
                    half3 wetTint = lerp(half3(1,1,1), half3(.59,.71,.79), _CHWeather.z * _CHWetDetail.z);
                    float distance=length(input.rootWS-_WorldSpaceCameraPos);
                    half luma=dot(original.rgb,half3(.2126,.7152,.0722));
                    if(_TougeToon>.5)
                    {
                        // Preserve the atlas' lit/shadow planes instead of
                        // replacing every tree with one identical green fill.
                        half foliage=step(original.r*.9,original.g)*step(original.b*1.12,original.g);
                        half3 crown=lerp(_ForestShadow.rgb,_ForestMid.rgb,smoothstep(.07,.15,luma));
                        Light sun=GetMainLight();
                        half3 warmth=lerp(half3(1,1,1),sun.color/max(.001,max(sun.color.r,max(sun.color.g,sun.color.b))),.32);
                        crown=lerp(crown,_ForestLight.rgb*warmth,smoothstep(.23,.34,luma));
                        float grove=.5+.5*sin(input.rootWS.x*.011+sin(input.rootWS.z*.009)*2);
                        crown*=.88+grove*.20;
                        float crownY=frac(input.atlasUV.y*4);
                        crown=lerp(_ForestShadow.rgb,crown,smoothstep(.02,.25,crownY));
                        original.rgb=lerp(half3(.11,.070,.035),crown,foliage) * wetTint;
                        return half4(MoonPalette(original.rgb),original.a);
                    }
                    // Preserve ink/trunks and the original crown detail, but
                    // soften isolated bright/dark azimuths into one stand palette.
                    half foliage=step(original.r*.9,original.g)*step(original.b*1.12,original.g);
                    half3 common=lerp(_ForestShadow.rgb,_ForestMid.rgb,.72);
                    float palette=smoothstep(160,800,distance)*_ForestPaletteStrength;
                    // Scene-local palettes must also match the nearby mesh trees.
                    // The default Alpine strength (.30) keeps its original fade.
                    if(_ForestPaletteStrength>.8)palette=.94;
                    float blend=palette*foliage*smoothstep(.012,.06,luma);
                    original.rgb=lerp(original.rgb,common,blend);
                    float crownY=frac(input.atlasUV.y*4);
                    original.rgb*=lerp(.78,1,smoothstep(.25,.85,crownY));
                    if (_RoadsideDepth>.5)
                    {
                        // Keep Alpine's authored lit planes, but add continuous
                        // depth separation instead of changing whole-tree LODs.
                        float depth=smoothstep(35,175,distance);
                        half3 nearTint=half3(1.035,1.02,.96);
                        half3 farTint=half3(.84,.94,1.055);
                        original.rgb*=lerp(nearTint,farTint,depth);
                        float across=frac(input.atlasUV.x*8)*2-1;
                        original.rgb*=.94+.06*sqrt(saturate(1-across*across));
                        original.rgb=lerp(original.rgb,_ForestHazeColor.rgb,depth*.075);
                    }
                    float air=1-exp(-max(0,length(input.positionWS-_WorldSpaceCameraPos)-200)*_ForestHazeDensity*.7);
                    luma=dot(original.rgb,half3(.2126,.7152,.0722));
                    original.rgb=lerp(original.rgb,luma.xxx,air*.55);
                    original.rgb=lerp(original.rgb,_ForestHazeColor.rgb,air*.30);
                    original.rgb = MoonPalette(original.rgb * wetTint);
                    return original;
                }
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
                        result=lerp(_ForestShadow.rgb,_ForestMid.rgb,saturate(.67+key*.10));
                    result*=.94+saturate(input.color.g*2)*.08;
                }
                else result=input.color*lerp(half3(.46,.52,.49),half3(1.04,1,.87),saturate(key)*shadow);
                if(_ForestCanopy>.5)result*=1-saturate(input.canopyShade)*_ForestShadeStrength;
                // Match the air's colour and soften forest contrast BEFORE the
                // shared depth-aware fog composite. No hard dark horizon band.
                float aerial=1-exp(-max(0,length(input.positionWS-_WorldSpaceCameraPos)-200)*_ForestHazeDensity*.7);
                half luma=dot(result,half3(.2126,.7152,.0722));
                result=lerp(result,luma.xxx,aerial*.55);
                result=lerp(result,_ForestHazeColor.rgb,aerial*.30);
                return half4(MoonPalette(WetVegetation(result, normalize(input.normalWS), input.positionWS)),1);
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
            half4 Depth(Varyings input):SV_Target
            {
                ForestClip(input);
                if(_ForestBillboard>.5)clip(OriginalTree(input).a-.5);
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
