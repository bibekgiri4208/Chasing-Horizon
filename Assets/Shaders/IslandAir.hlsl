// Both layers use the same opaque endpoint and depth-aware upsample.
// Integrate the nearby dust in front of the marine haze. Shadow samples
// follow the actual canopy and cliffs as the sun or the camera turns.
half4 IslandAir(Varyings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    float raw=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_PointClamp,input.texcoord,0).r;
    float3 eye=_WorldSpaceCameraPos;
    float3 delta=ComputeWorldSpacePosition(input.texcoord,DeviceDepth(raw),UNITY_MATRIX_I_VP)-eye;
    float depth=length(delta);
    float limit=min(_LocalAir.w,depth);
    float3 ray=delta/max(depth,.001);
    half4 farAir=half4(0,0,0,1);
    [branch] if(depth>_AirShape.z || (_CHNight.x>0 && _CHNight.w>0))
        farAir=DistantAir(ray,min(depth,_Haze.z),input.positionCS.xy);
    [branch] if(limit<=3 || _LocalAir.x<=0) return farAir;

    Light sun=GetMainLight();
    float mu=saturate(dot(ray,sun.direction));
    float jitter=frac(52.9829189*frac(dot(input.positionCS.xy,float2(.06711056,.00583715))));
    // More samples for the long shafts crossing the road, fewer for
    // nearby surfaces. Keep the jitter fixed under a stationary camera.
    // Spend the full sample budget only where breaks in the canopy are
    // prominent. Medium uses unshadowed mist and needs fewer samples.
    int budget=_SunShadows>.5 ? min(16,_RaySteps>>1) : 6;
    int steps=min(budget,2+(int)(limit*.27));
    float stepSize=(limit-3)/steps;
    float lit=0, optical=0;
    [loop] for(int j=0;j<steps;j++)
    {
        float t=3+(j+.2+.6*jitter)*stepSize;
        float3 p=eye+ray*t;
        float plume=SAMPLE_TEXTURE3D_LOD(_AirNoise,sampler_AirNoise,
            (p*_AirShape.x+_AirOffset.xyz)*float3(8,18,8),0).r;
        float h=max(0,p.y-_LocalAir.z);
        float density=(.25+1.35*plume)*exp2(-h*.16)*smoothstep(3,10,t)*(1-smoothstep(29,_LocalAir.w,t));
        float visibility=_SunShadows>.5 ? SunVisibility(p) : 1;
        optical+=density;
        lit+=density*visibility;
    }
    float tau=_LocalAir.x*stepSize;
    float transmission=exp(-tau*optical);
    half3 ambient=_MistColor.rgb*(.19*(1-transmission));
    // Broad forward lobe plus a narrow sunward peak. Occluded intervals
    // receive ambient light only, so there is no glow across the car.
    float phase=.12+.97*mu*mu+1.85*Pow4(Pow4(mu));
    half3 beam=sun.color*_ShaftColor.rgb*(_LocalAir.y*phase*lit*tau*smoothstep(.05,.35,sun.direction.y));
    return half4(ambient+beam+farAir.rgb*transmission,farAir.a*transmission);
}
