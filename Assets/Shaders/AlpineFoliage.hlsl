#ifndef CHASING_HORIZON_ALPINE_FOLIAGE_INCLUDED
#define CHASING_HORIZON_ALPINE_FOLIAGE_INCLUDED

// Shared by the roadside shrubs and the leaf faces of the Touge maples.
half3 AlpineFoliageBands(half key, half shadow, half3 shade, half3 middle, half3 sunlit)
{
    half mid = smoothstep(-.08h,.02h,key);
    half lit = smoothstep(.42h,.50h,key)*shadow;
    return lerp(lerp(shade,middle,mid),sunlit,lit);
}

#endif
