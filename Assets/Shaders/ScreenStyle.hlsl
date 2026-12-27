#ifndef CH_SCREEN_STYLE_INCLUDED
#define CH_SCREEN_STYLE_INCLUDED

// Keep authored widths proportional to camera height. A wider viewport shows
// more of the world without making vertical lines thicker than horizontal ones.
static const float CHReferenceHeight = 1080.0;
static const float CHReferenceRenderScale = 1.5;
static const float CHReferenceRenderHeight = CHReferenceHeight * CHReferenceRenderScale;

float CHDisplayScale()
{
    return _ScreenParams.y / CHReferenceHeight;
}

float2 CHReferencePixelUV()
{
    return CHDisplayScale() / _ScreenParams.xy;
}

// fwidth and integer texture offsets operate in the internal URP target.
float CHRenderPixelsPerReferencePixel()
{
    return _ScaledScreenParams.y / CHReferenceHeight;
}

// Some effects were tuned in raw texels on the 150% PC pipeline at 1080p.
// Convert those legacy units independently of the current quality setting.
float CHReferenceTexelScale()
{
    return _ScaledScreenParams.y / CHReferenceRenderHeight;
}

#endif
