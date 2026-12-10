Shader "Floret/ToonObject"
{
    // A 1930s-style cartoon character drawn over a recognised object or person (Cuphead filter, openspec change
    // cartoon-object-redraw). One billboard quad per tracked thing; everything is drawn here, no textures:
    //   limbs    black rubber-hose arms and legs (no joints), swaying in steps ("on twos")
    //   outline  thick black pen line around the object's own silhouette (the segmentation mask)
    //   body     the object's pixels as the painted picture shows them (flat vintage tones, from the paint pass), so the
    //            character stays the same colour as the real thing
    //   face     pie-cut eyes (with blink), nose, smile with tongue, rosy cheeks; a cream round face over a person's head
    //   hands    white gloves at the arms, round black shoes at the legs
    // The quad is larger than the box so the limbs fit: _Box says where the box sits inside the quad (uv).
    Properties
    {
        _MaskTex ("Silhouette mask", 2D) = "black" {}
        _Rect ("Box in the image (x, y, w, h)", Vector) = (0, 0, 1, 1)
        _MaskParams ("Letterbox (1 - 2 pad), pad", Vector) = (0.75, 0.125, 0, 0)
        _HasMask ("1 = the mask is valid", Float) = 0
        _Box ("Box inside the quad (x, y, w, h)", Vector) = (0.22, 0.2, 0.56, 0.6)
        _BoxWorld ("Box size in metres", Vector) = (0.3, 0.3, 0, 0)
        _Face ("Face centre x, y (box fractions), radius (fraction of the smaller side)", Vector) = (0.5, 0.6, 0.25, 0)
        _Limbs ("1 = arms and legs", Float) = 1
        _Person ("1 = a person (cream face disc)", Float) = 0
        _Seed ("Per character seed 0..1", Float) = 0
        _BoilStep ("Boil step", Float) = 0
        _Alpha ("Overall opacity (pop in, fade out)", Range(0, 1)) = 1
        _OutlineTexels ("Pen outline width in mask texels", Float) = 1.3
        _InkColor ("Ink colour", Color) = (0.05, 0.03, 0.04, 1)
        _FallbackColor ("Body colour without the painted picture", Color) = (0.9, 0.75, 0.55, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wpos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MaskTex;
            float4 _MaskTex_TexelSize;
            float4 _Rect, _MaskParams, _Box, _BoxWorld, _Face;
            float _HasMask, _Limbs, _Person, _Seed, _BoilStep, _Alpha, _OutlineTexels;
            fixed4 _InkColor, _FallbackColor;

            // The painted picture and where the camera picture sits in the room (set per frame by CupheadToon).
            sampler2D _FloretPaintTex;
            float4x4 _FloretCamRot;
            float4 _FloretCamA;
            float4 _FloretHead;
            float _FloretPaintOn;

            float Hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            // Put a layer (display colour, alpha) over the layers so far (premultiplied accumulation).
            void Over(inout float4 acc, float3 c, float a)
            {
                a = saturate(a);
                acc.rgb = c * a + acc.rgb * (1.0 - a);
                acc.a = a + acc.a * (1.0 - a);
            }

            // Box-local coordinates (0..1 inside the box, y up) to the mask texture: the mask covers the letterboxed model input.
            float2 MaskUV(float2 b)
            {
                float2 view = _Rect.xy + b * _Rect.zw;
                return float2(view.x, view.y * _MaskParams.x + _MaskParams.y);
            }

            float DistSeg(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-8));
                return length(pa - ba * h);
            }

            // Distance to a quadratic curve a - c - e, as three straight pieces.
            float CurveDist(float2 p, float2 a, float2 c, float2 e)
            {
                float2 p1 = lerp(lerp(a, c, 0.3333), lerp(c, e, 0.3333), 0.3333);
                float2 p2 = lerp(lerp(a, c, 0.6667), lerp(c, e, 0.6667), 0.6667);
                return min(DistSeg(p, a, p1), min(DistSeg(p, p1, p2), DistSeg(p, p2, e)));
            }

            // The painted picture in the direction of this pixel (same lookup as the Cuphead overlay).
            float4 PaintedAt(float3 wpos)
            {
                float3 d = normalize(wpos - _FloretHead.xyz);
                float yaw01 = atan2(d.x, d.z) * 0.15915494 + 0.5;
                float tanPitch = d.y / max(length(d.xz), 0.0001);
                float a = (yaw01 - 0.5) * 6.2831853;
                float3 dc = mul((float3x3)_FloretCamRot, float3(sin(a), tanPitch, cos(a)));
                dc.z = max(dc.z, 0.1);
                float2 vp = float2(_FloretCamA.x + _FloretCamA.y * dc.x / dc.z, _FloretCamA.z + _FloretCamA.w * dc.y / dc.z);
                return tex2Dlod(_FloretPaintTex, float4(clamp(vp, 0.02, 0.98), 0, 0));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 b = (i.uv - _Box.xy) / _Box.zw;                    // box-local, 0..1 inside the box
                float W = _BoxWorld.x, H = _BoxWorld.y;
                float2 P = b * float2(W, H);                              // metres from the box's lower-left corner
                float minDim = max(min(W, H), 0.02);
                float stepN = _BoilStep;
                float4 acc = float4(0, 0, 0, 0);
                float3 ink = _InkColor.rgb;

                // ---- limbs (behind the body): black rubber hose, sway re-rolled on twos
                float ph = _Seed * 6.2831853 + stepN * 1.7;
                float2 sw = float2(sin(ph), cos(ph * 1.3)) * 0.05;
                float lw = 0.042 * minDim;
                float gR = 0.085 * minDim;
                float2 hl = float2(-0.20 + sw.x, 0.30 + sw.y) * float2(W, H);
                float2 hr = float2(1.20 - sw.x, 0.30 + sw.y * 0.7) * float2(W, H);
                float2 fl = float2(0.30, -0.16) * float2(W, H);
                float2 fr = float2(0.70, -0.16) * float2(W, H);
                if (_Limbs > 0.5)
                {
                    float dArmL = CurveDist(P, float2(0.04, 0.55) * float2(W, H), float2(-0.12, 0.52) * float2(W, H), hl);
                    float dArmR = CurveDist(P, float2(0.96, 0.55) * float2(W, H), float2(1.12, 0.52) * float2(W, H), hr);
                    float dLegL = CurveDist(P, float2(0.38, 0.04) * float2(W, H), float2(0.34, -0.06) * float2(W, H), fl);
                    float dLegR = CurveDist(P, float2(0.62, 0.04) * float2(W, H), float2(0.66, -0.06) * float2(W, H), fr);
                    float dl = min(min(dArmL, dArmR), min(dLegL, dLegR));
                    Over(acc, ink, 1.0 - smoothstep(lw * 0.8, lw, dl));
                }

                // ---- body: the real silhouette, outlined and filled with the painted picture
                float2 muv = MaskUV(b);
                float m = tex2D(_MaskTex, muv).r;
                float2 q = (b - 0.5) / 0.5;
                float ell = 1.0 - smoothstep(0.85, 1.0, length(q));
                float ell2 = 1.0 - smoothstep(1.0, 1.12, length(q));
                float body = lerp(ell, smoothstep(0.42, 0.58, m), _HasMask);
                float outer = 0.0;
                float2 e = _MaskTex_TexelSize.xy * _OutlineTexels;
                outer = max(outer, tex2D(_MaskTex, muv + float2(e.x, 0)).r);
                outer = max(outer, tex2D(_MaskTex, muv - float2(e.x, 0)).r);
                outer = max(outer, tex2D(_MaskTex, muv + float2(0, e.y)).r);
                outer = max(outer, tex2D(_MaskTex, muv - float2(0, e.y)).r);
                outer = max(outer, tex2D(_MaskTex, muv + e).r);
                outer = max(outer, tex2D(_MaskTex, muv - e).r);
                outer = max(outer, tex2D(_MaskTex, muv + float2(e.x, -e.y)).r);
                outer = max(outer, tex2D(_MaskTex, muv + float2(-e.x, e.y)).r);
                float ring = lerp(ell2, smoothstep(0.30, 0.50, outer), _HasMask);
                Over(acc, ink, saturate(ring - body) * 1.2);

                float3 col = _FallbackColor.rgb;
                if (_FloretPaintOn > 0.5)
                {
                    float4 pc = PaintedAt(i.wpos);
                    col = lerp(pc.rgb, ink, saturate(pc.a * 0.9));
                }
                Over(acc, col, body);

                // ---- face
                float kitR = max(_Face.z * minDim, 0.01);
                float2 pf = (P - _Face.xy * float2(W, H)) / kitR;         // unit face coordinates, y up
                if (_Person > 0.5)
                {
                    float plate = 1.0 - smoothstep(1.05, 1.18, length(pf * float2(1.0, 0.95)));
                    Over(acc, ink, (1.0 - smoothstep(1.18, 1.30, length(pf * float2(1.0, 0.95)))) * 0.95);
                    Over(acc, float3(1.0, 0.93, 0.80), plate);
                }
                // cheeks
                Over(acc, float3(0.93, 0.45, 0.45), (1.0 - smoothstep(0.14, 0.22, length(pf - float2(-0.78, -0.12)))) * 0.55);
                Over(acc, float3(0.93, 0.45, 0.45), (1.0 - smoothstep(0.14, 0.22, length(pf - float2(0.78, -0.12)))) * 0.55);
                // smile with tongue
                float2 qm = pf - float2(0.0, -0.18);
                float rm = length(qm * float2(1.0, 1.25));
                float lower = step(qm.y, -0.04);
                float2 sm = float2(0, 0);
                Over(acc, float3(0.50, 0.08, 0.13), (1.0 - smoothstep(0.50, 0.54, rm)) * lower * step(-0.5, qm.y));
                Over(acc, float3(0.95, 0.50, 0.55), (1.0 - smoothstep(0.30, 0.34, length((qm - float2(0.0, -0.36)) * float2(1.0, 1.4)))) * lower * (1.0 - smoothstep(0.50, 0.54, rm)));
                Over(acc, ink, (1.0 - smoothstep(0.05, 0.085, abs(rm - 0.54))) * lower);
                // nose
                Over(acc, ink, 1.0 - smoothstep(0.85, 1.0, length((pf - float2(0.0, 0.02)) / float2(0.13, 0.085))));
                // eyes: blink every few drawings, pupils look around on twos
                float blink = step(0.93, Hash11(floor(stepN / 3.0) + _Seed * 91.0));
                float2 look = float2(sin(stepN * 0.37 + _Seed * 9.0), cos(stepN * 0.23 + _Seed * 5.0) * 0.5) * 0.10;
                for (int s = 0; s < 2; s++)
                {
                    float side = s == 0 ? -1.0 : 1.0;
                    float2 ec = float2(0.42 * side, 0.26);
                    float2 er = float2(0.34, lerp(0.44, 0.07, blink));
                    float2 en = (pf - ec) / er;
                    float d = length(en);
                    Over(acc, ink, 1.0 - smoothstep(1.02, 1.14, d));                        // ring
                    Over(acc, float3(1.0, 0.99, 0.94), 1.0 - smoothstep(0.94, 1.0, d));    // white
                    float2 pe = en - look * float2(1.0, 1.4);
                    float pd = length(pe);
                    float ang = atan2(pe.y, pe.x);
                    float wedge = step(0.25, ang) * step(ang, 1.25) * step(0.12, pd);        // the pie cut
                    Over(acc, ink, (1.0 - smoothstep(0.58, 0.64, pd)) * (1.0 - wedge) * (1.0 - blink));
                }

                // ---- hands and feet: white four-finger gloves, round black shoes
                if (_Limbs > 0.5)
                {
                    float dgl = min(length(P - hl), length(P - hr));
                    Over(acc, ink, 1.0 - smoothstep(gR * 1.0, gR * 1.18, dgl));
                    Over(acc, float3(1.0, 0.99, 0.95), 1.0 - smoothstep(gR * 0.78, gR * 0.90, dgl));
                    float2 sr = float2(0.13, 0.07) * minDim;
                    float dsh = min(length((P - fl - float2(-0.02 * W, 0)) / sr), length((P - fr - float2(0.02 * W, 0)) / sr));
                    Over(acc, ink, 1.0 - smoothstep(0.92, 1.0, dsh));
                }

                // Colours so far are display values; the framebuffer is linear in this project.
                float a = acc.a * _Alpha;
                float3 c = acc.a > 1e-4 ? acc.rgb / acc.a : float3(0, 0, 0);
#ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(saturate(c));
#endif
                return fixed4(c * a, a);
            }
            ENDCG
        }
    }
}
