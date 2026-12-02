#ifndef FLORET_RAMP_INCLUDED
#define FLORET_RAMP_INCLUDED

// Terminator-vision colour ramp: luminance 0..1 to red monochrome.
// Keep in sync with Assets/Scripts/Core/RedRamp.cs (the periphery colour map is built from that one).
float3 FloretRedRamp(float t)
{
    const float3 c0 = float3(0.00, 0.00, 0.00);
    const float3 c1 = float3(0.28, 0.00, 0.03);
    const float3 c2 = float3(0.85, 0.04, 0.08);
    const float3 c3 = float3(1.00, 0.30, 0.34);
    const float3 c4 = float3(1.00, 0.88, 0.88);
    t = saturate(t);
    if (t < 0.25) return lerp(c0, c1, t / 0.25);
    if (t < 0.55) return lerp(c1, c2, (t - 0.25) / 0.30);
    if (t < 0.80) return lerp(c2, c3, (t - 0.55) / 0.25);
    return lerp(c3, c4, (t - 0.80) / 0.20);
}

#endif
