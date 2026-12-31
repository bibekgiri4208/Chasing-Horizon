Shader "Chasing Horizon/Island foliage"
{
    Properties
    {
        _Grass ("Grass", Float) = 1
        [HideInInspector] _IslandNoise ("Variation", 2D) = "gray" {}
        [HideInInspector] _GroundLight ("Indirect light", 2D) = "black" {}
        [HideInInspector] _LightScale ("Light scale", Float) = 0
        _FoliageShadow ("Shade", Color) = (.12,.26,.2,1)
        _FoliageMid ("Midtone", Color) = (.34,.54,.21,1)
        _FoliageLight ("Sunlight", Color) = (.72,.78,.27,1)
        [HideInInspector] _Cull ("Two sided", Float) = 0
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
            #include "AlpineFoliage.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Grass, _Cull, _LightScale;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight;
            CBUFFER_END
            #include "IslandLight.hlsl"
            struct Attributes
            {
                float3 p:POSITION;
                float3 n:NORMAL;
                half4 tint:COLOR;
                float2 panel:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 ws:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tint:COLOR;
                half thin:TEXCOORD2;
                half3 slope:TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.ws=TransformObjectToWorld(v.p);
                o.pos=TransformWorldToHClip(o.ws);
                o.normal=TransformObjectToWorldNormal(v.n);
                o.tint=half4(SRGBToLinear(v.tint.rgb),v.tint.a);
                o.thin=_Grass>.5 ? saturate(v.p.y*2.45) : 1-smoothstep(.08,.90,v.panel.y);
                // Tuft transforms are already aligned with the terrain.
                o.slope=TransformObjectToWorldDir(float3(0,1,0));
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=SafeNormalize(i.normal)*IS_FRONT_VFACE(side,1,-1);
                Light sun=GetMainLight();
                half fade=GetMainLightShadowFade(i.ws);
                half shadow=1;
                [branch] if(fade<1)
                    shadow=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)),1,fade);
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos));
                half ndl=dot(n,sun.direction);
                half3 color=0, transmittance=0;
                if(_Grass>.5)
                {
                    half4 bounce=GroundLight(i.ws,i.slope,sun);
                    half3 fill=IslandFill(i.slope,bounce)*lerp(.22,1,ao.indirectAmbientOcclusion);
                    half key=MeadowKey(saturate(dot(i.slope,sun.direction)));
                    key=lerp(key,.22+.46*abs(ndl),.55*i.thin);
                    half3 light=fill+sun.color*(key*.48*shadow*ao.directAmbientOcclusion);
                    float2 p=i.ws.xz+float2(.27,.63)*i.ws.y;
                    half brush=IslandNoise(p*.12+17);
                    half warmth=smoothstep(.31,.65,IslandNoise(p*.025+brush*.31)*.78+brush*.22);
                    half3 pigment=i.tint.rgb*lerp(half3(.69,.85,1.03),half3(1.06,1,.88),warmth);
                    color=pigment*light*lerp(.53,1.09,i.thin);
                    transmittance=pigment;
                }
                else if(abs(i.tint.a-.251)<.003 || abs(i.tint.a-.690)<.003)
                {
                    half cover=1-i.thin;
                    color=AlpineFoliageBands(ndl-cover*.48,shadow,_FoliageShadow.rgb,
                        _FoliageMid.rgb,_FoliageLight.rgb);
                    color*=lerp(half3(.48,.57,.66),1,i.thin)*lerp(.78,1.04,saturate(n.y*.5+.5));
                    color*=lerp(.36,1,ao.indirectAmbientOcclusion);
                    transmittance=_FoliageLight.rgb;
                }
                else
                {
                    // Opaque wood: no transmitted light.
                    return half4(i.tint.rgb*(.39*ao.indirectAmbientOcclusion+
                        .75*smoothstep(-.15,.55,ndl)*shadow),1);
                }
                // Thin-leaf subsurface approximation. Wrapped diffuse light
                // and a forward lobe decay through dense crown interiors.
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                half through=LeafTransmission(ndl,sun.direction,view);
                half transmission=through*i.thin*i.thin*shadow*ao.directAmbientOcclusion;
                color+=transmittance*min(sun.color,1.5)*half3(.56,.48,.21)*transmission;
                return half4(color*MeadowSunlight(i.ws),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
