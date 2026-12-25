Shader "Chasing Horizon/Cockpit"
{
    Properties
    {
        _BaseMap ("Racer palette", 2D) = "white" {}
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Cabin"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NightLighting.hlsl"
            #include "RainWeather.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToSeat;
                float4 _Fit; // wheel X, heater X, fascia depth, side window X
                float4 _SteeringPalm, _ConsolePalm;
            CBUFFER_END

            struct Vertex
            {
                float3 position : POSITION;
                half3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 seat : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                half3 eye : TEXCOORD3;
                half key : TEXCOORD4;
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
                half console = 1 - smoothstep(0,.023,length(max(edge,0)));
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
                half up = saturate(.48h + .52h * normal.y);
                half sky = smoothstep(-.36,-.065,p.y);
                half side = sign(_Fit.w);
                half window = saturate(dot(normal,half3(side*.78h,.61h,.13h)));
                half key = smoothstep(.03h,.75h,i.key) * (.14h + .22h*up);
                half3 fill = lerp(half3(.19,.17,.27),half3(.85,.9,1.1),up*up);
                fill += window * half3(.31,.37,.44) + key * min(GetMainLight().color,1.35h);
                half shade = suit ? 1 : ContactShade(p);
                shade *= lerp(.43h,1.1h,sky);
                // A broad reflection from the windscreen across the upper
                // edges. Sharper on brushed rings than on moulded rubber.
                half3 reflection = reflect(-eye,normal);
                half glint = saturate(dot(reflection,half3(.23h*side,.91h,.34h)));
                half rim = 1 - saturate(dot(normal,eye));
                half gloss = smoothstep(.72h,.81h,glint)*(.019h + .057h*metal) + rim*rim*.013h*up;
                half3 color = (pigment*fill + half3(.72,.82,1)*gloss)*shade;
                if (suit)
                {
                    // Restrict grazing ink to the cloth silhouette. Broad
                    // two-tone folds turn with the hands and forearms.
                    half fold = .52h + .32h*smoothstep(.36h,.43h,up) + .25h*smoothstep(.74h,.8h,up);
                    color = pigment * (fold + key*.25h) * lerp(.8h,1.08h,sky);
                    color *= 1 - .58h*smoothstep(.84h,.93h,1-abs(dot(normal,eye)));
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
                    // The main lenses are slightly convex. Reflect a soft
                    // window band that moves across them with the driver's eye.
                    float2 lens = float2(p.x-_Fit.x,p.y+.124);
                    lens.x -= sign(lens.x)*.049;
                    lens /= .041;
                    half band = smoothstep(.25h,.74h,lens.y + .27h*lens.x + eye.y - .29h);
                    half edge = smoothstep(.53h,1,dot(lens,lens));
                    color = (color + (.006h+.021h*band)*half3(.65,.73,1))*(1-.56h*edge);
                }
                // Let the existing URP pass pick up small contacts such as
                // finger creases. Keep the large-scale shading on all tiers.
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                color *= lerp(1.0h,ao.indirectAmbientOcclusion,.52h);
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
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
