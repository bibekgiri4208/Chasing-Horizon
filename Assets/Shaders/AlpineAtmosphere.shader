Shader "Hidden/Chasing Horizon/Alpine Atmosphere"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ScreenStyle.hlsl"
        #define USE_FULL_PRECISION_BLIT_TEXTURE
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "RainWeather.hlsl"
        #include "NightLighting.hlsl"
        int _CHLampCount;
        float4 _CHLampOrigins[12], _CHLampDirections[12], _CHLampRadiance[12];
        TEXTURE3D(_AirNoise); SAMPLER(sampler_AirNoise);
        TEXTURE2D_X_FLOAT(_AirSceneDepth);
        float4 _Haze, _Mist, _AirShape, _AirOffset, _AirBufferSize;
        half4 _HazeColor, _MistColor;
        int _RaySteps;
        float _SunShadows;
        float _ValleySunShafts, _RidgeMist;
        float _LightweightMist;
        float4 _FarBlur;
        float4 _LocalAir, _LocalBufferSize, _ShaftSlope;
        half4 _ShaftColor;
        float4 _SunOpenings[8];
        int _OpeningCount;

        float AirDepth(float2 uv)
        {
            // Sample normalized UVs explicitly: URP's Load-based helper uses
            // the current viewport size, which differs during low-res integration.
            return SAMPLE_TEXTURE2D_X_LOD(_AirSceneDepth, sampler_PointClamp, uv, 0).r;
        }
        float DeviceDepth(float raw)
        {
            #if UNITY_REVERSED_Z
                return raw;
            #else
                return lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
        }
        float SurfaceDepth(float raw)
        {
            return min(LinearEyeDepth(raw, _ZBufferParams), _Haze.z);
        }

        // Exact height integral, including rays that cross the valley's base.
        // This prevents horizon banding even with the modest mist step count.
        float HeightIntegral(float y, float dy, float distance, float height)
        {
            if (abs(dy) < .0001) return distance * exp(-max(y, 0) / height);
            float endY = y + dy * distance;
            float below = 0;
            if (y < 0 && endY < 0) return distance;
            if (y < 0 || endY < 0)
                below = (y < 0 ? -y : -endY) / abs(dy);
            float a = max(y, 0), b = max(endY, 0);
            return below + height * (exp(-a / height) - exp(-b / height)) / dy;
        }

        // Clip a depth-limited ray to the sides of a soft, finite-aperture
        // cone. Dividing transverse offsets by the local radius projects
        // the segment onto a line through a unit disk, even at grazing angles.
        // Map the disk chord back to metres before sampling the fog.
        float2 BeamChord(float3 offset, float3 ray, float4 cone, float2 interval, float2 radius)
        {
            float3 a = offset + ray * interval.x;
            float3 b = offset + ray * interval.y;
            a = (a - cone.xyz * dot(a,cone.xyz)) / radius.x;
            b = (b - cone.xyz * dot(b,cone.xyz)) / radius.y;
            float3 lineDir = b - a;
            float invLengthSq = rcp(max(dot(lineDir,lineDir),1e-9));
            float mid = -dot(a,lineDir) * invLengthSq;
            float3 radial = a + mid * lineDir;
            float span = sqrt(saturate(1-dot(radial,radial)) * invLengthSq);
            float2 u = saturate(mid + float2(-span,span));
            float2 fraction = u * radius.x / lerp(radius.y,radius.x,u);
            return lerp(interval.x,interval.y,fraction);
        }

        // Integrate only the part of each cone between the eye and the
        // resolved opaque surface. No extra transparent shells or full-res march.
        half3 LampAir(float3 ray, float depth)
        {
            half3 sum = 0;
            [loop] for (int j=0; j<_CHLampCount; j++)
            {
                float4 source = _CHLampOrigins[j], cone = _CHLampDirections[j];
                float3 offset = _WorldSpaceCameraPos - source.xyz;
                float along = dot(offset,ray);
                float closest = clamp(-along,0,depth);
                float3 delta = offset + closest * ray;
                float range = source.w;
                if (dot(delta,delta) >= range*range) continue;
                float extent = sqrt(max(0,range*range-dot(offset,offset)+along*along));
                float nearT = max(0,-along-extent), farT = min(depth,-along+extent);
                float slope = dot(ray,cone.xyz);
                float axis = dot(offset,cone.xyz);
                if (slope > .0001) nearT = max(nearT,-axis/slope);
                else if (slope < -.0001) farT = min(farT,-axis/slope);
                else if (axis < 0) continue;
                if (nearT >= farT) continue;
                // Sampling the whole range sphere can miss the narrow end of
                // a lamp entirely, leaving disconnected stripes below its lens.
                const float aperture = .18;
                float2 bounds = float2(nearT,farT);
                float2 radii = aperture + cone.w * max(0,axis+slope*bounds);
                float2 chord = BeamChord(offset,ray,cone,bounds,radii);
                if (chord.x >= chord.y) continue;
                // Concentrate samples around the bulb when looking along the
                // beam. Side views retain even spacing across the whole cone.
                float bias = slope * abs(slope);
                float integral = 0;
                [unroll] for (int k=0;k<6;k++)
                {
                    float u = (k+.5)/6;
                    float t = lerp(chord.x,chord.y,u + bias*u*(u-1));
                    float weight = 1 + bias*(2*u-1);
                    float3 v = offset + ray*t;
                    float z = max(0,axis+slope*t);
                    float radius = aperture + cone.w*z;
                    float r2 = dot(v,v);
                    float core = saturate(1-(r2-z*z)/(radius*radius));
                    // A shorter chord near the emitter sees denser light.
                    // Soften the inverse-square falloff inside the diffuser.
                    integral += weight*core*core*saturate(1-r2/(range*range))/(.42+.15*r2);
                }
                float4 tint = _CHLampRadiance[j];
                sum += tint.rgb * (tint.a * integral * (chord.y-chord.x)/6);
            }
            return sum * _CHNight.w * (.056 + .033*_CHWeather.x);
        }

        half4 DistantAir(float3 ray, float distance, float2 pixel)
        {
            float sky = step(_Haze.z - 1, distance);
            // Upper blue sky stays clean; the horizon still receives real air.
            float skyWeight = 1 - sky * smoothstep(.04, lerp(.48, .23, max(_CHWeather.x,_CHNight.x)), ray.y);
            float hazeTau = _Haze.x * HeightIntegral(_WorldSpaceCameraPos.y, ray.y, distance, _Haze.y);
            hazeTau *= smoothstep(_AirShape.z, _AirShape.z + _AirShape.w, distance) * skyWeight;
            Light sun = GetMainLight();
            float mu = dot(ray, sun.direction);
            float phase = .6975 / pow(max(.1, 1.3025 - 1.1 * mu), 1.5);
            half3 sunTint = sun.color * (_Haze.w * .14 * phase);
            half3 hazeLight = _HazeColor.rgb + sunTint;
            float2 sunSlope = sun.direction.xz / max(.15, sun.direction.y);
            half3 shaftLight = sun.color * half3(1, .79, .5) * _ValleySunShafts *
                smoothstep(.05, .3, sun.direction.y) * (.42 + 1.35 * saturate(mu));
            float transmittance = 1;
            half3 scattering = 0;
            float lengthToMarch = min(distance, _Mist.w);
            // Static spatial jitter: no per-frame sparkle or history ghosting.
            float jitter = frac(52.9829189 * frac(dot(pixel, float2(.06711056, .00583715))));
            float visibility = 1;
            // Exact vertical density integrals keep six broad, softly moving
            // noise samples smooth. No temporal buffers, light-volume textures
            // or per-sample shadow lookups are needed for subtle valley mist.
            int steps=_LightweightMist>.5?6:_RaySteps;
            bool hasMist=skyWeight>.0001&&lengthToMarch>_AirShape.z&&_Mist.x>0&&
                min(_WorldSpaceCameraPos.y,_WorldSpaceCameraPos.y+ray.y*lengthToMarch)<_Mist.y+_Mist.z*7;
            // Skip intervals entirely inside the clear pocket. Keep the original
            // quadratic sample positions and start on a shadow refresh boundary.
            int first = (int)(steps * sqrt(saturate(_AirShape.z / max(.001, lengthToMarch)))) & ~3;
            [loop] for (int i = first; i < (hasMist?steps:0); i++)
            {
                float a = (float)i / steps, b = (float)(i + 1) / steps;
                a *= a; b *= b;
                float dt = (b - a) * lengthToMarch;
                float t = lerp(a, b, lerp(.25, .75, jitter)) * lengthToMarch;
                float3 p = _WorldSpaceCameraPos + ray * t;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    if (_LightweightMist<.5 && _SunShadows > .5 && (i & 3) == 0)
                    {
                        float fade = GetMainLightShadowFade(p);
                        visibility = 1;
                        [branch] if (fade < 1)
                            visibility = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(p)), 1, fade);
                    }
                #endif
                if (t <= _AirShape.z) continue;
                float3 q = p * _AirShape.x + _AirOffset.xyz;
                float broad = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise, q, 0).r;
                float detail = broad;
                if(_LightweightMist<.5)
                    detail=SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise, q * 3 + .37, 0).r;
                float patch = smoothstep(.25, .73, broad * .78 + detail * .22);
                patch = lerp(1, patch * 1.8, _AirShape.y);
                // Wind pushes thinner sheets across the existing volume. Use
                // the same depth endpoint, height integral and low-res march.
                float movingBanks = max(_CHWeather.x, _CHNight.x);
                [branch] if (movingBanks > 0 && t < 950)
                {
                    float3 bankUV = q;
                    bankUV.xz -= _CHRainField.zw * _Time.y * _AirShape.x;
                    float sheet = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise,
                        bankUV * float3(4, 14, 4), 0).r;
                    float drift = smoothstep(.38, .73, sheet) * 1.9;
                    patch = lerp(patch, drift, movingBanks * .66 * (1 - smoothstep(550, 950, t)));
                }
                float integral=HeightIntegral(_WorldSpaceCameraPos.y+ray.y*a*lengthToMarch-_Mist.y,ray.y,dt,_Mist.z);
                float density = _Mist.x * patch * integral/max(.001,dt);
                // Wind stretches a second, broken layer along the high slopes.
                // Integrate it in the same depth-clipped march as the lake fog.
                float ridge = 0;
                float h = (p.y - _Mist.y) / _Mist.z;
                [branch] if (_RidgeMist > 0 && t > 320 && h > 1 && h < 6)
                {
                    ridge = smoothstep(1, 2.1, h) * (1 - smoothstep(3.7, 6, h));
                    ridge *= _RidgeMist * smoothstep(320, 850, t);
                    float bank = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise,
                        q * float3(.35, 3.1, .43) + .43, 0).r;
                    ridge *= smoothstep(.5, .8, bank * .86 + broad * .14);
                    density += _Mist.x * ridge;
                }
                density *= smoothstep(_AirShape.z, _AirShape.z + _AirShape.w, t);
                density *= 1 - smoothstep(_Mist.w * .65, _Mist.w, t);
                density *= skyWeight;
                half3 light = lerp(_MistColor.rgb, _HazeColor.rgb, ridge) *
                    lerp(.78, 1, visibility) + sunTint * visibility;
                if (_ValleySunShafts > 0)
                {
                    // Drift cloud openings across the valley. Points along
                    // one sun ray share an opening, including beyond cascades.
                    float2 projected = (p.xz - p.y * sunSlope) * _AirShape.x + _AirOffset.xz;
                    // Long breaks between the cloud banks cast ribbons of
                    // light rather than evenly brightening the whole valley.
                    float beam = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise,
                        float3(projected * float2(1.36, .21), .32), 0).r;
                    light += shaftLight * visibility * smoothstep(.58, .87, beam) * (1 + 1.5 * ridge);
                }
                float stepT = exp(-density * dt);
                scattering += transmittance * (1 - stepT) * light;
                transmittance *= stepT;
            }
            float hazeT = exp(-hazeTau);
            // Gentle aerial veil behind the local wisps, not an opaque fog wall.
            scattering += transmittance * (1 - hazeT) * hazeLight;
            [branch] if (_CHNight.x > 0 && _CHNight.w > 0) scattering += LampAir(ray,distance);
            return half4(scattering, transmittance * hazeT);
        }

        half4 Integrate(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float raw = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).r;
            float3 endWS = ComputeWorldSpacePosition(uv, DeviceDepth(raw), UNITY_MATRIX_I_VP);
            float distance = min(length(endWS - _WorldSpaceCameraPos), _Haze.z);
            // Both distant layers are identically clear here. Night beams and
            // the separate local shaft pass can still light the foreground.
            [branch] if (distance <= _AirShape.z && !(_CHNight.x > 0 && _CHNight.w > 0))
                return half4(0,0,0,1);
            return DistantAir(normalize(endWS - _WorldSpaceCameraPos),distance,input.positionCS.xy);
        }

        float SunVisibility(float3 p)
        {
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(p)), 1, GetMainLightShadowFade(p));
            #else
                return 1;
            #endif
        }

        half4 IntegrateLocal(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float3 eye = _WorldSpaceCameraPos;
            float3 endWS = ComputeWorldSpacePosition(uv, DeviceDepth(AirDepth(uv)), UNITY_MATRIX_I_VP);
            float3 ray = normalize(endWS - eye);
            float limit = min(length(endWS - eye), _LocalAir.w);
            Light sun = GetMainLight();
            half3 direct = _ShaftColor.rgb * sun.color * smoothstep(.05, .32, sun.direction.y);
            float2 slope = dot(_ShaftSlope.xy, _ShaftSlope.xy) > .0001
                ? _ShaftSlope.xy : sun.direction.xz / max(.05, sun.direction.y);
            float facing = saturate(dot(ray, normalize(float3(slope.x, 1, slope.y))));

            // Short, shadowed march in metres, independent of the kilometre-scale
            // valley sampling. Leave a pocket of clear air around the camera.
            const int steps = 12;
            float dt = limit / steps;
            float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(.06711056,.00583715))));
            float tau = 0, litTau = 0, veil = 0;
            [loop] for (int i = 0; i < steps; i++)
            {
                float t = (i + .32 + .36 * jitter) * dt;
                // Neither density nor the higher veil contributes this close.
                // Preserve the original sample spacing and jitter elsewhere.
                [branch] if (t <= 1.8) continue;
                float3 p = eye + t * ray;
                float height = max(0, p.y - _LocalAir.z);
                float3 q = p / 64 + _AirOffset.xyz * 4;
                float mist = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise, q, 0).r;
                float density = exp2(-height * .52) * lerp(.55, 1.45, mist);
                density *= smoothstep(1.8, 5.5, t) * (1 - smoothstep(11, _LocalAir.w, t));
                tau += density;
                float visibility = SunVisibility(p);
                litTau += density * visibility;
                if (t <= 4) continue;
                // Sunlit pockets of mist above the wall, behind the showcase.
                float layer = (height - 2.25) * 1.65;
                veil += exp2(-layer * layer) * smoothstep(4, 9, t) * (1 - smoothstep(14, _LocalAir.w, t))
                      * smoothstep(.12,.83,mist) * lerp(.28, 1, visibility);
            }
            float transmittance = exp(-(tau + veil * 3) * dt * _LocalAir.x);
            half3 fog = _MistColor.rgb * .7h + direct * (.16 * litTau / max(.001, tau));
            float glow = veil * dt * (.64 + 5 * pow(facing, 5));

            // Project the view ray along the sun onto the ground. Integrate the
            // narrow openings analytically so a thin shaft cannot fall between
            // march samples. The opaque endpoint clips each lit interval.
            float2 start = eye.xz - (eye.y - _LocalAir.z) * slope;
            float2 delta = ray.xz - ray.y * slope;
            float invSpeed = rsqrt(max(.0001, dot(delta, delta)));
            float2 axis = delta * invSpeed;
            float shafts = 0, glints = 0;
            [loop] for (int j = 0; j < _OpeningCount; j++)
            {
                float4 opening = _SunOpenings[j];
                float2 offset = opening.xy - start;
                float radius = max(.01, opening.z);
                float mid = dot(offset, axis) * invSpeed;
                float span = radius * invSpeed;
                float side = dot(offset, float2(-axis.y, axis.x)) / radius;
                if (abs(side) > 3 || mid < -2*span || mid > limit + 2*span) continue;
                float coverage = smoothstep(-1.6, 1.6, (limit - mid) / span)
                               - smoothstep(-1.6, 1.6, -mid / span);
                float3 p = eye + ray * clamp(mid, 0, limit);
                float h = max(0, p.y - _LocalAir.z);
                float halo = exp2(-side * side);
                float profile = halo * (.14 + .86 * halo * halo);
                float drift = SAMPLE_TEXTURE3D_LOD(_AirNoise, sampler_AirNoise, p / 36 + _AirOffset.xyz * 6, 0).r;
                float light = opening.w * (.78 + .44 * drift);
                float falloff = smoothstep(.92, 1.75, h) * (1 - smoothstep(3.4, 5.8, h));
                falloff *= .3 + .7 * smoothstep(.4, .92, facing);
                shafts += profile * coverage * light * falloff * min(1.8, invSpeed);
                // Concentrate the gold at the first canopy surface the beam grazes.
                float contact = (limit - mid) / span;
                glints += halo * exp2(-contact * contact * .55) * falloff * light;
            }
            half3 scattered = direct * _LocalAir.x * _LocalAir.y *
                (shafts * 9 + glow + half3(18,19,6) * glints);
            return half4(fog * (1 - transmittance) + scattered, transmittance);
        }

        half4 Upsample(Varyings input, float4 bufferSize, bool local)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float depth = SurfaceDepth(AirDepth(uv));
            float2 texel = uv * bufferSize.xy - .5;
            float2 corner = floor(texel), f = frac(texel);
            half4 sum = 0;
            float total = 0;
            [unroll] for (int y = 0; y < 2; y++) [unroll] for (int x = 0; x < 2; x++)
            {
                float2 tap = clamp((corner + float2(x, y) + .5) * bufferSize.zw,
                    bufferSize.zw * .5, 1 - bufferSize.zw * .5);
                float tapDepth = SurfaceDepth(AirDepth(tap));
                float weight = (x == 0 ? 1 - f.x : f.x) * (y == 0 ? 1 - f.y : f.y);
                weight *= exp(-abs(tapDepth - depth) / max(local ? .16 : 1, depth * .025));
                sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0) * weight;
                total += weight;
            }
            // Thin objects with no matching low-res sample get a cheap analytic
            // fallback, never the background's dense fog bleeding over the car.
            if (local) return total > .0001 ? sum / total : half4(0,0,0,1);
            float tau = _Haze.x * depth * smoothstep(_AirShape.z, _AirShape.z + _AirShape.w, depth);
            half t = exp(-tau);
            return total > .0001 ? sum / total : half4(_HazeColor.rgb * (1 - t), t);
        }
        half4 Composite(Varyings input) : SV_Target { return Upsample(input, _AirBufferSize, false); }
        half4 CompositeLocal(Varyings input) : SV_Target { return Upsample(input, _LocalBufferSize, true); }

        half4 DistantBlur(Varyings input,float2 axis)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv=input.texcoord;
            half4 center=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
            float depth=LinearEyeDepth(AirDepth(uv),_ZBufferParams);
            float amount=smoothstep(_FarBlur.x,_FarBlur.y,depth);
            [branch] if(amount<.001) return center;
            float2 stepUV=axis*CHReferencePixelUV()*(_FarBlur.z*amount*.5);
            half4 sum=center;
            float total=1;
            [unroll] for(int tap=-4;tap<=4;tap++)
            {
                if(tap==0) continue;
                float2 sampleUV=saturate(uv+stepUV*tap);
                float sampleDepth=LinearEyeDepth(AirDepth(sampleUV),_ZBufferParams);
                // A tree or car in front of the hill must never smear into
                // the distance. Likewise, foreground pixels exit unchanged.
                float weight=exp(-tap*tap*.125)*smoothstep(_FarBlur.x,_FarBlur.x+4,sampleDepth);
                weight*=exp(-abs(sampleDepth-depth)/max(3,depth*.20));
                sum+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,sampleUV,0)*weight;
                total+=weight;
            }
            return sum/total;
        }
        half4 BlurHorizontal(Varyings input):SV_Target { return DistantBlur(input,float2(1,0)); }
        half4 BlurVertical(Varyings input):SV_Target { return DistantBlur(input,float2(0,1)); }
        ENDHLSL
        Pass
        {
            Name "Integrate valley air"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Integrate
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }
        Pass
        {
            Name "Depth aware upsample"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
        Pass
        {
            Name "Distant blur horizontal"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BlurHorizontal
            ENDHLSL
        }
        Pass
        {
            Name "Distant blur vertical"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BlurVertical
            ENDHLSL
        }
        Pass
        {
            Name "Shadowed local air and sun shafts"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment IntegrateLocal
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }
        Pass
        {
            Name "Local depth aware upsample"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment CompositeLocal
            ENDHLSL
        }
        Pass
        {
            Name "Complete road motion"
            // Fill only geometry missing in front of URP's motion depth.
            // Equal-depth objects (including the moving car) keep their vectors.
            ZTest Less
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment RoadMotion
            float2 RoadMotion(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float raw = AirDepth(input.texcoord);
                // Allow for small differences between the two depth formats.
                #if UNITY_REVERSED_Z
                    depth = raw - 2e-7;
                #else
                    depth = raw + 2e-7;
                #endif
                float4 world = float4(ComputeWorldSpacePosition(input.texcoord, DeviceDepth(raw), UNITY_MATRIX_I_VP), 1);
                float4 current = mul(_NonJitteredViewProjMatrix, world);
                float4 previous = mul(_PrevViewProjMatrix, world);
                float2 velocity = current.xy/current.w - previous.xy/max(previous.w, .0001);
                #if UNITY_UV_STARTS_AT_TOP
                    velocity.y = -velocity.y;
                #endif
                return velocity * .5;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Island camera finish"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Sharpen
            #define FSR_INPUT_TEXTURE _BlitTexture
            #define FSR_INPUT_SAMPLER sampler_LinearClamp
            #define FSR_ENABLE_ALPHA 1
            #include "Packages/com.unity.render-pipelines.core/Runtime/PostProcessing/Shaders/FSRCommon.hlsl"
            float _IslandSharpen;
            float4 _SpeedExposure;
            half4 Sharpen(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                half4 colour;
                [branch] if(_IslandSharpen>0) colour=ApplyRCAS(uint2(input.positionCS.xy));
                else colour=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
                if(_SpeedExposure.w<=0) return colour;

                // Keep the aim point, cockpit and chase car sharp. Integrate
                // only nearby scenery, using the existing opaque depth resolve.
                float2 offset=uv-.5;
                float edge=smoothstep(.046,.24,dot(offset,offset));
                if(edge<=0) return colour;
                float z=LinearEyeDepth(AirDepth(uv),_ZBufferParams);
                float weight=edge*smoothstep(4.7,6.2,z)*(1-smoothstep(25,60,z));
                if(weight<=0) return colour;
                float2 sideways=_SpeedExposure.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    sideways.y=-sideways.y;
                #endif
                float2 stepUV=(offset*_SpeedExposure.z-sideways)*(_SpeedExposure.w*.033/max(z,7));
                half3 taps=0;
                [unroll] for(int k=1;k<=3;k++)
                {
                    taps+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+k*stepUV,0).rgb;
                    taps+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv-k*stepUV,0).rgb;
                }
                colour.rgb=lerp(colour.rgb,taps/6,weight*.84*saturate(_SpeedExposure.w*3));
                return colour;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Island marine air and canopy shafts"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment IslandAir
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "IslandAir.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Island underwater visibility"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Underwater
            #include "IslandWaves.hlsl"
            float4 _WaterView; // immersion, metres below surface, lake, total depth
            half4 Underwater(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float raw=AirDepth(input.texcoord);
                float3 hit=ComputeWorldSpacePosition(input.texcoord,DeviceDepth(raw),UNITY_MATRIX_I_VP);
                float3 ray=hit-_WorldSpaceCameraPos;
                float path=length(ray);
                float up=ray.y/max(.001,path);
                float depth=_WaterView.y;
                float deep=smoothstep(.15,6.7,_WaterView.w);
                half3 tint=lerp(IslandShallow(_WaterView.z),IslandDeep(_WaterView.z),deep);
                // Light entering from above is brighter, and falls away
                // as the camera descends. Nearby objects retain their shapes.
                tint=lerp(tint,IslandShallow(_WaterView.z),.34*saturate(up)*exp2(-depth*.34));
                tint*=.82*exp2(-depth*.095)*(.93+.27*up);
                float fog=_WaterView.x*(1-.77*exp2(-path*(.33+.09*deep)));
                return half4(tint*fog,1-fog);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
