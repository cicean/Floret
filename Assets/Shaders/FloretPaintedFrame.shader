Shader "Hidden/Floret/PaintedFrame"
{
    // The "painted frame" pass chain of the Cuphead filter, run once per camera frame by CupheadToon (Graphics.Blit):
    //   0 Base     camera picture -> small texture of display values (2x2 box downsample)
    //   1 Tensor   Sobel gradients of luminance -> (gx*gx, gx*gy, gy*gy)
    //   2 BlurH    5-tap Gaussian of the tensor, horizontal
    //   3 BlurV    ... vertical
    //   4 Kuwahara anisotropic Kuwahara filter (Kyprianidis, Kang, Dollner 2009): brush-stroke colour shapes that follow
    //              edges while edges stay sharp
    //   5 Ink      DoG pen lines on the painted result and the five-tone vintage palette (same function and constants as
    //              CupheadRamp / CupheadLut); colour in RGB, ink amount in alpha
    // Everything is display (gamma) values stored in linear render textures; no recognition of anything, no network.
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _TensorTex;
    float4 _Texel;          // 1/width, 1/height, width, height of the destination render textures
    float _Radius;          // Kuwahara radius in texels
    float _Q;               // Kuwahara sector selection sharpness
    float _InkWidth;        // DoG scale in texels
    float _InkGain, _InkLo, _InkHi;
    float _Gain, _ToneGamma, _SoftStart, _Hue;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    float Lum(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

    // The five tones of CupheadRamp (Assets/Scripts/Core/CupheadRamp.cs); keep in step.
    float3 Pal(float i)
    {
        if (i < 0.5) return float3(0.17, 0.10, 0.15);
        if (i < 1.5) return float3(0.38, 0.24, 0.28);
        if (i < 2.5) return float3(0.66, 0.44, 0.34);
        if (i < 3.5) return float3(0.88, 0.70, 0.50);
        return float3(1.00, 0.95, 0.80);
    }

    // Pass 0: camera picture (linear light in a linear project) to display values, 2x2 box taps.
    float4 fragBase(v2f i) : SV_Target
    {
        float2 h = _Texel.xy * 0.5;
        float3 c = tex2D(_MainTex, i.uv + float2(-h.x, -h.y)).rgb + tex2D(_MainTex, i.uv + float2(h.x, -h.y)).rgb
                 + tex2D(_MainTex, i.uv + float2(-h.x, h.y)).rgb + tex2D(_MainTex, i.uv + float2(h.x, h.y)).rgb;
        c *= 0.25;
#ifndef UNITY_COLORSPACE_GAMMA
        c = LinearToGammaSpace(c);
#endif
        return float4(saturate(c), 1);
    }

    // Pass 1: structure tensor input.
    float4 fragTensor(v2f i) : SV_Target
    {
        float2 d = _Texel.xy;
        float tl = Lum(tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb);
        float tc = Lum(tex2D(_MainTex, i.uv + float2(0, -d.y)).rgb);
        float tr = Lum(tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb);
        float ml = Lum(tex2D(_MainTex, i.uv + float2(-d.x, 0)).rgb);
        float mr = Lum(tex2D(_MainTex, i.uv + float2(d.x, 0)).rgb);
        float bl = Lum(tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb);
        float bc = Lum(tex2D(_MainTex, i.uv + float2(0, d.y)).rgb);
        float br = Lum(tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb);
        float gx = (tr + 2.0 * mr + br) - (tl + 2.0 * ml + bl);
        float gy = (bl + 2.0 * bc + br) - (tl + 2.0 * tc + tr);
        return float4(gx * gx, gx * gy, gy * gy, 1);
    }

    float4 Blur5(float2 uv, float2 step)
    {
        return tex2D(_MainTex, uv - 2.0 * step) * 0.0625 + tex2D(_MainTex, uv - step) * 0.25 + tex2D(_MainTex, uv) * 0.375
             + tex2D(_MainTex, uv + step) * 0.25 + tex2D(_MainTex, uv + 2.0 * step) * 0.0625;
    }
    float4 fragBlurH(v2f i) : SV_Target { return Blur5(i.uv, float2(_Texel.x * 1.5, 0)); }
    float4 fragBlurV(v2f i) : SV_Target { return Blur5(i.uv, float2(0, _Texel.y * 1.5)); }

    // Pass 4: anisotropic Kuwahara.
    float4 fragKuwahara(v2f i) : SV_Target
    {
        float2 uv = i.uv;
        float3 t = tex2D(_TensorTex, uv).xyz;
        float E = t.x, F = t.y, G = t.z;
        float disc = sqrt(max(0.0, (E - G) * (E - G) + 4.0 * F * F));
        float l1 = 0.5 * (E + G + disc);
        float l2 = 0.5 * (E + G - disc);
        // Gradient direction g (eigenvector of the larger eigenvalue); the edge direction e is perpendicular.
        float2 g = float2(F, l1 - E);
        g = dot(g, g) > 1e-10 ? normalize(g) : (E >= G ? float2(1, 0) : float2(0, 1));
        float2 e = float2(-g.y, g.x);
        float A = (l1 + l2) > 1e-6 ? (l1 - l2) / (l1 + l2) : 0.0;
        // Ellipse long along the edge (a), short across it (b).
        float a = _Radius * (1.0 + A);
        float b = _Radius / (1.0 + A);

        static const float2 dirs[8] =
        {
            float2(1.0, 0.0), float2(0.70710678, 0.70710678), float2(0.0, 1.0), float2(-0.70710678, 0.70710678),
            float2(-1.0, 0.0), float2(-0.70710678, -0.70710678), float2(0.0, -1.0), float2(0.70710678, -0.70710678)
        };
        float3 m[8];
        float3 s[8];
        float ws[8];
        [unroll] for (int k = 0; k < 8; k++) { m[k] = 0; s[k] = 0; ws[k] = 0; }

        int n = (int)ceil(_Radius * 2.0);
        [loop] for (int y = -n; y <= n; y++)
        {
            [loop] for (int x = -n; x <= n; x++)
            {
                float2 p = float2(x, y);
                float u = dot(p, e) / a;
                float w = dot(p, g) / b;
                float r2 = u * u + w * w;
                if (r2 > 1.0) continue;
                float3 c = tex2D(_MainTex, uv + p * _Texel.xy).rgb;
                float len = sqrt(r2);
                float2 dn = len > 1e-4 ? float2(u, w) / len : float2(1, 0);
                float gau = exp(-3.0 * r2);
                [unroll] for (int k2 = 0; k2 < 8; k2++)
                {
                    float c0 = max(0.0, dot(dn, dirs[k2]));
                    float wk = c0 * c0 * c0 * gau;
                    m[k2] += c * wk;
                    s[k2] += c * c * wk;
                    ws[k2] += wk;
                }
            }
        }

        float3 outc = 0;
        float wsum = 0;
        [unroll] for (int k3 = 0; k3 < 8; k3++)
        {
            float inv = 1.0 / max(ws[k3], 1e-5);
            float3 mean = m[k3] * inv;
            float3 vr = max(0.0, s[k3] * inv - mean * mean);
            float sig = sqrt(vr.r + vr.g + vr.b) * 255.0;
            float wk = 1.0 / (1.0 + pow(sig, _Q));
            outc += mean * wk;
            wsum += wk;
        }
        return float4(saturate(outc / max(wsum, 1e-5)), 1);
    }

    // Pass 5: DoG pen lines and the palette.
    float4 fragInk(v2f i) : SV_Target
    {
        float3 c0 = tex2D(_MainTex, i.uv).rgb;
        float s1 = max(0.5, _InkWidth);
        float s2 = s1 * 1.6;
        float g1 = 0.0, g2 = 0.0, n1 = 0.0, n2 = 0.0;
        for (int y = -3; y <= 3; y++)
        {
            for (int x = -3; x <= 3; x++)
            {
                float2 p = float2(x, y) * 0.9;
                float d2 = dot(p, p);
                float l = Lum(tex2D(_MainTex, i.uv + p * _Texel.xy * 1.0).rgb);
                float w1 = exp(-d2 / (2.0 * s1 * s1 * 0.5));
                float w2 = exp(-d2 / (2.0 * s2 * s2 * 0.5));
                g1 += l * w1; n1 += w1;
                g2 += l * w2; n2 += w2;
            }
        }
        float dog = g1 / n1 - g2 / n2;                       // negative on the dark side of an edge and on thin dark lines
        float ink = smoothstep(_InkLo, _InkHi, -dog * _InkGain);

        float l0 = Lum(c0);
        float q = pow(saturate(l0 * _Gain), _ToneGamma) * 5.0;
        float band = min(4.0, floor(q));
        float stepAmt = smoothstep(_SoftStart, 1.0, frac(q));
        float3 rgb = lerp(Pal(band), Pal(min(4.0, band + 1.0)), stepAmt);
        float3 ratio = clamp(c0 * _Gain / (l0 * _Gain + 0.04), 0.45, 1.9);
        rgb = min(1.0, rgb * lerp(float3(1, 1, 1), ratio, _Hue));
        return float4(rgb, ink);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBase
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragTensor
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurH
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurV
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragKuwahara
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragInk
            #pragma target 3.0
            ENDCG }
    }
}
