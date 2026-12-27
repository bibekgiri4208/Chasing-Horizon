Shader "Chasing Horizon/Car Panel Ink"
{
    Properties
    {
        _BaseColor ("Panel ink", Color) = (.008,.012,.010,1)
        _LineWidth ("Legacy inner lines (0 = off)", Range(0,3)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" "MenuPetalContact"="Ignore" }
        Pass
        {
            Name "Body creases and palette seams"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ScreenStyle.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _LineWidth;
            CBUFFER_END
            struct A
            {
                float3 p:POSITION;
                float3 other:TEXCOORD0;
                float3 faceA:TEXCOORD1;
                float3 faceB:TEXCOORD2;
                float2 edge:TEXCOORD3;
            };
            struct V { float4 p:SV_POSITION; float2 edge:TEXCOORD0; half visible:TEXCOORD1; half fog:TEXCOORD2; };
            V Vert(A i)
            {
                V o;
                // Body form is now described by the car surface shader.
                // Keep old mesh references for kit compatibility, but submit
                // no rasterized strokes when the shared material is disabled.
                if (_LineWidth <= 0)
                {
                    o = (V)0;
                    o.p = float4(0,0,0,1);
                    return o;
                }
                float3 ws=TransformObjectToWorld(i.p);
                float3 other=TransformObjectToWorld(i.other);
                float3 nA=TransformObjectToWorldNormal(i.faceA);
                float3 nB=TransformObjectToWorldNormal(i.faceB);
                float3 view=GetWorldSpaceNormalizeViewDir(ws);
                // Back-facing creases must not show through the body or glass.
                o.visible=max(dot(nA,view),dot(nB,view));
                // A sub-millimetre lift avoids z-fighting on flat panel paint.
                // Hidden panels remain occluded by the car's real depth.
                float4 p=TransformWorldToHClip(ws+view*.0007);
                float4 q=TransformWorldToHClip(other+GetWorldSpaceNormalizeViewDir(other)*.0007);
                float2 direction=(q.xy/max(q.w,.001)-p.xy/max(p.w,.001))*_ScaledScreenParams.xy;
                direction=normalize(direction+float2(.00001,0))*i.edge.x;
                float2 across=float2(-direction.y,direction.x);
                // Screen-space width, independent of FBX scale and camera distance.
                // Fade very distant cars instead of leaving floating black pixels.
                float fade=1-smoothstep(35,85,distance(ws,_WorldSpaceCameraPos));
                // The extra pixel is raster coverage, not part of the line.
                p.xy+=across*i.edge.y*(_LineWidth*CHDisplayScale()+1)*fade/_ScreenParams.xy*p.w;
                o.p=p; o.edge=float2(i.edge.y,fade); o.fog=ComputeFogFactor(p.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                clip(_LineWidth-.001);
                clip(i.visible-.025);
                clip(i.edge.y-.02);
                half coverage=saturate((1-abs(i.edge.x))/max(fwidth(i.edge.x),.001));
                // Alpha-to-coverage is not reliable across every URP quality tier.
                // Blend an antialiased fringe with the body underneath instead.
                return half4(MixFog(_BaseColor.rgb,i.fog),coverage);
            }
            ENDHLSL
            Blend SrcAlpha OneMinusSrcAlpha
        }
    }
}
