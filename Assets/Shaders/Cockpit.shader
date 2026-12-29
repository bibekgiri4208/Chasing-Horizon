Shader "Chasing Horizon/Cockpit"
{
    Properties
    {
        _BaseMap ("Racer palette", 2D) = "white" {}
        _InkPixels ("Toon outline (1080p pixels)", Range(0, 5)) = 3.2
        _CelFeather ("Cel edge softness", Range(.005, .12)) = .026
        _WindowLight ("Window highlights", Range(0, 2)) = 1
        [HideInInspector] _Sleeve ("Sleeve side and cuff", Vector) = (0,0,0,0)
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4x4 _WorldToSeat;
            float4 _Fit; // wheel X, heater X, fascia depth, side window X
            float4 _SteeringPalm, _ConsolePalm;
            float4 _Sleeve;
            float _InkPixels, _CelFeather, _WindowLight;
        CBUFFER_END
        struct Vertex
        {
            float3 position : POSITION;
            half3 normal : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
        };
        ENDHLSL
        Pass
        {
            Name "Cabin"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NightLighting.hlsl"
            #include "RainWeather.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 seat : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                half3 eye : TEXCOORD3;
                half key : TEXCOORD4;
                half2 sleeve : TEXCOORD5;
            };
            Surface Vert(Vertex v)
            {
                Surface o;
                float3 ws = TransformObjectToWorld(v.position);
                o.clip = TransformWorldToHClip(ws);
                o.seat = mul(_WorldToSeat, float4(ws,1)).xyz;
                half3 n = TransformObjectToWorldNormal(v.normal);
                o.normal = mul((float3x3)_WorldToSeat, n);
                o.eye = mul((float3x3)_WorldToSeat, GetWorldSpaceViewDir(ws));
                o.key = dot(n, GetMainLight().direction);
                // Orient the fold toward the steering column on each arm.
                o.sleeve = float2(v.position.x*_Sleeve.x,v.position.z-_Sleeve.y)*100;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Soft occlusion by the cowl, switch panel and hands. Evaluated in
            // cabin units: stable through camera motion, even without SSAO.
            half ContactShade(float3 p)
            {
                float z = p.z - _Fit.z;
                float2 edge = abs(p.xy - float2(_Fit.y,-.225)) - float2(.105,.109);
                half console = (1 - smoothstep(0,.023,length(max(edge,0)))) * (1-smoothstep(-.121,-.11,p.y));
                half hood = 1 - smoothstep(.131,.179,length((p.xy-float2(_Fit.x,-.112))*float2(1,1.58)));
                half ao = 1 - .59h*max(console,hood)*smoothstep(-.017,.001,z);
                ao *= 1 - .46h*hood*smoothstep(-.046,-.022,z)*(1-smoothstep(-.095,-.064,p.y));
                ao *= 1 - .38h*smoothstep(-.098,-.022,z)*(1-smoothstep(.032,.09,abs(p.x-_Fit.w)));
                ao = lerp(ao,1,smoothstep(.025,.11,z));
                // The door pocket, raised heater knobs and gear boot sit on
                // broad flat surfaces. Darken the narrow gap at each join.
                float2 door = abs(p.zy - float2(.309,-.162)) - float2(.062,.028);
                ao *= 1 - .54h*(1-smoothstep(0,.018,length(max(door,0))))
                    * (1-smoothstep(.038,.054,abs(p.x-_Fit.w)));
                float x = p.x - _Fit.y;
                float2 dial = float2(x-clamp(round(x/.06),-1,1)*.06,p.y+.21);
                ao *= 1 - .62h*(1-smoothstep(.023,.033,length(dial)))*smoothstep(-.025,-.015,z);
                float2 gaiter = p.xz - float2(_Fit.y-.013*sign(_Fit.w),_Fit.z-.123);
                ao *= 1 - .57h*(1-smoothstep(.047,.079,length(gaiter)))*(1-smoothstep(-.31,-.266,p.y));
                float3 a = p - _SteeringPalm.xyz, b = p - _ConsolePalm.xyz;
                float d = min(dot(a,a),dot(b,b));
                return ao * (.39h + .61h*smoothstep(.00042,.0041,d));
            }

            // The markings on the small, distant dials are often narrower than
            // a pixel. Filter both ends and sides of each stripe independently.
            half Marking(float2 uv)
            {
                float2 d = abs(uv * 2 - 1);
                float2 feather = max(fwidth(uv),.0001);
                float2 coverage = saturate((1 - d) / (2 * feather) + .5);
                return coverage.x * coverage.y;
            }

            // Signed distance across the seam and repeats along it. Keep
            // subpixel stitches stable as the wheel and driver's head move.
            half3 Stitch(half3 base, float across, float along)
            {
                float w = max(.001,fwidth(across));
                float f = max(.001,fwidth(along));
                half coverage = saturate((.5-abs(across))/w+.5);
                half thread = saturate((.36-abs(frac(along)-.5))/f+.5);
                thread = lerp(thread,.72h,smoothstep(.4,1,f));
                base *= 1 - .66h*saturate((1.6-abs(across))/w+.5);
                return lerp(base,half3(.73,.023,.018),coverage*thread);
            }

            // Anti-alias the boundary, not the painted areas on either side.
            half Cel(float value, float threshold)
            {
                float w = max(_CelFeather, min(.12, .65*fwidth(value)));
                return smoothstep(threshold-w,threshold+w,value);
            }

            half4 Frag(Surface i) : SV_Target
            {
                // Alpha encodes the finish on this triangle, never opacity.
                half material = i.color.a;
                half metal = 1 - step(.09h,abs(material-.75h));
                half backlit = 1 - step(.09h,abs(material-.5h));
                bool suit = abs(material-.25h) < .09h;
                bool tick = material < .1h;
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * i.color.rgb;
                half3 normal = SafeNormalize(i.normal);
                half3 eye = SafeNormalize(i.eye);
                float3 p = i.seat;
                half side = sign(_Fit.w);
                // Overhead skylight anchors the value groups as the car turns.
                // The side glass and the sun shift the light break across bends.
                half key = dot(normal,half3(.32h*side,.77h,-.23h)) + .19h*i.key;
                half mid = Cel(key,.035);
                half lit = Cel(key,.56);
                half3 fill = lerp(half3(.22,.21,.38),half3(.61,.62,.82),mid);
                fill = lerp(fill,half3(1.26,1.29,1.50),lit);
                half3 bounce = lerp(half3(.002,.002,.006),half3(.008,.008,.016),mid);
                half footwell = smoothstep(-.32,-.19,p.y - .12*abs(p.x-_Fit.x));
                half contact = suit ? 1 : ContactShade(p);
                half shade = lerp(.48h,.88h,Cel(contact,.72)) + .12h*contact;
                shade *= lerp(.62h,1.h,footwell);

                // Broken strips of cool sky reflected in leather and brushed
                // metal. Keep the bright slash narrow on the leading bevel.
                half3 reflection = reflect(-eye,normal);
                half glint = dot(reflection,half3(.23h*side,.91h,.34h));
                half gloss = Cel(glint,.74)*(.019h+.052h*metal)
                    + Cel(glint,.945)*(.026h+.09h*metal);
                float pane = 12*((p.x-_Fit.x)*side + .84*p.z + .47*p.y);
                half streak = Cel(pane,-2.8)-Cel(pane,1.5) + .58h*(Cel(pane,2)-Cel(pane,2.45));
                half sheen = streak * Cel(normal.y,.84) * Cel(p.z-_Fit.z,-.035)
                    * (1-smoothstep(-.098,-.084,p.y));
                half3 color = (pigment*fill + bounce + half3(.72,.84,1.08)
                    * (gloss + .062h*sheen) * _WindowLight)*shade;
                if (suit)
                {
                    // Crimson light, wine-coloured shadow and a sliver of
                    // reflected sky. Preserve the white patches and cuff print.
                    half fold = Cel(key,.38);
                    half3 cloth = lerp(half3(.40,.31,.58),half3(1.1,.88,.99),fold);
                    cloth += half3(.37,.33,.32)*Cel(key,.72);
                    if (_Sleeve.x!=0)
                    {
                        // Sleeve coordinates are centimetres from the cuff.
                        float2 s = i.sleeve;
                        float dart = max(0,1-abs(s.y+3.9)*.43) - max(0,1-abs(s.y+7.1)*.65);
                        half sun = Cel(s.x + dart + .10*(s.y+4.1),-.92);
                        half3 fabric = lerp(half3(.48,.39,.69),half3(1.4,1.11,1.18),sun);
                        cloth = lerp(fabric*(.87h+.16h*fold),cloth,Cel(s.y,0));
                    }
                    half rim = Cel(1-abs(dot(normal,eye)),.72)*Cel(normal.y,.18);
                    color = (pigment*cloth + half3(.16,.046,.043)*rim*_WindowLight)
                        * lerp(.73h,1.04h,footwell);
                }
                if (abs(material-.125h) < .025h)
                {
                    float x = (p.x-_Fit.y)*side;
                    float y = p.y + .117 + clamp(-x-.099,0,.028);
                    color = Stitch(color,y/.00135,x/.008);
                }
                if (abs(material-.625h) < .025h)
                    color = Stitch(color,(i.uv.y-.42)*5,i.uv.x);
                if (abs(material-.94h) < .025h)
                {
                    float2 boot = p.xz - float2(_Fit.y-side*.013,_Fit.z-.123);
                    color = Stitch(color,(abs(boot.x)+boot.y*.72)/.0013,p.y/.005);
                }
                if (abs(material-.375h) < .025h)
                {
                    float weave = (p.x+p.z-p.y)*206;
                    color *= .79h + .12h*sin(weave*6.283)*(1-smoothstep(.16,.48,fwidth(weave)));
                }
                if (abs(material-.875h) < .04h)
                {
                    // Paired window reflections follow the driver's eye.
                    float2 lens = float2(p.x-_Fit.x,p.y+.124);
                    lens.x -= sign(lens.x)*.049;
                    lens /= .041;
                    float diagonal = lens.y + .36*lens.x + eye.y - .29;
                    half band = Cel(diagonal,.29)-Cel(diagonal,.62)+.6h*Cel(diagonal,.73);
                    half edge = smoothstep(.53h,1,dot(lens,lens));
                    color = (color + .033h*band*half3(.62,.74,1)*_WindowLight)*(1-.48h*edge);
                }
                // Let the existing URP pass pick up small contacts such as
                // finger creases. Keep the large-scale shading on all tiers.
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                color *= lerp(1.0h,ao.indirectAmbientOcclusion,.28h);
                color *= lerp(half3(1,1,1),half3(.69,.78,.88),_CHWeather.x);
                // Dials stay readable below the visor and have their own
                // coloured backlight when the night palette takes over.
                half light = tick ? 1 : backlit;
                color = lerp(color, pigment, light*.84h);
                half3 night = MoonPalette(color) + color*half3(.14,.13,.11)*_CHNight.x;
                color = lerp(night, pigment*.84h, light*_CHNight.x);
                if (tick) color = lerp(half3(.009,.008,.017), color, Marking(i.uv));
                return half4(color,1);
            }
            ENDHLSL
        }
        // Feed the car renderer's existing anti-aliased contour pass. A
        // negative width distinguishes cabin surfaces from exterior regions.
        Pass
        {
            Name "Cockpit ink"
            Tags { "LightMode"="CarBodyForms" }
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex InkVert
            #pragma fragment InkFrag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct InkSurface
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 widthDepth : TEXCOORD1;
            };
            InkSurface InkVert(Vertex v)
            {
                InkSurface o;
                float3 ws = TransformObjectToWorld(v.position);
                o.clip = TransformWorldToHClip(ws);
                o.normal = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normal));
                half finish = v.color.a;
                half weight = abs(finish-.25h)<.05h ? 1 : .81h;
                // Markings, needles and luminous strips still occlude ink.
                if (finish<.1h || abs(finish-.5h)<.05h) weight = 0;
                o.widthDepth = float2(-_InkPixels*weight,-TransformWorldToView(ws).z);
                return o;
            }
            half4 InkFrag(InkSurface i) : SV_Target
            {
                return half4(PackNormalOctQuadEncode(i.normal)*.5+.5,
                    i.widthDepth.x,rcp(max(.01,i.widthDepth.y)));
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
