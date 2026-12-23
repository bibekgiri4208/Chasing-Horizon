Shader "Chasing Horizon/Sakura Parking"
{
    Properties
    {
        [NoScaleOffset] _Aggregate ("Asphalt aggregate", 2D) = "gray" {}
        [NoScaleOffset][Normal] _Relief ("Asphalt relief", 2D) = "bump" {}
        [NoScaleOffset] _CanopyLight ("Sunlight through leaves", 2D) = "black" {}
        _LandscapeDepth ("Distant terrain lighting depth", Range(0,1)) = 0
        [HideInInspector] _ValleyTree ("Use course atmosphere", Float) = 0
        [HideInInspector] _WeatherTime ("Weather preview time (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "MenuParkingLighting.hlsl"

            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_CanopyLight); SAMPLER(sampler_CanopyLight);
            CBUFFER_START(UnityPerMaterial)
                half _LandscapeDepth;
                half _ValleyTree;
                float _WeatherTime;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 pigment : COLOR;
                float2 panel : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 panel : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.panel = panel;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.pigment = half4(SRGBToLinear(color.rgb), color.a);
                return output;
            }

            // Fade small features before their two contours meet. The panel
            // coordinates are continuous across each quad, including bevels.
            half PanelInk(float2 panel)
            {
                float2 width = max(fwidth(panel),.00001);
                float2 pixels = (1-abs(panel))/width;
                return (1-smoothstep(.76,1.87,min(pixels.x,pixels.y))) *
                       (1-smoothstep(.27,.85,max(width.x,width.y)));
            }

            float LandscapeNoise(float2 p)
            {
                float2 cell=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                float4 h=frac(sin(float4(dot(cell,float2(127.1,311.7)),
                    dot(cell+float2(1,0),float2(127.1,311.7)),
                    dot(cell+float2(0,1),float2(127.1,311.7)),
                    dot(cell+1,float2(127.1,311.7))))*43758.5453);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }

            // Break the edge of each cel band into overlapping sprays. Both
            // projections stay fixed on the tree as the chase camera turns.
            half3 MapleLeaves(float3 world, half3 n, half3 paint, half sunFacing,
                half shadow, half3 key, half occlusion)
            {
                float2 p = float2(world.x + .63*world.z, world.y*1.52 + .37*world.z);
                float2 q = float2(world.z - .54*world.x, world.y*1.36 - .47*world.x);
                half broad = LandscapeNoise(p*2.2);
                half leaves = LandscapeNoise(q*7.5 + broad*1.7);
                half stroke = LandscapeNoise(p*13 + leaves*1.5);
                half detail = 1-smoothstep(.025,.11,max(length(ddx(world)),length(ddy(world))));
                half fleck = (broad-.5h)*.20h + ((leaves-.5h)*.23h + (stroke-.5h)*.16h)*detail;
                // The parking lot's lower branches have a cooler pigment.
                // Let that paint cross the lighting bands instead of tinting
                // every sunlit crown the same yellow.
                half warmth = smoothstep(.038h,.31h,paint.r);
                half exposure = .36h + n.y*.15h + sunFacing*.18h +
                    (paint.g-.21h)*.67h + fleck - (1-shadow)*.19h;
                half feather = max(.023h, fwidth(exposure)*.43h);
                half middle = smoothstep(.32h-feather,.36h+feather,exposure);
                half lit = smoothstep(.56h-feather,.59h+feather,exposure);
                half gold = smoothstep(.79h-feather,.84h+feather,exposure);
                half3 cool = lerp(half3(.009,.041,.042),half3(.037,.14,.079),smoothstep(-.09h,.28h,exposure));
                half3 green = lerp(half3(.041,.188,.083),half3(.105,.265,.070),warmth);
                half3 lime = lerp(half3(.14,.35,.088),half3(.32,.498,.091),warmth);
                half3 colour = lerp(lerp(cool,green,middle),lime,lit);
                colour = lerp(colour,half3(.69,.70,.157),gold*.72h);
                // Soft golden leaf tips, with the course key in place of
                // the menu camera's fixed parking-lot backlight direction.
                half tips = smoothstep(.67h,.78h,stroke) * smoothstep(.41h,.67h,leaves) * detail;
                colour += lerp(half3(.036,.073,.033),half3(.22,.16,.038),lit) * tips;
                colour += half3(1,.66,.14) * .115h * gold * saturate(sunFacing);
                colour *= .88h + .26h*saturate(exposure) + fleck*.42h;
                return colour * lerp(1,occlusion,.55h) * (.76h + .16h*key);
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // Alpha is a per-face finish ID in the vertex-colour mesh.
                half3 paint = input.pigment.rgb;
                uint finish = (uint)round(input.pigment.a*255);
                half ink = PanelInk(input.panel);
                if (finish == 0) return half4(paint, 1);
                half3 n = SafeNormalize(input.normalWS) * IS_FRONT_VFACE(side,1,-1);
                bool cloud = finish == 32;
                bool leaves = finish == 64 || finish == 176;
                bool rounded = finish == 96;
                bool road = finish == 128;
                bool stripe = finish == 224;
                bool landscape = finish == 160 || finish == 176;
                if ((road || stripe) && n.y > .9h)
                {
                    // Group aggregate into pigment values instead of lighting
                    // each grain. Markings follow the same pavement underneath.
                    float2 p = input.positionWS.xz*.47;
                    half chips = SAMPLE_TEXTURE2D(_Aggregate,sampler_Aggregate,p).g;
                    half mottling = SAMPLE_TEXTURE2D(_Aggregate,sampler_Aggregate,p*.28).g;
                    half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,p),.12h);
                    n = normalize(grain.xzy);
                    paint *= 1 + .20h*(smoothstep(.058h,.14h,chips)-.5h)
                               + .12h*(smoothstep(.078h,.13h,mottling)-.5h);
                    if (stripe) paint *= 1-.29h*(1-smoothstep(.038h,.072h,chips));
                }
                else if (finish == 192) // Stucco
                {
                    // Cool return along cast panel joints, not a noisy overlay.
                    paint *= lerp(half3(1,1,1),half3(.67,.74,.81),
                                  smoothstep(.78,1,max(abs(input.panel.x),abs(input.panel.y))));
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                // CarInk's rally-car bands and cool form fill. Keep real
                // ground shadows stronger than shadows on the coachwork.
                half shadow = lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(input.positionWS));
                half ndl = dot(n,sun.direction);
                half feather = max(leaves || cloud || rounded ? .055h : .18h,fwidth(ndl));
                half mid = smoothstep(-.12h-feather,-.12h+feather,ndl);
                half lit = smoothstep(.48h-feather,.48h+feather,ndl);
                half3 key = min(sun.color,1.5h)*sun.distanceAttenuation;
                bool parkingSun = _MenuParkingLight.x > .5h && !landscape && !cloud;
                if (parkingSun) key = MenuParkingSunKey(sun.color)*sun.distanceAttenuation;
                if (cloud)
                {
                    half3 skyLight = lerp(half3(.54,.67,.89),half3(1,.99,.96),mid);
                    return half4(paint*skyLight*(.72h+.21h*key),1);
                }
                half3 form = lerp(half3(.30,.35,.45),half3(.60,.67,.78),smoothstep(-.55h,.75h,n.y));
                half3 fill = lerp(half3(.58,.65,.78),form,.85h);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(uv);
                if (leaves && _ValleyTree > .5h)
                    return half4(MapleLeaves(input.positionWS,n,paint,ndl,shadow,key,ao.indirectAmbientOcclusion),1);
                fill *= lerp(1,ao.indirectAmbientOcclusion,.64h);
                if (parkingSun) fill += MenuParkingBounce(n)*ao.indirectAmbientOcclusion;
                half3 light = fill + key*(.18h*mid+.40h*lit)*lerp(.32h,1,shadow)*ao.directAmbientOcclusion;
                light *= lerp(half3(.61,.68,.77),half3(1,1,1),shadow);
                if (road || stripe) light *= .76h+.28h*saturate(ndl);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = uv;
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS);
                        light += lamp.color * lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(n,lamp.direction))*.5h;
                    LIGHT_LOOP_END
                #endif
                float depth = distance(input.positionWS,_WorldSpaceCameraPos);
                half3 result = paint*light*1.1h;
                if (parkingSun && (road || stripe || finish == 192 || finish == 96))
                {
                    // Dry asphalt stays rough; concrete/paint picks up a little
                    // more of the sunlit lot, never a mirror-like wet surface.
                    half roughness = road ? .82h : stripe ? .70h : .57h;
                    half strength = road ? .50h : stripe ? .35h : .65h;
                    result += MenuParkingReflection(n,GetWorldSpaceNormalizeViewDir(input.positionWS),
                        input.positionWS,uv,roughness,ao.indirectAmbientOcclusion,strength);
                }
                half terrainBlend=landscape?smoothstep(55,110,depth):0;
                if(landscape)
                {
                    // Props keep their cel bands. Terrain needs continuous
                    // form light, or every slope becomes the same flat cutout.
                    half direct=saturate(dot(n,sun.direction));
                    half3 skyFill=lerp(half3(.22,.29,.38),half3(.38,.43,.46),saturate(n.y));
                    half3 terrainLight=skyFill+key*(.12h+.88h*direct)*lerp(.45h,1,shadow);
                    if (_LandscapeDepth > .001h)
                    {
                        float weatherTime = _WeatherTime >= 0 ? _WeatherTime : _Time.y;
                        half cloudLight = LandscapeCloudLight(input.positionWS, weatherTime);
                        // A cooler, lower fill preserves the shadow-facing folds.
                        // The warm direct key models slopes, not an artificial rim
                        // or a fixed screen-space gradient across the hill.
                        // Retain the sun's azimuth, but broaden its low-angle
                        // landscape key so the very gentle distant folds read.
                        half3 terrainSun = normalize(half3(sun.direction.x,
                            max(.2h,sun.direction.y*.48h),sun.direction.z));
                        half slopeLight = pow(saturate(dot(n,terrainSun)),2.1h);
                        half skyExposure = smoothstep(-.15h, .95h, n.y);
                        half3 coolFill = lerp(half3(.10h,.17h,.27h),
                            half3(.23h,.30h,.36h), skyExposure);
                        half3 warmKey = key * half3(1.07h,1.01h,.90h);
                        half3 sculpted = coolFill + warmKey *
                            (.045h + 1.38h * slopeLight) * cloudLight * lerp(.40h,1,shadow);
                        // Low valleys retain cool occlusion, exposed shoulders
                        // retain light. Only the distant landscape opts in.
                        sculpted *= lerp(.88h,1.04h,smoothstep(12,180,input.positionWS.y));
                        terrainLight = lerp(terrainLight, sculpted, _LandscapeDepth);
                    }
                    float2 p=input.positionWS.xz;
                    float broad=LandscapeNoise(p*.028+19);
                    float canopy=LandscapeNoise(p*.19+73);
                    float small=LandscapeNoise(p*.71+41);
                    float smallVisibility=1-smoothstep(.15,.7,max(fwidth(p.x),fwidth(p.y)));
                    half variation=.85h+.22h*broad+.10h*(canopy-.5h)+
                        .055h*(small-.5h)*smallVisibility;
                    // Aerial perspective belongs to the scene's real-distance
                    // atmosphere, not a fixed wash applied equally at 100 m/1 km.
                    // Blend the adjoining valley floor into the original
                    // village lawn; don't expose a square material boundary.
                    result=lerp(result,paint*terrainLight*variation,terrainBlend);
                }
                if (leaves || rounded)
                {
                    half facing = dot(n,GetWorldSpaceNormalizeViewDir(input.positionWS));
                    // Squared facing varies approximately linearly with pixel
                    // distance from the silhouette of a curved surface.
                    half edge = facing*facing;
                    half width = min(.32h,fwidth(edge));
                    ink = 1-smoothstep(.012h+width*.64h,.036h+width*1.86h,edge);
                    if (leaves) ink *= .76h;
                }
                result = lerp(result,half3(.005,.009,.014),ink*.94h*(1-smoothstep(8,18,depth)));
                if (parkingSun && (road || stripe) && n.y > .9h)
                {
                    // One world-space canopy mask crosses asphalt and painted lines.
                    float2 canopyUV = (input.positionWS.xz - float2(19,0)) / 8;
                    half gap = SAMPLE_TEXTURE2D(_CanopyLight,sampler_CanopyLight,canopyUV).r;
                    half sunPatch = gap * shadow * ao.directAmbientOcclusion;
                    result *= road ? half3(.43,.46,.59) : half3(.91,.85,.95);
                    result += sunPatch * half3(1.31,.56,.245) * min(1.2h,key.r);
                }
                if (parkingSun && leaves)
                {
                    // Warm sun-facing edges where the low backlight catches the crown.
                    half edgeLight = saturate(dot(n, half3(.25,.52,-.815)));
                    half exposure = smoothstep(.32h,.86h,edgeLight) * smoothstep(1.15,1.85,input.positionWS.y);
                    result += half3(1,.66,.14) * exposure * (paint.g + .1h) * 1.1h;
                }
                // The pass road uses depth-clipped volume lighting instead of
                // the parking lot's short-range aerial perspective.
                if (_ValleyTree > .5h) return half4(result,1);
                // Distant planes lose ink first, then contrast.
                half air = 1-exp2(-max(0,depth-9)*.025);
                half3 sky = half3(.32,.54,.79)*(.32h+.44h*sun.color);
                return half4(lerp(result,sky,air*.39h*(1-terrainBlend)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
