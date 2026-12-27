Shader "Chasing Horizon/Matte Facets Ink"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _VertexTint ("Use painted vertex colours", Range(0,1)) = 0
        _Cull ("Cull", Float) = 2
        _OutlineColor ("Outline ink", Color) = (.105,.079,.106,1)
        _OutlineWidth ("Outline width (world metres)", Range(0,.02)) = .007
        [Toggle] _CarToon ("Bright rally-car toon shading", Float) = 0
        _OutlinePixels ("Car outline (1080p pixels)", Range(.5,3)) = 1.25
        [Toggle] _CarSilhouetteMask ("Include car wheels/trim in outer silhouette", Float) = 0
        _PaintBrightness ("Car pigment brightness", Range(.5,1.5)) = 1.22
        _PaintSaturation ("Car pigment saturation", Range(0,1.5)) = 1.12
        _BodyShadingStrength ("Body form shading", Range(0,1)) = .85
        _BodyShadowSoftness ("Body shadow softness", Range(.06,.4)) = .18
        [Toggle] _BodyDetailMask ("Include in body form accents", Float) = 1
        [PerRendererData] _FittedPanel ("Fitted kit panel", Float) = 0
        [PerRendererData] _HoodCenter ("Engine lid centre", Vector) = (0,0,0,0)
        [PerRendererData] _HoodExtents ("Engine lid half size", Vector) = (0,0,0,0)
        [PerRendererData] _RaisedHood ("Showroom engine lid", Float) = 0
        [Toggle] _ToonGlass ("Flat painted toon glass", Float) = 0
        _GlassAtlasRegion ("Embedded glass atlas region", Vector) = (0,0,0,0)
        _GlassMinimumHeight ("Embedded glass minimum mesh-local height", Float) = -10000
        _ToonGlassColor ("Embedded glass tint", Color) = (.32,.40,.47,1)
        [PerRendererData] _GaragePaintEnabled ("Solid paint enabled", Float) = 0
        [PerRendererData] _GaragePaintColor ("Solid body paint", Color) = (1,1,1,1)
        [PerRendererData] _GaragePaintRegion ("Paint atlas region", Vector) = (0,0,0,0)
        [PerRendererData] _GaragePaintLowerPanels ("Include graphite door panels", Float) = 0
        [PerRendererData] _TofuWidebodyInnerChassis ("Tofu86 widebody dark wheel wells", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _OutlineColor;
            float _OutlineWidth;
            half _VertexTint, _Cull;
            half _CarToon, _PaintBrightness, _PaintSaturation;
            half _BodyShadingStrength, _BodyShadowSoftness;
            half _BodyDetailMask, _FittedPanel;
            half _RaisedHood;
            float4 _HoodCenter, _HoodExtents;
            half _ToonGlass;
            half4 _ToonGlassColor;
            float4 _GlassAtlasRegion;
            float _GlassMinimumHeight;
            float _OutlinePixels;
            half _CarSilhouetteMask;
            half _GaragePaintEnabled, _GaragePaintLowerPanels;
            half _TofuWidebodyInnerChassis;
            half4 _GaragePaintColor;
            float4 _GaragePaintRegion;
            float4x4 _GaragePaintProjection;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Matte daylight"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MenuParkingLighting.hlsl"
            #include "RainWeather.hlsl"
            #include "NightLighting.hlsl"
            int _CHHeadlightCount;
            float4 _CHLampOrigins[12], _CHLampDirections[12], _CHLampRadiance[12];
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float3 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half3 color:COLOR; half fog:TEXCOORD2; float3 model:TEXCOORD3; half3 normal:TEXCOORD4; float meshHeight:TEXCOORD5; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.ws=TransformObjectToWorld(i.pos);
                o.pos=TransformWorldToHClip(o.ws);
                o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
                o.model=mul(_GaragePaintProjection,float4(i.pos,1)).xyz;
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.meshHeight=i.pos.y;
                o.color=lerp(half3(1,1,1),i.color.rgb,_VertexTint);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half3 WetCoachwork(half3 color, half3 normal, float3 ws)
            {
                half water = _CHWeather.z;
                [branch] if (water <= 0) return color;
                half3 view = GetWorldSpaceNormalizeViewDir(ws);
                half rim = 1 - saturate(dot(normal, view));
                half exposure = smoothstep(-.48h, .42h, normal.y);
                half3 sky = half3(.18h,.25h,.32h) * (.24h + .76h * saturate(reflect(-view,normal).y));
                half3 wet = color * half3(.84h,.87h,.92h) + sky * (.22h + .58h * rim * rim);
                half detail = (1 - smoothstep(5, 13, distance(ws, _WorldSpaceCameraPos))) * _CHWetDetail.y;
                [branch] if (detail > 0)
                {
                    // Project in model space, in metres regardless of FBX scale.
                    // This also works for glass and kits without paint atlas UVs.
                    float3 axisX = TransformObjectToWorldDir(float3(1,0,0));
                    float3 axisY = TransformObjectToWorldDir(float3(0,1,0));
                    float3 axisZ = TransformObjectToWorldDir(float3(0,0,1));
                    float3 facing = abs(float3(dot(normal,axisX),dot(normal,axisY),dot(normal,axisZ)));
                    bool top = facing.y > max(facing.x,facing.z);
                    float3 u = !top && facing.x > facing.z ? axisZ : axisX;
                    float3 v = top ? axisZ : axisY;
                    float3 local = ws - TransformObjectToWorld(float3(0,0,0));
                    float2 cell = float2(dot(local,u), dot(local,v)) * 19;
                    cell.x += cell.y * .31;
                    float3 seed = RainSeed(floor(cell));
                    float phase = frac(_Time.y * (.31 + seed.y * .45) + seed.x);
                    float2 fall = -float2(u.y + .31 * v.y, v.y);
                    float slide = smoothstep(.35, 1, phase);
                    float2 bead = frac(cell) - .5 - (seed.yz - .5) * .5 - fall * (slide - .5) * .32;
                    float radius = .048 + .066 * seed.z;
                    float size = length(bead);
                    half glint = 1 - smoothstep(.012, .072, length(bead + float2(.03,.04)));
                    half edge = 1 - smoothstep(radius, radius + .04, size);
                    float2 trail = bead + fall * clamp(-dot(bead,fall), 0, slide * .36);
                    half streak = (1 - smoothstep(.018,.067,length(trail))) * slide;
                    half life = smoothstep(0,.13,phase) * (1 - smoothstep(.74,1,phase));
                    half strength = detail * life * (.28h + .6h * exposure) * smoothstep(.18,.68,seed.x);
                    wet = wet * (1 - .24h * edge * strength)
                        + half3(.55h,.7h,.79h) * (glint + .24h * streak + .08h * edge) * strength;
                }
                return lerp(color, wet, water);
            }

            half4 Frag(Varyings i):SV_Target
            {
                bool embeddedGlass=_CarToon>.5h && _GlassAtlasRegion.z>_GlassAtlasRegion.x &&
                    all(i.uv>=_GlassAtlasRegion.xy) && all(i.uv<=_GlassAtlasRegion.zw) &&
                    i.meshHeight>=_GlassMinimumHeight;
                if (_ToonGlass>.5h || embeddedGlass)
                {
                    // Painted glass is a single tint, not a collection of lit
                    // triangles. Ignore the atlas's baked reflection ramps;
                    // cameras with daylight accents add a restrained reflection.
                    half3 tint=_ToonGlass>.5h ? _BaseColor.rgb : _ToonGlassColor.rgb;
                    if (_MenuParkingLight.x > .5h)
                        tint += MenuParkingReflection(SafeNormalize(i.normal),
                            GetWorldSpaceNormalizeViewDir(i.ws),i.ws,GetNormalizedScreenSpaceUV(i.pos),.29h,1,1.15h);
                    tint = WetCoachwork(tint, SafeNormalize(i.normal), i.ws);
                    return half4(MixFog(MoonPalette(tint),i.fog),1);
                }
                // Same palette and faceted lighting as the non-ink material.
                float3 face = SafeNormalize(cross(ddy(i.ws),ddx(i.ws)));
                if(dot(face,GetWorldSpaceViewDir(i.ws))<0) face=-face;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(sc);
                half light=saturate(dot(face,sun.direction)*.88h+.12h)*sun.shadowAttenuation;
                half3 shade=lerp(half3(.34,.38,.45),half3(.52,.57,.62),saturate(face.y*.5h+.5h));
                half3 diffuse=shade + sun.color * light * .66h;
                half3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb*i.color;
                bool paintSwatch = all(i.uv >= _GaragePaintRegion.xy) && all(i.uv <= _GaragePaintRegion.zw);
                 // Include the Tofu's graphite door panels but keep its glass and trim.
                 bool lowerTofu = _GaragePaintLowerPanels > .5 && i.uv.x >= .385 && i.uv.x <= .420 &&
                     i.uv.y >= .35 && i.uv.y <= .55 && abs(i.model.x) > .46 && i.model.y < .18;
                 if (_GaragePaintEnabled > .5 && (paintSwatch || lowerTofu))
                     paint = _GaragePaintColor.rgb;
                // Only the Tofu86 widebody body renderer opts in. Shade the
                // exposed original chassis per pixel, not whole triangles:
                // large shoulder faces also extend onto visible exterior paint.
                if (_TofuWidebodyInnerChassis > .5h && abs(i.model.x) > .24 && abs(i.model.x) < .54 &&
                    i.model.y < .235)
                {
                    float2 frontWell = i.model.yz - float2(-.025, .80);
                    float2 rearWell = i.model.yz - float2(-.025, -.658);
                    if (min(dot(frontWell, frontWell), dot(rearWell, rearWell)) < .295 * .295)
                        paint = half3(.020h, .025h, .028h);
                }
                half3 result=paint*diffuse;
                // Opt-in only: the same shader also serves shrine timber, trees
                // and track props, whose established matte treatment is retained.
                if (_CarToon > .5h)
                {
                    half luminance=dot(paint,half3(.2126h,.7152h,.0722h));
                    paint=max(lerp(luminance.xxx,paint,_PaintSaturation),0.0h);
                    // Preserve the model's authored panel normals instead of
                    // exposing its internal triangle tessellation as diamonds.
                    // The menu and Touge cameras add a broad rough reflection.
                    half3 normal=SafeNormalize(i.normal);
                    // Broad, soft changes in pigment explain the body planes.
                    // No curvature edge detector, painted strokes or rim ink.
                    half ndl=dot(normal,sun.direction);
                    half feather=max(_BodyShadowSoftness,fwidth(ndl));
                    half mid=smoothstep(-.12h-feather,-.12h+feather,ndl);
                    half lit=smoothstep(.48h-feather,.48h+feather,ndl);
                    half shadow=lerp(.68h,1.0h,sun.shadowAttenuation);
                    half upward=smoothstep(-.55h,.75h,normal.y);
                    half3 formFill=lerp(half3(.30h,.35h,.45h),half3(.60h,.67h,.78h),upward);
                    half3 fill=lerp(half3(.58h,.65h,.78h),formFill,_BodyShadingStrength);
                    half3 key=min(sun.color,half3(1.5h,1.5h,1.5h));
                    if (_MenuParkingLight.x > .5h)
                    {
                        key=MenuParkingSunKey(sun.color);
                        fill+=MenuParkingBounce(normal);
                    }
                    AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos));
                    // Contact shade settles into real recesses/overlaps. On
                    // renderers without SSAO these factors are simply one.
                    fill*=lerp(1.0h,ao.indirectAmbientOcclusion,_BodyShadingStrength*.75h);
                    half3 cel=fill+key*(.18h*mid+.40h*lit)*shadow*ao.directAmbientOcclusion;
                    // Cast shadows stay coloured and readable, not muddy black.
                    cel*=lerp(.8h,1.0h,sun.shadowAttenuation);
                    result=paint*cel*_PaintBrightness;
                    if (_MenuParkingLight.x > .5h)
                        result+=MenuParkingReflection(normal,GetWorldSpaceNormalizeViewDir(i.ws),
                            i.ws,GetNormalizedScreenSpaceUV(i.pos),.5h,ao.indirectAmbientOcclusion,.75h);
                    #if defined(_ADDITIONAL_LIGHTS)
                        uint count=_CHNight.x < 1 ? GetAdditionalLightsCount() : 0;
                        for (uint index=0u;index<count;index++)
                        {
                            Light lamp=GetAdditionalLight(index,i.ws);
                            result+=paint*lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation*
                                saturate(dot(normal,lamp.direction))*.5h*(1-_CHNight.x);
                        }
                    #endif
                    result = WetCoachwork(result, normal, i.ws);
                }
                [branch] if (_CHNight.x > 0)
                {
                    half3 n = SafeNormalize(i.normal);
                    result = MoonPalette(result) + paint * half3(.055,.084,.135) * _CHNight.x;
                    result += NightSpots(i.ws,n,GetNormalizedScreenSpaceUV(i.pos),paint*.52h,0);
                    // Light only the existing pale, forward-facing lens facets
                    // near a running car's two beams. No extra shell or outline.
                    [loop] for (int j = 0; j < _CHHeadlightCount; j++)
                    {
                        float3 v = i.ws - _CHLampOrigins[j].xyz;
                        float3 axis = _CHLampDirections[j].xyz;
                        float axial = dot(v,axis);
                        float3 across = v - axis*axial;
                        float lens = 1 - smoothstep(.11,.28,length(across) + abs(across.y));
                        lens *= (1-smoothstep(.18,.46,abs(axial))) * smoothstep(.25,.74,dot(face,axis));
                        lens *= smoothstep(.20,.53,min(paint.r,min(paint.g,paint.b)));
                        result += _CHLampRadiance[j].rgb * (_CHNight.x * _CHEmission.y * lens);
                    }
                }
                return half4(MixFog(result,i.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Car ink outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #include "ScreenStyle.hlsl"

            struct InkVaryings { float4 pos : SV_POSITION; half fog : TEXCOORD0; };
            InkVaryings OutlineVert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                InkVaryings o;
                float3 positionWS = TransformObjectToWorld(positionOS);
                // Depth bias toward the far side, as on the rider, keeps ink
                // from bleeding through the paint at hard trim and UV seams.
                float3 away = -GetWorldSpaceNormalizeViewDir(positionWS);
                if (_CarToon > .5h)
                {
                    // Reference-pixel thickness survives different FBX scales,
                    // chase-camera distances and URP's internal render scale.
                    float3 normalVS=TransformWorldToViewDir(TransformObjectToWorldNormal(normalOS));
                    float2 outward=normalVS.xy/max(length(normalVS.xy),.001);
                    o.pos=TransformWorldToHClip(positionWS+away*.0015);
                    o.pos.xy+=outward*(_OutlinePixels*2)*CHReferencePixelUV()*o.pos.w;
                }
                else
                {
                    positionWS += (TransformObjectToWorldNormal(normalOS) + away * 1.25) * _OutlineWidth;
                    o.pos = TransformWorldToHClip(positionWS);
                }
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 OutlineFrag(InkVaryings i) : SV_Target
            {
                // Car exteriors are outlined from one combined screen-space
                // silhouette, not expanded individual panels/submeshes.
                clip(.5h - max(_CarToon, _CarSilhouetteMask));
                clip(_OutlineWidth - .00001);
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Combined car silhouette"
            Tags { "LightMode"="CarOuterSilhouette" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SilhouetteVert
            #pragma fragment SilhouetteFrag
            struct MaskVaryings { float4 pos:SV_POSITION; float eyeDepth:TEXCOORD0; };
            MaskVaryings SilhouetteVert(float3 positionOS:POSITION)
            {
                MaskVaryings o;
                float3 ws=TransformObjectToWorld(positionOS);
                o.pos=TransformWorldToHClip(ws);
                o.eyeDepth=-TransformWorldToView(ws).z;
                return o;
            }
            half2 SilhouetteFrag(MaskVaryings i):SV_Target
            {
                clip(max(_CarToon,_CarSilhouetteMask)-.5h);
                // A lifted lid blocks other strokes but contributes no ink.
                if (_RaisedHood>.5h) return half2(1,0);
                return half2(1,rcp(1+max(0,i.eyeDepth)));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Visible car body forms"
            Tags { "LightMode"="CarBodyForms" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BodyFormVert
            #pragma fragment BodyFormFrag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct BodyFormAttributes { float3 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct BodyFormVaryings
            {
                float4 position:SV_POSITION;
                float3 normal:TEXCOORD0;
                float2 uv:TEXCOORD1;
                float2 heightDepth:TEXCOORD2;
                float3 model:TEXCOORD3;
            };
            BodyFormVaryings BodyFormVert(BodyFormAttributes input)
            {
                BodyFormVaryings output;
                float3 ws=TransformObjectToWorld(input.position);
                output.position=TransformWorldToHClip(ws);
                output.normal=TransformWorldToViewDir(TransformObjectToWorldNormal(input.normal));
                output.uv=input.uv*_BaseMap_ST.xy+_BaseMap_ST.zw;
                output.heightDepth=float2(input.position.y,-TransformWorldToView(ws).z);
                output.model=mul(_GaragePaintProjection,float4(input.position,1)).xyz;
                return output;
            }
            half4 BodyFormFrag(BodyFormVaryings input):SV_Target
            {
                clip(min(_CarToon,_BodyDetailMask)-.5h);
                // Exclude the embedded lid from both sides of the crease
                // detector. Its painted surface still fills the silhouette.
                float3 model=input.model;
                if (_HoodCenter.z<0) model.z=-abs(model.z); // rear engine and front luggage lids
                if (_HoodExtents.x>0 && all(abs(model-_HoodCenter.xyz)<=_HoodExtents.xyz)) discard;
                bool glass=_ToonGlass>.5h || (_GlassAtlasRegion.z>_GlassAtlasRegion.x &&
                    all(input.uv>=_GlassAtlasRegion.xy) && all(input.uv<=_GlassAtlasRegion.zw) &&
                    input.heightDepth.x>=_GlassMinimumHeight);
                // Authored surface normals, not triangle derivatives or paint
                // colours. Atlas shading cannot become random wireframe ink.
                float2 normal=PackNormalOctQuadEncode(normalize(input.normal))*.5+.5;
                // Keep a flush shell/kit joint continuous even where its
                // bevel is smaller than one pixel. Glass has its own border.
                return half4(normal,glass?4:1+_FittedPanel,rcp(max(input.heightDepth.y,.01)));
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
