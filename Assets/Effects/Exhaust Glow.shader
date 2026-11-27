Shader "Chasing Horizon/Exhaust Glow"
{
    Properties
    {
        [PerRendererData] _FlameMode ("Tailpipe Flame", Float) = 0
        [PerRendererData] _FlameShape ("Length / Width / Opacity / Seed", Vector) = (.24, .18, 1, 0)
        [PerRendererData] _BurstAge ("Burst Age", Float) = 0
        [PerRendererData] _BurstAxis ("Travel Direction / Flash", Vector) = (0, 0, -1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FlameMode;
                float4 _FlameShape;
                float _BurstAge;
                float4 _BurstAxis;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 position = TransformObjectToWorld(v.positionOS);
                if (_FlameMode > .5)
                {
                    float3 center = TransformObjectToWorld(float3(0, 0, 0));
                    float3 up = TransformObjectToWorldDir(float3(0, 1, 0));
                    float3 view = GetWorldSpaceNormalizeViewDir(center);
                    float3 projected = _BurstAxis.xyz - view * dot(_BurstAxis.xyz, view);
                    float3 fallback = up - view * dot(up, view);
                    float directionality = saturate(length(projected) * 2);
                    float3 along = dot(projected, projected) > .001 ? normalize(projected)
                        : dot(fallback, fallback) > .001 ? normalize(fallback)
                        : TransformObjectToWorldDir(float3(1, 0, 0));
                    float3 across = normalize(cross(view, along));
                    float lengthOnScreen = lerp(_FlameShape.y, _FlameShape.x, directionality);
                    float2 offset = (v.uv - .5) * float2(lengthOnScreen, _FlameShape.y);
                    position = center + along * offset.x + across * offset.y;
                }
                o.positionCS = TransformWorldToHClip(position);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            // A tapered ribbon with a bent belly and a hook that rolls back near the tip.
            float Tongue(float2 p, float2 root, float angle, float reach, float width, float curl)
            {
                float2 axis = float2(cos(angle), sin(angle));
                float2 q = p - root;
                float along = dot(q, axis);
                float t = saturate(along / reach);
                float bend = curl * (1.6 * t - 2.2 * t * t)
                    + .10 * (saturate((t - .48) * 3) - saturate((t - .73) * 4));
                float ribbon = width * (1 - t) * lerp(.58, 1.38, smoothstep(0, .23, t));
                return min(ribbon - abs(dot(q, float2(-axis.y, axis.x)) - bend),
                    min(along * 1.8, (reach - along) * .74));
            }

            half EdgeMask(float edge, float threshold)
            {
                float aa = clamp(fwidth(edge) * .55, .012, .12);
                return smoothstep(threshold - aa, threshold + aa, edge);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                if (_FlameMode > .5)
                {
                    float age = _BurstAge;
                    float seed = _FlameShape.w;
                    float roll = sin(seed * 3.17 + age * 5.2);
                    float side = sin(seed * 5.62) > 0 ? 1 : -1;
                    float peel = smoothstep(.22, .87, age);
                    float edgeFade = 1 - smoothstep(.88, 1, max(abs(p.x), abs(p.y)));

                    if (_BurstAxis.w > .5)
                    {
                        float pilot = max(Tongue(p, float2(-.78, 0), .15 + .26 * roll, 1.55, .58, .36 * side),
                            Tongue(p, float2(-.50, .04), -.80, 1.05, .36, -.32));
                        half alpha = EdgeMask(pilot, 0) * edgeFade * _FlameShape.z * .88h;
                        half3 violet = lerp(half3(.22h, .055h, 1.15h), half3(1.13h, .58h, 1.75h),
                            smoothstep(.06, .34, pilot));
                        return half4(violet * alpha, alpha);
                    }

                    // Each tongue changes bend as it travels. The side ribbon peels
                    // away, leaving a thin coral curl after its white center cools.
                    p.y *= side;
                    float body = Tongue(p, float2(-.80, -.22), .20 + roll * .48, 1.62, .54, .56 + roll * .26);
                    float curl = Tongue(p, float2(-.32 + peel * .32, .13 + peel * .30),
                        1.37 + roll * .54, .99 - peel * .12, .37, -.64 + roll * .18);
                    float tip = Tongue(p, float2(-.21, -.30 - peel * .23),
                        -.73 + roll * .37, .98, .33, .62 + roll * .16);
                    float field = max(body, max(curl, tip));
                    float ripple = sin(p.x * 12 + p.y * 9 - age * 10 + seed * 7)
                        * sin(p.y * 10 - p.x * 4 + age * 9);
                    field += ripple * lerp(.029, .064, peel) - peel * .06;

                    half hot = 1 - smoothstep(.22, .67, age);
                    half shell = smoothstep(-.13, .085, field) * lerp(.51h, .61h, hot);
                    // The bright part breaks into knots inside the ribbons instead
                    // of running around the entire silhouette like an outline.
                    float heat = max(body, max(curl - .07, tip - .055))
                        + ripple * .085 - .09 * smoothstep(.05, .72, p.x);
                    half yellow = smoothstep(.055, .29, heat) * hot;
                    half white = smoothstep(.17, .31, heat) * hot;
                    half alpha = max(shell, max(yellow, white)) * edgeFade * _FlameShape.z;
                    half3 color = lerp(half3(1.24h, .15h, .125h), half3(1.54h, .32h, .17h), hot * .42h);
                    color = lerp(color, half3(2.95h, 2.05h, .68h), yellow);
                    color = lerp(color, half3(4.60h, 4.55h, 4.46h), white);
                    return half4(color * alpha, alpha);
                }

                // Narrow the ember across its flight without shortening the streak.
                float edge = .92 - abs((p.x + p.y * .08) * 1.65) - abs(p.y) * .84;
                half alpha = EdgeMask(edge, 0) * i.color.a;
                half3 color = lerp(half3(.77h, .095h, .01h), half3(1.30h, .37h, .035h), EdgeMask(edge, .13));
                color = lerp(color, half3(1.5h, 1.02h, .25h), EdgeMask(edge - p.y * .17, .38));
                return half4(color * i.color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
