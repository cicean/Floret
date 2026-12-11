Shader "Floret/ObjectOutline"
{
    // Scan outline of an object, as in the Terminator clip: a thin white line that follows the object's real silhouette.
    // The silhouette comes from the segmentation mask of the detector (_MaskTex, 80x80 over the whole 320 model input, one
    // object's soft mask in 0..1). The line is where the mask crosses 0.5, with a width of about _LinePixels screen pixels.
    // Traced like a pen (_Progress 0..1, clockwise round the box from the top). Where the silhouette runs along a nearer
    // object (_Occ0-3, uv rects of the quad) it is not the object's own edge, so it is drawn dashed (hidden-line style).
    // _Rect = the object's box in image viewport coordinates (y up); _MaskParams = (1 - 2 pad, pad) of the letterbox: mask v = image y * (1 - 2 pad) + pad.
    Properties
    {
        _MaskTex ("Object mask", 2D) = "black" {}
        _Rect ("Box in the image (x, y, w, h)", Vector) = (0, 0, 1, 1)
        _MaskParams ("Letterbox (1 - 2 pad), pad", Vector) = (0.75, 0.125, 0, 0)
        _Progress ("Draw-on 0..1", Range(0, 1)) = 1
        _Alpha ("Opacity", Range(0, 1)) = 1
        _LinePixels ("Line width in screen pixels", Range(0.5, 5)) = 1.6
        _Tint ("Line colour", Color) = (0.94, 0.91, 0.89, 1)
        _Occ0 ("Occluder 0 (uv rect min, max)", Vector) = (0, 0, 0, 0)
        _Occ1 ("Occluder 1", Vector) = (0, 0, 0, 0)
        _Occ2 ("Occluder 2", Vector) = (0, 0, 0, 0)
        _Occ3 ("Occluder 3", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+2" }

        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MaskTex;
            float4 _MaskTex_TexelSize;
            float4 _Rect, _MaskParams;
            float _Progress, _Alpha, _LinePixels;
            float4 _Tint;
            float4 _Occ0, _Occ1, _Occ2, _Occ3;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float InRect(float2 p, float4 r) { return (p.x >= r.x && p.y >= r.y && p.x <= r.z && p.y <= r.w) ? 1.0 : 0.0; }

            // Quad uv -> mask uv: the quad is the object's box in the image; the mask covers the letterboxed model input.
            float2 MaskUV(float2 quadUV)
            {
                float2 view = _Rect.xy + quadUV * _Rect.zw;
                return float2(view.x, view.y * _MaskParams.x + _MaskParams.y);
            }

            float Mask(float2 quadUV) { return tex2D(_MaskTex, MaskUV(quadUV)).r; }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float m = Mask(uv);

                // Distance to the 0.5 iso-line of the mask, in screen pixels: (m - 0.5) / |gradient of m per pixel|.
                float2 g = float2(ddx(m), ddy(m));
                float gl = max(length(g), 1e-4);
                float distPx = abs(m - 0.5) / gl;
                // The mask is bilinear in 80x80 texels, so its gradient jumps between texels; smooth it over a 3x3 neighbourhood.
                float2 e = _MaskTex_TexelSize.xy * 1.0;
                float lo = 1.0, hi = 0.0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        float v = tex2D(_MaskTex, MaskUV(uv) + float2(dx, dy) * e).r;
                        lo = min(lo, v); hi = max(hi, v);
                    }
                // Only near the silhouette: the neighbourhood must straddle 0.5.
                float nearEdge = step(lo, 0.5) * step(0.5, hi);
                float edgeLine = (1.0 - smoothstep(_LinePixels * 0.5, _LinePixels, distPx)) * nearEdge;

                // Pen: radial sweep round the box centre from the top, clockwise; the front is a little fatter.
                float2 q = uv - 0.5;
                float a = atan2(q.x, q.y);
                if (a < 0.0) a += 6.2831853;
                float u = a / 6.2831853;
                float reveal = step(u, _Progress);
                float pen = (1.0 - smoothstep(0.0, 0.05, _Progress - u)) * reveal * (_Progress < 1.0 ? 1.0 : 0.0);
                edgeLine = max(edgeLine, pen * (1.0 - smoothstep(_LinePixels * 0.8, _LinePixels * 2.4, distPx)) * nearEdge);

                // Where the silhouette runs along a nearer object it is the occlusion line, not the object's own edge: dashed.
                float behind = InRect(uv, _Occ0) + InRect(uv, _Occ1) + InRect(uv, _Occ2) + InRect(uv, _Occ3);
                float dash = step(0.5, frac((uv.x + uv.y) * 30.0));
                edgeLine *= behind > 0.5 ? dash : 1.0;

                float alpha = edgeLine * reveal * _Alpha;
                return fixed4(_Tint.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
