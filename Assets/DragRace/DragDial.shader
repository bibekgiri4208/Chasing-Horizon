Shader "UI/Chasing Horizon/Drag Dial"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Part ("Face / Needle / Hub", Float) = 0
        _Dial ("Warning / Perfect Low / Perfect High / Visible", Vector) = (.985, .9, .97, 1)
        _TickCount ("Ticks", Float) = 32
        _Ink ("Ink", Color) = (.059, .086, .098, 1)
        _Paper ("Paper", Color) = (.92, .906, .882, 1)
        _Accent ("Red", Color) = (.898, .114, .243, 1)
        _Perfect ("Perfect Green", Color) = (.227, .878, .525, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Attributes
            {
                float4 position : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 dialPosition : TEXCOORD0;
                float2 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float4 _Dial, _ClipRect;
            float _Part, _TickCount;
            half4 _Ink, _Paper, _Accent, _Perfect;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.localPosition = input.position.xy;
                output.dialPosition = (input.uv - .5) * 240;
                output.color = input.color;
                return output;
            }

            float Coverage(float distance, float pixel)
            {
                return saturate(.5 - distance / pixel);
            }
            void Paint(inout half4 result, half4 tint, float distance, float pixel)
            {
                float alpha = Coverage(distance, pixel) * tint.a;
                result.rgb = lerp(result.rgb, tint.rgb, alpha);
                result.a = alpha + result.a * (1 - alpha);
            }
            float2 Direction(float fraction)
            {
                float angle = radians(220 - 260 * fraction);
                return float2(cos(angle), sin(angle));
            }
            float Arc(float2 p, float radius, float from, float to, float halfWidth)
            {
                float middle = (from + to) * .5;
                float halfAngle = radians(abs(to - from) * 130);
                float2 axis = Direction(middle);
                float2 q = float2(dot(p, axis), abs(p.y * axis.x - p.x * axis.y));
                float2 end = float2(cos(halfAngle), sin(halfAngle));
                float distance = q.x >= length(p) * end.x ? abs(length(p) - radius) : length(q - radius * end);
                return distance - halfWidth;
            }
            float Box(float2 p, float2 halfSize)
            {
                float2 q = abs(p) - halfSize;
                return length(max(q, 0)) + min(max(q.x, q.y), 0);
            }
            float Segment(float2 p, float2 a, float2 b)
            {
                float2 edge = b - a;
                return length(p - a - edge * saturate(dot(p - a, edge) / dot(edge, edge)));
            }
            float Side(float2 a, float2 b) { return a.x * b.y - a.y * b.x; }
            float Triangle(float2 p, float2 a, float2 b, float2 c)
            {
                float distance = min(Segment(p, a, b), min(Segment(p, b, c), Segment(p, c, a)));
                bool inside = Side(b - a, p - a) >= 0 && Side(c - b, p - b) >= 0 && Side(a - c, p - c) >= 0;
                return inside ? -distance : distance;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.dialPosition;
                // Differentiate the continuous coordinates, not a nearest-tick
                // distance (which jumps between ticks and at the sweep seam).
                float pixel = max(max(length(ddx(p)), length(ddy(p))), .0001);
                float r = length(p);
                half4 result = 0;
                if (_Part > 1.5)
                {
                    Paint(result, _Ink, r - 120, pixel);
                    Paint(result, half4(_Paper.rgb * .12, 1), r - 108, pixel);
                    Paint(result, _Ink, r - 92, pixel);
                    Paint(result, _Accent, abs(r - 84) - 5, pixel);
                }
                else if (_Part > .5)
                {
                    Paint(result, _Ink, Triangle(p, float2(-17, -5), float2(100, 0), float2(-17, 6)), pixel);
                    Paint(result, _Accent, Triangle(p, float2(-14, -2.5), float2(97, 0), float2(-14, 3.5)), pixel);
                }
                else
                {
                    float shadow = saturate((123 - length(p - float2(1, -3))) / 3) * .28;
                    result = half4(0, 0, 0, shadow);
                    Paint(result, _Ink, r - 120, pixel);
                    Paint(result, _Accent, abs(r - 116.5) - 1.5, pixel);
                    Paint(result, _Paper, r - 111, pixel);
                    half3 face = _Ink.rgb * lerp(.95, 1.7, saturate((p.y + 120) / 240));
                    Paint(result, half4(face, 1), r - 108.5, pixel);

                    // A continuous track with rounded ends, rather than
                    // overlapping hard-edged strips and boundary spikes.
                    // The segmented HUD's ranges, swept clockwise into arcs:
                    // optimal shifts in green, then the max-RPM warning in red.
                    float green = Arc(p, 105.5, saturate(_Dial.y), min(_Dial.z, _Dial.x), 2.75);
                    float red = Arc(p, 105.5, _Dial.x, 1, 2.75);
                    half4 greenTint = _Perfect;
                    greenTint.a *= _Dial.w * (1 - Coverage(red - .75, pixel));
                    Paint(result, greenTint, green, pixel);
                    Paint(result, _Accent, red, pixel);

                    float fraction = frac((220 - degrees(atan2(p.y, p.x))) / 360) * (360.0 / 260);
                    // The unused bottom sector belongs to the nearest end
                    // tick, so zero is not cut in half by the angle wrap.
                    if (fraction > 1) fraction = fraction > (1 + 360.0 / 260) * .5 ? 0 : 1;
                    // Allow a partial final interval, e.g. 6000 to 6200 RPM.
                    float tick = min(round(fraction * _TickCount), floor(_TickCount));
                    if (fraction * _TickCount > (tick + _TickCount) * .5) tick = _TickCount;
                    float2 axis = Direction(tick / _TickCount);
                    bool major = tick == _TickCount || fmod(tick, 4) < .5;
                    float inner = major ? 93.5 : fmod(tick, 2) < .5 ? 97.5 : 100;
                    float2 q = float2(dot(p, axis) - (inner + 102) * .5, p.y * axis.x - p.x * axis.y);
                    float distance = Box(q, float2((102 - inner) * .5, major ? 1.2 : .65));
                    float rpm = tick / _TickCount;
                    half4 ink = rpm >= _Dial.x ? _Accent : _Paper;
                    if (_Dial.w > .5 && rpm >= _Dial.y && rpm <= min(_Dial.z, _Dial.x)) ink = _Perfect;
                    Paint(result, ink, distance, pixel);
                }
                // Paint accumulates premultiplied RGB; UGUI uses straight alpha.
                result.rgb /= max(result.a, .0001);
                result *= input.color;
                #ifdef UNITY_UI_CLIP_RECT
                    result.a *= UnityGet2DClipping(input.localPosition, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(result.a - .001);
                #endif
                return result;
            }
            ENDHLSL
        }
    }
}
