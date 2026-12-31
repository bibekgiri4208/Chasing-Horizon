Shader "Chasing Horizon/Island tree"
{
    Properties
    {
        _Sprig ("Leaf and blossom coverage", 2D) = "white" {}
        _Cherry ("Full bloom", Float) = 0
        [HideInInspector] _GroundLight ("Indirect light", 2D) = "black" {}
        [HideInInspector] _LightScale ("Light scale", Float) = 0
        _Shade ("Shaded leaves", Color) = (.10,.26,.19,1)
        _Green ("Leaves", Color) = (.32,.56,.21,1)
        _Light ("Sunlit leaves", Color) = (.68,.79,.28,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Sprig); SAMPLER(sampler_Sprig);
        CBUFFER_START(UnityPerMaterial)
            half4 _Shade, _Green, _Light;
            half _Cherry;
            float _LightScale;
        CBUFFER_END
        #include "IslandLight.hlsl"
        float3 _LightDirection;
        struct A
        {
            float3 p:POSITION;
            float3 n:NORMAL;
            float2 uv:TEXCOORD0;
            half4 tag:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct V
        {
            float4 pos:SV_POSITION;
            float3 ws:TEXCOORD0;
            half3 n:TEXCOORD1;
            float2 uv:TEXCOORD2;
            half3 tag:TEXCOORD3;
        };
        V Vert(A i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            V o;
            o.ws=TransformObjectToWorld(i.p);
            o.pos=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.n);
            o.uv=i.uv;
            float3 root=TransformObjectToWorld(float3(0,0,0));
            o.tag=half3(i.tag.rg,frac(dot(root.xz,float2(.173,.421))));
            return o;
        }
        V Caster(A i)
        {
            V o=Vert(i);
            float3 n=dot(o.n,_LightDirection)<0 ? -o.n : o.n;
            o.pos=TransformWorldToHClip(ApplyShadowBias(o.ws,n,_LightDirection));
            o.pos=ApplyShadowClamping(o.pos);
            return o;
        }
        half3 Coverage(V i)
        {
            if(abs(i.tag.x-.251)>.01) return half3(.65,step(.7,i.tag.x),step(.9,i.tag.x));
            half4 leaf=SAMPLE_TEXTURE2D(_Sprig,sampler_Sprig,i.uv);
            clip(leaf.a-.38);
            return leaf.rgb;
        }
        half4 Depth(V i):SV_Target
        {
            Coverage(i);
            return 0;
        }
        half4 Normals(V i):SV_Target
        {
            Coverage(i);
            // Two-sided sprays need camera-facing normals for contact AO.
            half3 n=SafeNormalize(i.n);
            if(i.tag.x>.1 && dot(n,GetWorldSpaceViewDir(i.ws))<0) n=-n;
            return half4(n,0);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            half4 Frag(V i):SV_Target
            {
                half3 marks=Coverage(i);
                marks.g=max(marks.g,_Cherry);
                Light sun=GetMainLight();
                half fade=GetMainLightShadowFade(i.ws);
                half shadow=1;
                [branch] if(fade<1) shadow=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)),1,fade);
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos));
                half3 n=SafeNormalize(i.n);
                half facing=dot(n,sun.direction);
                half3 direct=sun.color*(shadow*ao.directAmbientOcclusion*.49);
                half4 bounce=GroundLight(i.ws,n,sun);
                half ambient=ao.indirectAmbientOcclusion*(1-.32*bounce.a*(1-i.tag.y));
                if(i.tag.x<.1)
                {
                    half3 bark=half3(.17,.079,.045);
                    return half4(bark*(IslandFill(n,bounce)*ambient+direct*
                        (.52*saturate(facing)+.48*smoothstep(.1,.27,facing))),1);
                }
                // Each shoot has outward-facing normals shared by both sides.
                // Only the sun and its shadow map determine the key light.
                half exposure=i.tag.y;
                half key=smoothstep(-.24,.27,facing);
                half lit=smoothstep(.42,.81,facing);
                half3 diffuse=lerp(_Green.rgb,_Light.rgb,lit);
                half3 fill=lerp(_Shade.rgb,_Green.rgb*.56,exposure);
                half3 petal=lerp(half3(.89,.28,.47),half3(1,.72,.78),lit);
                diffuse=lerp(diffuse,petal,marks.g);
                fill=lerp(fill,lerp(half3(.23,.039,.115),half3(.43,.116,.212),exposure),marks.g);
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                half through=LeafTransmission(facing,sun.direction,view)*exposure;
                half3 transmitted=lerp(half3(.63,.83,.21),half3(1,.54,.68),marks.g);
                fill=fill*half3(.82,.91,1.06)+bounce.rgb*diffuse*(.39-.29*n.y);
                half3 color=fill*lerp(ambient,1,.16*exposure)+direct*
                    (diffuse*key*(.41+.39*lit)+transmitted*through*(.17+.21*marks.r));
                half3 tint=lerp(half3(.76,.93,1.04),half3(1.22,1.07,.83),i.tag.z);
                color*=lerp(tint,lerp(half3(.95,.78,.94),half3(1.06,1.22,1.14),i.tag.z),marks.g);
                color*=1+half3(.18,.055,-.11)*(exposure-.5)*(1-marks.g);
                color*=lerp(.72,1,exposure)*(.45+.93*marks.r);
                color=lerp(color,half3(1,.56,.09)*(.35*ambient+.65*direct),marks.b);
                return half4(color,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Caster
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
