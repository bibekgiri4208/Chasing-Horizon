#ifndef ISLAND_NOISE_INCLUDED
#define ISLAND_NOISE_INCLUDED
TEXTURE2D(_IslandNoise); SAMPLER(sampler_IslandNoise);
float IslandNoise(float2 p)
{
    float2 f=frac(p);
    float2 uv=(floor(p)+f*f*(3-2*f)+.5)/512;
    return SAMPLE_TEXTURE2D_LOD(_IslandNoise,sampler_IslandNoise,uv,0).r;
}
#endif
