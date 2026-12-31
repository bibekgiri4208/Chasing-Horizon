Shader "Chasing Horizon/Harbour Joinery"
{
    Properties
    {
        [HideInInspector] _Shelter("Contact shade", 3D) = "black" {}
        [HideInInspector] _ShelterOrigin("Origin", Vector) = (0,0,0,0)
        [HideInInspector] _ShelterScale("Scale", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/LandscapeWeather.hlsl"
            TEXTURE3D(_Shelter); SAMPLER(sampler_Shelter);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShelterOrigin, _ShelterScale;
            CBUFFER_END

            struct Input
            {
                float3 p:POSITION;
                half3 n:NORMAL;
                half4 color:COLOR;
                float2 panel:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 p:SV_POSITION;
                float3 ws:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 color:COLOR;
                float2 panel:TEXCOORD2;
            };
            V Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                o.ws=TransformObjectToWorld(v.p);
                o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.n);
                o.color=half4(SRGBToLinear(v.color.rgb),v.color.a);
                o.panel=v.panel;
                return o;
            }
            half4 Frag(V i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1);
                float3 eye=_WorldSpaceCameraPos-i.ws;
                float range=length(eye);
                half3 view=eye/max(.001,range);
                Light key=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half shadow=lerp(key.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                half ndl=dot(n,key.direction);
                float3 probe=(i.ws+n*.58+float3(0,.17,0)-_ShelterOrigin.xyz)*_ShelterScale.xyz;
                half enclosed=SAMPLE_TEXTURE3D_LOD(_Shelter,sampler_Shelter,probe,0).r;
                half contact=1-saturate((enclosed-.12)*1.14);
                half ambient=lerp(.37,1.,contact)*lerp(.18,1.,ao.indirectAmbientOcclusion);
                half band=.16*smoothstep(-.13,-.025,ndl)+.47*smoothstep(.075,.16,ndl)+.37*smoothstep(.52,.61,ndl);
                half3 sky=lerp(half3(.145,.123,.134),half3(.48,.61,.86),n.y*.5+.5);
                sky*=lerp(half3(.69,.78,1.02),half3(1.1,1.05,1.),smoothstep(-.42,.35,ndl));
                half keyBand=lerp(shadow,smoothstep(.23,.65,shadow),.61);
                half3 direct=half3(1.04,.87,.63)*lerp(saturate(ndl),band,.86)*keyBand*ao.directAmbientOcclusion;
                half3 light=sky*ambient+direct*LandscapeCloudLight(i.ws,_Time.y)*lerp(.68,1.,contact);
                // Warm pavement bounce into the cool shadow band.
                light+=half3(.085,.045,.023)*(1-saturate(n.y))*ambient*saturate((9-i.ws.y)*.19);
                light*=lerp(.08,1.,saturate(key.color*.9));
                half3 base=i.color.rgb;
                uint finish=(uint)round(i.color.a*255);
                float2 d=max(fwidth(i.panel),.00001);
                float2 inside=1-abs(i.panel);
                float2 pixels=inside/d;
                float rim=min(pixels.x,pixels.y);
                half close=1-smoothstep(22,65,range);
                // The panel coordinates belong to each physical face. Suppress
                // interior strokes on continuous stucco and curved mouldings.
                half ink=(1-smoothstep(.18,1.38,rim))*smoothstep(3,8,2/max(d.x,d.y))*close;
                half3 result=base*light;
                if(finish==254 || finish==248) // limewash / cut stone
                {
                    half variation=LandscapeWeatherNoise((i.ws.xz+i.ws.y*.87)*2.5);
                    result*=.97+.06*variation;
                    ink*=finish==254 ? .0 : .31;
                }
                if(finish==253) // brushed cedar, grain follows the longer axis
                {
                    float t=d.x>d.y ? i.panel.x : i.panel.y;
                    half grain=sin(22*t+1.4*sin(i.ws.y*2+i.ws.x))+sin(46*t+.5*sin(i.ws.z*3));
                    result*=1+.033*grain*(1-smoothstep(.02,.095,max(d.x,d.y)));
                    ink*=.59;
                }
                if(finish==252) // sky, horizon, and a soft room-side shadow at the frame
                {
                    half3 r=reflect(-view,n);
                    half skyBand=smoothstep(-.08,.32,r.y);
                    half3 glass=lerp(base*.52,half3(.27,.54,.72),skyBand);
                    // Streaks move across adjacent panes as a single reflection.
                    float t=r.y+.51*(r.z*n.x-r.x*n.z);
                    half ribbon=smoothstep(.08,.092,t)-smoothstep(.141,.16,t);
                    ribbon+=.6*(smoothstep(.169,.175,t)-smoothstep(.187,.195,t));
                    glass+=half3(.092,.114,.129)*ribbon;
                    half rebate=smoothstep(0,.32,min(inside.x,inside.y));
                    result=(glass*(.58+.39*keyBand)+base*light*.26)*(.53+.47*rebate)*lerp(.56,1.,ambient);
                    result+=half3(.14,.19,.21)*Pow4(1-saturate(dot(view,n)));
                    result*=lerp(.13,1.,saturate(key.color*.9));
                }
                if(finish==251) // individual leaves and petals
                {
                    result=base*(light+.14*saturate(-ndl)+.055);
                    ink=0;
                }
                if(finish==250) // ceramic caps and folded metal
                {
                    half spec=saturate(dot(n,SafeNormalize(view+key.direction)));
                    result+=.12*smoothstep(.94,.965,spec)*shadow*ambient;
                    ink*=.24;
                }
                if(finish==249) result+=base*.55;
                return half4(lerp(result,half3(.006,.009,.017),ink*.79),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
