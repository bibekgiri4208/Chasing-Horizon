Shader "Chasing Horizon/Touge Lake"
{
    Properties
    {
        [HideInInspector] _WaterTimeOverride ("Preview time", Float) = -1
        [PerRendererData] _DistantWater ("Distant tile", Float) = 0
        [PerRendererData] _HillNear ("Woodland spurs", 2D) = "black" {}
        [PerRendererData] _HillMiddle ("Terraced forest", 2D) = "black" {}
        [PerRendererData] _HillFar ("Cedar heights", 2D) = "black" {}
    }
    SubShader
    {
        // This lake has no underwater gameplay. Baked depth supplies the
        // shallows, so the valley march can stop at the actual water surface.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TougeLake.hlsl"
            #include "NightLighting.hlsl"
            float4 _AlpineWaterBounds;
            float _WaterTimeOverride, _DistantWater;
            struct V { float4 position : SV_POSITION; float3 ws : TEXCOORD0; float depth : TEXCOORD1; };
            V Vert(float3 position : POSITION, half4 color : COLOR)
            {
                V o;
                o.ws = TransformObjectToWorld(position);
                o.depth = color.r * 8;
                o.position = TransformWorldToHClip(o.ws);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float2 edge = min(i.ws.xz - _AlpineWaterBounds.xy, _AlpineWaterBounds.zw - i.ws.xz);
                clip(min(edge.x, edge.y) * (_DistantWater > .5 ? -1 : 1));
                half4 lake = PaintedLake(i.ws, i.depth, _WaterTimeOverride >= 0 ? _WaterTimeOverride : _Time.y);
                lake.rgb = MoonPalette(lake.rgb);
                return lake;
            }
            ENDHLSL
        }
    }
}
