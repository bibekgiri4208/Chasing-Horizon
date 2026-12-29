Shader "Chasing Horizon/Sakura Parking"
{
    Properties
    {
        [NoScaleOffset] _Aggregate ("Asphalt aggregate", 2D) = "gray" {}
        [NoScaleOffset][Normal] _Relief ("Asphalt relief", 2D) = "bump" {}
        [NoScaleOffset] _CanopyLight ("Sunlight through leaves", 2D) = "black" {}
        _LandscapeDepth ("Distant terrain lighting depth", Range(0,1)) = 0
        [HideInInspector] _ValleyTree ("Use course atmosphere", Float) = 0
        [HideInInspector] _PaddockInk ("Finish prop ink scale", Float) = 0
        [HideInInspector] _PassWeather ("Hillside sunlight and grain", Float) = 0
        [HideInInspector] _CanvasTint ("Tent fabric", Vector) = (1,1,1,0)
        [HideInInspector] _FoliageShadow ("Shrub shade", Color) = (.23,.34,.25,1)
        [HideInInspector] _FoliageMid ("Shrub midtone", Color) = (.43,.52,.29,1)
        [HideInInspector] _FoliageLight ("Shrub sunlight", Color) = (.68,.68,.33,1)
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ScreenStyle.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LandscapeWeather.hlsl"
            #include "MenuParkingLighting.hlsl"
            #include "AlpineFoliage.hlsl"
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"

            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_CanopyLight); SAMPLER(sampler_CanopyLight);
            CBUFFER_START(UnityPerMaterial)
                half _LandscapeDepth;
                half _ValleyTree;
                half _PaddockInk;
                half _PassWeather;
                half4 _FoliageShadow, _FoliageMid, _FoliageLight;
                float4 _CanvasTint;
                float _WeatherTime;
            CBUFFER_END

            // Only overrides used by the repeated course meshes belong here.
            // Non-instanced renderers still use the material defaults above.
            #if defined(UNITY_INSTANCING_ENABLED)
                UNITY_INSTANCING_BUFFER_START(Scenery)
                    UNITY_DEFINE_INSTANCED_PROP(float, _ValleyTree)
                    UNITY_DEFINE_INSTANCED_PROP(float, _PaddockInk)
                    UNITY_DEFINE_INSTANCED_PROP(float, _PassWeather)
                    UNITY_DEFINE_INSTANCED_PROP(float4, _CanvasTint)
                    UNITY_DEFINE_INSTANCED_PROP(float4, _FoliageShadow)
                    UNITY_DEFINE_INSTANCED_PROP(float4, _FoliageMid)
                    UNITY_DEFINE_INSTANCED_PROP(float4, _FoliageLight)
                UNITY_INSTANCING_BUFFER_END(Scenery)
                #define _ValleyTree UNITY_ACCESS_INSTANCED_PROP(Scenery, _ValleyTree)
                #define _PaddockInk UNITY_ACCESS_INSTANCED_PROP(Scenery, _PaddockInk)
                #define _PassWeather UNITY_ACCESS_INSTANCED_PROP(Scenery, _PassWeather)
                #define _CanvasTint UNITY_ACCESS_INSTANCED_PROP(Scenery, _CanvasTint)
                #define _FoliageShadow UNITY_ACCESS_INSTANCED_PROP(Scenery, _FoliageShadow)
                #define _FoliageMid UNITY_ACCESS_INSTANCED_PROP(Scenery, _FoliageMid)
                #define _FoliageLight UNITY_ACCESS_INSTANCED_PROP(Scenery, _FoliageLight)
            #endif
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 panel : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 pigment : COLOR;
                float2 panel : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_TRANSFER_INSTANCE_ID(input,output);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.panel = input.panel;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                half4 color = input.color;
                if (_CanvasTint.a > 0 && all(color.rgb == 1)) color.rgb = _CanvasTint.rgb;
                output.pigment = half4(SRGBToLinear(color.rgb), color.a);
                return output;
            }

            // Fade small features before their two contours meet. The panel
            // coordinates are continuous across each quad, including bevels.
            half PanelInk(float2 panel)
            {
                float2 width = max(fwidth(panel)*CHReferenceTexelScale(),.00001);
                float distanceToEdge = min((1-abs(panel.x))/width.x,(1-abs(panel.y))/width.y);
                if (_PaddockInk > 0)
                {
                    // Paddock strokes were authored in display pixels rather
                    // than internal texels. Fade struts before they turn solid.
                    float stroke = _PaddockInk*CHReferenceRenderScale;
                    float size = 2/(max(width.x,width.y)*stroke);
                    return (1-smoothstep(.65,1.75,distanceToEdge/stroke))*smoothstep(2,6,size);
                }
                return (1-smoothstep(.76,1.87,distanceToEdge)) *
                       (1-smoothstep(.27,.85,max(width.x,width.y)));
            }

            // Preserve the area of a wire narrower than one render pixel.
            float WireCoverage(float distanceToLine, float width, float footprint)
            {
                float span = max(width,footprint);
                return (width/span)*(1-smoothstep(.5*(span-footprint),.5*(span+footprint),distanceToLine));
            }

            half3 CondenserGrille(Varyings input, half3 backing)
            {
                // The wire edges are already area filtered. Evaluate them at
                // pixel centres so TAA jitter can't change their brightness.
                float2 p = input.panel;
                float2 x = ddx(p), y = ddy(p);
                float2 pixel = max(abs(x)+abs(y),.00001);
                float2 diagonal = max(fwidth(float2(p.x+p.y,p.x-p.y)*.707107),.00001);
                float rim = max(fwidth(length(p))*.5,.00001);
                // The centred perspective showcase camera has no lens shift.
                // Ignore off-axis projections outside the half-pixel jitter range.
                float2 shift = -.5*UNITY_MATRIX_P._m02_m12*_ScaledScreenParams.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    shift.y = -shift.y;
                #endif
                if (all(abs(shift)<.501)) p += x*shift.x + y*shift.y;

                // Merge adjacent wires before the pitch falls below two
                // pixels, keeping the same ratio of metal to open space.
                const float pitch = .017, width = .0035;
                float2 period = pitch*float2(1,2);
                float2 dx = abs(frac(p.x/period+.5)-.5)*period;
                float wires = lerp(WireCoverage(dx.x,width,pixel.x),WireCoverage(dx.y,2*width,pixel.x),
                    smoothstep(.35,.5,pixel.x/pitch));
                wires = lerp(wires,width/pitch,smoothstep(.7,1,pixel.x/pitch));
                float2 d = float2(p.x+p.y,p.x-p.y)*.707107;
                float spokes = max(WireCoverage(abs(p.x),.01,pixel.x),WireCoverage(abs(p.y),.01,pixel.y));
                spokes = max(spokes,max(WireCoverage(abs(d.x),.01,diagonal.x),WireCoverage(abs(d.y),.01,diagonal.y)));
                half3 metal = lerp(backing,half3(.387,.392,.347),spokes);
                metal = lerp(metal,half3(.220,.246,.258),wires);
                return lerp(metal,backing,smoothstep(.18-rim,.18+rim,length(p)));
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

            half4 Frag(Varyings input, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // Alpha is a per-face finish ID in the vertex-colour mesh.
                half3 paint = input.pigment.rgb;
                uint finish = (uint)round(input.pigment.a*255);
                half ink = PanelInk(input.panel);
                if (finish == 0) return half4(paint + _CHNight.x * _CHEmission.x * half3(1,.31,.055), 1);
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
                else if (finish == 208)
                {
                    paint = CondenserGrille(input,paint);
                    ink = 0;
                }
                else if (finish == 192) // Stucco
                {
                    // Cool return along cast panel joints, not a noisy overlay.
                    paint *= lerp(half3(1,1,1),half3(.67,.74,.81),
                                  smoothstep(.78,1,max(abs(input.panel.x),abs(input.panel.y))));
                }
                Light sun = GetMainLight();
                float shadowFade = GetMainLightShadowFade(input.positionWS);
                [branch] if (shadowFade < 1)
                {
                    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                        float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                    #else
                        float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    #endif
                    sun = GetMainLight(shadowCoord);
                }
                // CarInk's rally-car bands and cool form fill. Keep real
                // ground shadows stronger than shadows on the coachwork.
                half shadow = lerp(sun.shadowAttenuation,1,shadowFade);
                half ndl = dot(n,sun.direction);
                half feather = max(leaves || cloud || rounded ? .055h : .18h,fwidth(ndl));
                half mid = smoothstep(-.12h-feather,-.12h+feather,ndl);
                half lit = smoothstep(.48h-feather,.48h+feather,ndl);
                half3 key = min(sun.color,1.5h)*sun.distanceAttenuation;
                bool parkingSun = _MenuParkingLight.x > .5h && _ValleyTree < .5h && !landscape && !cloud;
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
                fill *= lerp(1,ao.indirectAmbientOcclusion,.64h);
                if (parkingSun) fill += MenuParkingBounce(n)*ao.indirectAmbientOcclusion;
                half3 light = fill + key*(.18h*mid+.40h*lit)*lerp(.32h,1,shadow)*ao.directAmbientOcclusion;
                light *= lerp(half3(.61,.68,.77),half3(1,1,1),shadow);
                if (road || stripe) light *= .76h+.28h*saturate(ndl);
                #if defined(_ADDITIONAL_LIGHTS)
                [branch] if (_CHNight.x < 1)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = uv;
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS);
                        light += lamp.color * lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(n,lamp.direction))*.5h*(1-_CHNight.x);
                    LIGHT_LOOP_END
                }
                #endif
                float depth = distance(input.positionWS,_WorldSpaceCameraPos);
                half3 result = paint*light*1.1h;
                // Sign enamel (238) and office glass (239) use ordinary painted
                // panels by day, including their original ink and shadow bands.
                if (_PaddockInk > 0 && (finish == 255 || (finish >= 238 && finish <= 240)))
                {
                    // Painted metal, timber and canvas: three broad values
                    // with a blue-violet shadow and warm sun-facing planes.
                    half band = smoothstep(-.16h,-.08h,ndl);
                    half sunlit = smoothstep(.42h,.50h,ndl);
                    half3 cel = lerp(half3(.39,.44,.62),half3(.77,.82,.96),band);
                    cel = lerp(cel,half3(1.23,1.14,.98),sunlit);
                    result = paint*lerp(half3(.32,.37,.53),cel,shadow)*
                        lerp(.68h,1.h,ao.indirectAmbientOcclusion);
                    if (_PassWeather > .5h)
                    {
                        half cloudLight = LandscapeCloudLight(input.positionWS,_Time.y);
                        result *= lerp(half3(.66,.76,.92),half3(1,1,1),smoothstep(.58h,1.h,cloudLight));
                        if (finish == 240)
                        {
                            float2 cell = (input.panel+1)*float2(2,3);
                            float2 footprint = max(fwidth(cell),.001);
                            float2 cellEdge = abs(frac(cell+.5)-.5)/footprint;
                            half grid = (1-smoothstep(.25,1,min(cellEdge.x,cellEdge.y))) *
                                (1-smoothstep(.18,.5,max(footprint.x,footprint.y)));
                            half sheen = smoothstep(.32,.39,input.panel.y-input.panel.x*.43);
                            result = lerp(result*(.85h+.55h*sheen),half3(.56,.74,.91),grid*.75h);
                        }
                    }
                }
                if (_ValleyTree > .5h && leaves)
                {
                    // Use the same light response as the shrubs. A neighbouring
                    // crown screens the key and darkens the recess underneath.
                    half cover = smoothstep(.08h,.90h,input.panel.y);
                    half facing = ndl - cover*.48h;
                    result = AlpineFoliageBands(facing,shadow,_FoliageShadow.rgb,
                        _FoliageMid.rgb,_FoliageLight.rgb);
                    result *= lerp(1,half3(.48h,.57h,.66h),cover);
                    result *= lerp(.78h,1.04h,saturate(n.y*.5h+.5h)) * lerp(.8h,1,ao.indirectAmbientOcclusion);
                }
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
                    half width = min(.32h,fwidth(edge)*CHReferenceTexelScale());
                    ink = 1-smoothstep(.012h+width*.64h,.036h+width*1.86h,edge);
                    if (leaves) ink *= .76h;
                    if (leaves && _ValleyTree > .5h)
                        ink *= 1-smoothstep(.02h,.6h,input.panel.x);
                }
                half reach = _PaddockInk > 0 ? 1-smoothstep(24,72,depth) : 1-smoothstep(8,18,depth);
                result = lerp(result,half3(.005,.009,.014),ink*.94h*reach);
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
                if (_ValleyTree > .5h && leaves)
                    result = WetVegetation(result, n, input.positionWS);
                if (_PaddockInk > 0)
                    result *= lerp(half3(1,1,1), half3(.64,.73,.84), _CHWeather.x);
                [branch] if (_CHNight.x > 0)
                {
                    result = MoonPalette(result) + NightSpots(input.positionWS,n,uv,paint*(1-ink*reach),0);
                    half emissive = (1-ink*reach) * _CHNight.x;
                    if (finish == 239)
                        result += half3(1,.38,.095) * _CHEmission.x * emissive;
                    if (finish == 238)
                        result += paint * _CHEmission.z * emissive;
                }
                // The pass road uses depth-clipped volume lighting instead of
                // the parking lot's short-range aerial perspective.
                if (_ValleyTree > .5h || _PaddockInk > 0) return half4(result,1);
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
