#ifndef CHASING_HORIZON_MENU_PARKING_LIGHTING_INCLUDED
#define CHASING_HORIZON_MENU_PARKING_LIGHTING_INCLUDED

// Bound only around the main menu camera. Defaults to zero on driving tracks.
half4 _MenuParkingLight;
half4 _MenuParkingWarmTint;

half3 MenuParkingSunKey(half3 color)
{
    // Clamp energy without clipping each channel into a white sun.
    half peak = max(max(color.r,color.g),color.b);
    return color * min(1,1.8h/max(.001h,peak)) * _MenuParkingLight.y;
}

half3 MenuParkingBounce(half3 normal)
{
    half groundFacing = .25h+.75h*saturate(.3h-normal.y*.7h);
    return _MenuParkingWarmTint.rgb * (_MenuParkingLight.z*groundFacing);
}

half3 MenuParkingReflection(half3 normal, half3 view, float3 world,
    float2 screenUV, half roughness, half occlusion, half strength)
{
    half3 reflected = reflect(-view,normal);
    half3 environment = GlossyEnvironmentReflection(reflected,world,roughness,occlusion,screenUV,true);
    half facing = saturate(dot(normal,view));
    half fresnel = .04h+.22h*pow(1-facing,4);
    half3 warm = lerp(half3(1,1,1),_MenuParkingWarmTint.rgb,.25h);
    return min(environment,4) * warm * fresnel * (_MenuParkingLight.w*strength);
}

#endif
