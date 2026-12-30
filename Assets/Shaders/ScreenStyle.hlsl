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

// The authored close-up weight is the cap. Past 4.5 m in a 60-degree
// view, project the line like the surface it belongs to. A zoom changes
// the projection too, including in an orthographic Scene view.
float CHProjectedInkScale(float inverseEyeDepth)
{
    const float reference = 4.5 * .577350269; // tan(60 degrees / 2)
    float perspective = unity_OrthoParams.w > 0 ? 1 : inverseEyeDepth;
    return saturate(reference * abs(UNITY_MATRIX_P._m11) * perspective);
}

// Some effects were tuned in raw texels on the 150% PC pipeline at 1080p.
// Convert those legacy units independently of the current quality setting.
float CHReferenceTexelScale()
{
    return _ScaledScreenParams.y / CHReferenceRenderHeight;
}

#endif
