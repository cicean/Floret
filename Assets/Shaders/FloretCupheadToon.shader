Shader "Floret/CupheadToon"
{
    // The Cuphead look (1930s hand-drawn cartoon), drawn over the passthrough from the camera picture:
    //  1. Cel fills: the picture is flattened and its brightness posterised into a few flatc bands; colour is kept but
    //     faded to a warm vintage palette.
    //  2. Ink outlines: black lines along edges (brightness and colour), width and breaks vary with noise.
    //  3. Paper / gouache texture, fixed to the room's directions.
    //  4. Old film: grain, dust, vertical scratches, flicker, vignette (head-locked, like film in a projector).
    //  5. Boil: line wobble, brush texture and grain are re-drawn in steps (about 12 per second, `_BoilStep`).
    // Drawn on the inside of a sphere that follows the head position (not its rotation). Output is premultiplied alpha:
    // opaque inside the camera's view, fading out over the picture's border so the styled passthrough shows beyond it.
    Properties
    {
        _Bands ("Brightness bands", Range(2, 6)) = 5
        _BandSoft ("Band edge softness", Range(0.01, 0.4)) = 0.25
        _Sat ("Share of the real hue kept (matches the passthrough LUT)", Range(0, 1.5)) = 0.6
        _Gain ("Brightness (fixed exposure)", Range(0.5, 4)) = 1.6
        _Gamma ("Output gamma", Range(0.6, 2.2)) = 1.0
        _ToneGamma ("Shadow lift before posterising (<1 lifts)", Range(0.3, 1.5)) = 0.8
        _ToneFloor ("Brightness of the darkest band", Range(0, 0.4)) = 0.12
        _LineGain ("Ink darkness", Range(0, 1)) = 0.95
        _LineLo ("Edge strength where ink begins", Range(0, 1)) = 0.18
        _LineHi ("Edge strength where ink is full", Range(0, 1)) = 0.36
        _LineWidth ("Ink width in camera pixels", Range(0.5, 4)) = 2.2
        _ChromaEdge ("Weight of colour edges", Range(0, 3)) = 1.5
        _Wobble ("Line wobble in camera pixels", Range(0, 3)) = 0.6
        _Gap ("Share of ink that breaks up", Range(0, 0.6)) = 0.2
        _Paper ("Paper / gouache texture", Range(0, 1)) = 0.4
        _Scan ("Old-TV scan lines", Range(0, 0.5)) = 0.12
        _Grain ("Film grain", Range(0, 0.3)) = 0.04
        _Scratch ("Vertical scratches", Range(0, 1)) = 0.5
        _Dust ("Dust specks", Range(0, 1)) = 0.3
        _Flicker ("Brightness flicker", Range(0, 0.2)) = 0.0
        _Vignette ("Dark corners", Range(0, 1.5)) = 0.25
        _InkColor ("Ink colour", Color) = (0.06, 0.04, 0.05, 1)
        _FilmOnly ("1 = only the old-film layer (colour and ink come from the passthrough)", Float) = 1
        _PaintOn ("1 = painted-frame mode: opaque painted picture over the whole view", Float) = 0
        _PaintTex ("Painted picture (set by CupheadToon)", 2D) = "black" {}
        _NeuralTex ("Neural cartoon picture (set by CupheadToon)", 2D) = "black" {}
        _NeuralOn ("1 = a neural picture is available", Float) = 0
        _NeuralMix ("Share of the neural picture in the colour", Range(0, 1)) = 1
        _VigWidth ("Film-cel vignette width (fraction of the camera picture's inner zone)", Range(0.02, 0.8)) = 0.35
        _VigColor ("Colour of the dark film edge", Color) = (0.11, 0.06, 0.07, 1)
        _VigWash ("Share of the local colour kept in the dark film edge", Range(0, 1)) = 0.3
        _WashSpread ("Wash: how far the colour taps beyond the picture spread (picture fraction)", Range(0, 0.3)) = 0.1
        _InkFade ("Ink fades towards the picture border over this inner zone", Range(0.05, 1)) = 0.6
        _BoilStep ("Boil step (set by CupheadToon)", Float) = 0
        _Reveal ("Entering effect 0..1", Range(0, 1)) = 1
        _SceneTex ("Camera image (set by CupheadToon)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Front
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _Bands, _BandSoft, _Sat, _Gain, _Gamma, _ToneGamma, _ToneFloor;
            float _LineGain, _LineLo, _LineHi, _LineWidth, _ChromaEdge, _Wobble, _Gap;
            float _Paper, _Scan, _Grain, _Scratch, _Dust, _Flicker, _Vignette;
            float _BoilStep, _Reveal, _FilmOnly, _PaintOn, _VigWidth, _VigWash, _WashSpread, _InkFade;
            fixed4 _VigColor;
            sampler2D _PaintTex;
            sampler2D _NeuralTex;
            float4x4 _NeuralRot;            // camera rotation at the moment the neural picture was captured
            float _NeuralOn, _NeuralMix;
            float4 _PaintTex_TexelSize;
            fixed4 _InkColor;

            // Camera image and where it sits in the room (set per frame by CupheadToon).
            sampler2D _SceneTex;
            float4 _SceneTex_TexelSize;
            float4x4 _CamRot;           // world direction -> camera direction (inverse of the capture rotation)
            float4 _CamA;               // picture position = (a + b * x/z, c + d * y/z)
            float _SceneOn;
            float _FloretExposure;      // global, set by AutoExposure

            float Hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // Smooth value noise, 0..1.
            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Where a room direction lands in the camera picture. Returns (u, v, weight): weight is 0 outside the
            // camera's view and fades in over the picture's border, so nothing has a hard edge.
            float3 ScenePointR(float yaw01, float tanPitch, float4x4 rot)
            {
                if (_SceneOn < 0.5) return float3(0.0, 0.0, 0.0);
                float a = (yaw01 - 0.5) * 6.2831853;
                float3 dc = mul((float3x3)rot, float3(sin(a), tanPitch, cos(a)));
                dc.z = max(dc.z, 0.1);          // beyond / behind the camera view: clamp to the picture border
                float2 vp = float2(_CamA.x + _CamA.y * dc.x / dc.z, _CamA.z + _CamA.w * dc.y / dc.z);
                float edge = min(min(vp.x, 1.0 - vp.x), min(vp.y, 1.0 - vp.y));
                edge = max(edge, 0.0);
                return float3(clamp(vp, 0.07, 0.93), saturate(edge / 0.4));
            }
float3 ScenePoint(float yaw01, float tanPitch) { return ScenePointR(yaw01, tanPitch, _CamRot); }

            // The five tones of CupheadRamp (Assets/Scripts/Core/CupheadRamp.cs); keep the two in step.
            float3 Pal(float i)
            {
                if (i < 0.5) return float3(0.16, 0.10, 0.11);
                if (i < 1.5) return float3(0.36, 0.24, 0.23);
                if (i < 2.5) return float3(0.62, 0.42, 0.32);
                if (i < 3.5) return float3(0.86, 0.68, 0.48);
                return float3(1.00, 0.94, 0.78);
            }

            // The passthrough colour map works on display (sRGB) values; the project is linear, so the camera picture is
            // sampled as linear light. Bring it back to display values so both sides use the same brightness scale.
            float3 Tap(float2 uv)
            {
                float3 c = tex2Dlod(_SceneTex, float4(clamp(uv, 0.01, 0.99), 0, 0)).rgb;
#ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
#endif
                return c;
            }
            // Display values (what the passthrough colour map works in) to what a linear framebuffer needs.
            float3 ToDisplayLinear(float3 c)
            {
#ifndef UNITY_COLORSPACE_GAMMA
                return GammaToLinearSpace(saturate(c));
#else
                return saturate(c);
#endif
            }

            // Put one film layer (colour, alpha) over the layers so far (premultiplied accumulation).
            void FilmOver(float3 c, float a, inout float3 acc, inout float accA)
            {
                a = saturate(a);
                acc = c * a + acc * (1.0 - a);
                accA = a + accA * (1.0 - a);
            }

            float Lum3(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }
            float Exposure() { return _FloretExposure > 0.0 ? _FloretExposure : 1.0; }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            // Old film, head-locked, over everything: flicker, grain, scratches, dust, vignette. Premultiplied colour and
            // alpha. Does not use the camera picture at all, so it covers the whole view.
            void Film(float2 pix, float2 suv, float2 room, float bs, float reveal, float paperScale, out float3 fp, out float fa)
            {
                fp = float3(0, 0, 0);
                fa = 0.0;
                // Painted paper: low-contrast mottling and brush streaks fixed to the room (they stay put when the head turns),
                // so the whole view looks like gouache on paper. Static, so it adds no flicker.
                float mottle = VNoise(room * 38.0) * 0.6 + VNoise(room * 110.0) * 0.4;
                float brush = VNoise(float2(room.x * 9.0, room.y * 80.0));
                float paper = (mottle - 0.5) * 0.7 + (brush - 0.5) * 0.4;
                FilmOver(paper > 0.0 ? ToDisplayLinear(float3(1.0, 0.93, 0.8)) : ToDisplayLinear(float3(0.2, 0.1, 0.1)), abs(paper) * _Paper * paperScale, fp, fa);
                float fl = (Hash11(bs * 0.5) - 0.5) * 2.0 * _Flicker;
                FilmOver(fl > 0.0 ? float3(1, 1, 1) : float3(0, 0, 0), abs(fl), fp, fa);
                float gn = Hash21(pix + bs * 17.0) - 0.5;
                FilmOver(gn > 0.0 ? float3(1, 1, 1) : float3(0, 0, 0), abs(gn) * 2.0 * _Grain, fp, fa);
                // Old TV: fine horizontal scan lines over the whole view (static, head-locked).
                float scan = 0.5 + 0.5 * cos(6.2831853 * suv.y * 300.0);
                FilmOver(ToDisplayLinear(float3(0.05, 0.03, 0.03)), scan * _Scan, fp, fa);
                // Long thin vertical scratches (the "first version" lines): up to two per drawing, any length, re-rolled with the boil.
                for (int k = 0; k < 2; k++)
                {
                    float on = step(0.55, Hash11(bs * 1.3 + k * 11.0));
                    float sx = Hash11(bs * 2.1 + k * 7.7);
                    float len = 0.25 + 0.75 * Hash11(bs * 3.3 + k * 5.1);
                    float scr = on * (1.0 - smoothstep(0.0, 0.0012, abs(suv.x - sx))) * step(suv.y, len);
                    FilmOver(ToDisplayLinear(float3(1.0, 0.95, 0.85)), scr * 0.35 * _Scratch, fp, fa);
                }
                float2 cell = floor(suv * float2(48.0, 27.0));
                float2 cf = frac(suv * float2(48.0, 27.0)) - 0.5;
                float spot = step(0.996, Hash21(cell + bs * 13.0)) * (1.0 - smoothstep(0.05, 0.22, length(cf)));
                FilmOver(ToDisplayLinear(_InkColor.rgb), spot * 0.6 * _Dust, fp, fa);
                float vig = smoothstep(0.35, 0.95, length(suv - 0.5) * 1.35);
                FilmOver(ToDisplayLinear(float3(0.12, 0.07, 0.04)), vig * _Vignette * 0.55, fp, fa);
                fa *= reveal;
                fp *= reveal;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 centre = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float3 d = normalize(i.wpos - centre);
                float yaw01 = atan2(d.x, d.z) * 0.15915494 + 0.5;
                float tanPitch = d.y / max(length(d.xz), 0.0001);

                // Film-only mode (the Cuphead filter): the system passthrough draws colour bands and ink over the whole view
                // (colour LUT + edge rendering), so this overlay only adds the old-film layer, with no camera picture.
                if (_FilmOnly > 0.5)
                {
                    float2 suvF = i.pos.xy / _ScreenParams.xy;
                    float2 roomF = float2(yaw01 * 6.2831853, tanPitch);
                    float rF = length(suvF - 0.5) * 1.4 + (VNoise(roomF * 30.0) - 0.5) * 0.25;
                    float revealF = 1.0 - smoothstep(_Reveal * 1.6 - 0.15, _Reveal * 1.6, rF);
                    float3 fpF;
                    float faF;
                    Film(i.pos.xy, suvF, roomF, _BoilStep, revealF, 1.0, fpF, faF);
                    return fixed4(fpF, faF);
                }

                float3 sp = ScenePoint(yaw01, tanPitch);
                if (_SceneOn < 0.5) return fixed4(0, 0, 0, 0);
                float wCol = smoothstep(0.0, 1.0, saturate(sp.z * 4.0));   // colour: full beyond the outer 10% of the picture
                float wInk = smoothstep(0.0, 1.0, sp.z);                   // ink and paper: fade across 40% of the picture
                // Painted-frame mode (the Cuphead filter's painted picture): opaque over the whole view. Inside the camera
                // picture the colour and ink come from the pass chain of CupheadToon (Kuwahara painting, DoG pen lines, palette);
                // beyond it a soft wash of the border colours darkens into a film-cel vignette tied to where the picture ends,
                // so the corners fall into dark rounded film edges and no seam separates two different looks.
                if (_PaintOn > 0.5)
                {
                    float2 suvP = i.pos.xy / _ScreenParams.xy;
                    float2 roomP = float2(yaw01 * 6.2831853, tanPitch);
                    float bsP = _BoilStep;

                    float3 cIn = tex2Dlod(_PaintTex, float4(sp.xy, 0, 0)).rgb;
                    // The neural cartoon picture (if there is one) gives the colour; it is drawn by the rotation of ITS capture,
                    // so it stays glued to the room while the network is busy. The pen lines stay the painted pass's (sharp, current).
                    if (_NeuralOn > 0.5)
                    {
                        float3 spN = ScenePointR(yaw01, tanPitch, _NeuralRot);
                        float3 nc = tex2Dlod(_NeuralTex, float4(spN.xy, 0, 0)).rgb;
                        cIn = lerp(cIn, nc, _NeuralMix);
                    }
                    float sp2 = _WashSpread;
                    float3 wash = (cIn
                        + tex2Dlod(_PaintTex, float4(sp.xy + float2(sp2, sp2), 0, 0)).rgb
                        + tex2Dlod(_PaintTex, float4(sp.xy + float2(-sp2, sp2), 0, 0)).rgb
                        + tex2Dlod(_PaintTex, float4(sp.xy + float2(sp2, -sp2), 0, 0)).rgb
                        + tex2Dlod(_PaintTex, float4(sp.xy + float2(-sp2, -sp2), 0, 0)).rgb) * 0.2;
                    float3 colP = lerp(wash, cIn, smoothstep(0.0, 0.12, sp.z));

                    // Pen lines: sampled with a small stepped wobble (re-rolled with the boil), fading towards the border.
                    float2 wobP = (float2(VNoise(roomP * 90.0 + bsP * 3.7), VNoise(roomP * 90.0 + 41.0 + bsP * 5.3)) - 0.5) * 2.0;
                    float2 uvInk = sp.xy + wobP * _PaintTex_TexelSize.xy * _Wobble;
                    float inkP = tex2Dlod(_PaintTex, float4(uvInk, 0, 0)).a * smoothstep(0.05, _InkFade, sp.z);
                    colP = lerp(colP, _InkColor.rgb, saturate(inkP * _LineGain));

                    // Painted paper: low-contrast mottling and brush streaks fixed to the room, applied as a multiplier so dark
                    // areas stay dark (an additive cream layer showed as grey clouds over them).
                    float mottleP = VNoise(roomP * 38.0) * 0.6 + VNoise(roomP * 110.0) * 0.4;
                    float brushP = VNoise(float2(roomP.x * 9.0, roomP.y * 80.0));
                    colP *= 1.0 + ((mottleP - 0.5) * 0.7 + (brushP - 0.5) * 0.4) * _Paper;

                    // Film-cel vignette: dark vintage edge where the camera picture ends.
                    float vigP = smoothstep(0.0, _VigWidth, sp.z);
                    float3 edgeCol = lerp(_VigColor.rgb, wash * 0.4, _VigWash);
                    colP = lerp(edgeCol, colP, vigP);

                    colP = ToDisplayLinear(pow(saturate(colP), _Gamma));

                    float rP = length(suvP - 0.5) * 1.4 + (VNoise(roomP * 30.0) - 0.5) * 0.25;
                    float revealP = 1.0 - smoothstep(_Reveal * 1.6 - 0.15, _Reveal * 1.6, rP);
                    float3 fpP;
                    float faP;
                    Film(i.pos.xy, suvP, roomP, bsP, revealP, 0.0, fpP, faP);
                    return fixed4(fpP + (1.0 - faP) * (colP * revealP), faP + (1.0 - faP) * revealP);
                }


                float bs = _BoilStep;
                float2 room = float2(yaw01 * 6.2831853, tanPitch);      // room-fixed plane for texture (about 1 unit per radian)
                float2 suv = i.pos.xy / _ScreenParams.xy;               // head-locked, for the film layer
                float exposure = Exposure();

                // --- Boil: the ink lookup wobbles a little, re-rolled at each step. Fills are not displaced.
                float2 wob = (float2(VNoise(room * 90.0 + bs * 3.7), VNoise(room * 90.0 + 41.0 + bs * 5.3)) - 0.5) * 2.0;
                float lineVar = VNoise(room * 55.0 + bs * 7.3);        // thick/thin along the line
                float2 texel = _SceneTex_TexelSize.xy;
                // Beyond the camera picture the taps spread wide: a soft painted backdrop from the picture border, no ink.
                float2 o = texel * _LineWidth * (0.65 + 0.7 * lineVar) * lerp(16.0, 1.0, wInk);
                float2 uvW = sp.xy + wob * texel * _Wobble * wInk;

                // --- Five taps: centre for the fill, four wobbled ones for flattening and the edges.
                float3 c0 = Tap(sp.xy);
                float3 cr = Tap(uvW + float2(o.x, 0));
                float3 cl = Tap(uvW - float2(o.x, 0));
                float3 cu = Tap(uvW + float2(0, o.y));
                float3 cd = Tap(uvW - float2(0, o.y));
                // Wide flattening taps (separate from the ink taps) so sensor noise in dim rooms does not flip the bands.
                // Beyond the picture the taps spread over a wide area in every direction (about 9% of the picture), so the clamped border
                // row does not smear into vertical streaks.
                float2 o2 = texel * 3.5 + float2(0.09, 0.09) * (1.0 - wInk);
                float3 wide = (Tap(sp.xy + float2(o2.x, o2.y)) + Tap(sp.xy + float2(-o2.x, o2.y)) + Tap(sp.xy + float2(o2.x, -o2.y)) + Tap(sp.xy - o2)) * 0.25;
                // Outside the picture the clamped border row repeats along the border, so also average a long row of taps
                // along it (about +-15% of the picture wide) to melt the streaks into soft colour patches.
                [branch] if (wInk < 0.999)
                {
                    float3 row = float3(0, 0, 0);
                    for (int kk = -3; kk <= 3; kk++)
                        row += Tap(sp.xy + float2(kk * 0.05, -0.06 * (1.0 - wInk)));
                    wide = lerp(wide, (wide + row / 7.0) * 0.5, 1.0 - wInk);
                }
                float3 flatc = lerp(wide, (c0 + wide * 2.0 + (cr + cl + cu + cd) * 0.25) / 4.0, wInk) * exposure;   // the border pixel itself fades out beyond the picture

                // --- Cel fill: posterised brightness, real hue, faded.
                float l = Lum3(flatc);
                // Cel fill from the SAME five-tone palette and band steps as the passthrough colour map (CupheadRamp),
                // so this picture and the system passthrough around it are one continuous look with no visible border.
                float q = pow(saturate(l * _Gain), _ToneGamma) * 5.0;
                float bandIdx = min(4.0, floor(q));
                float stepAmt = smoothstep(1.0 - _BandSoft, 1.0, frac(q));
                float3 rgb = lerp(Pal(bandIdx), Pal(min(4.0, bandIdx + 1.0)), stepAmt);
                float tone = saturate(q / 5.0);
                // Optional hint of the real hue (0 = none, so the colours match the passthrough exactly).
                rgb *= lerp(float3(1, 1, 1), clamp(flatc / (l + 0.04), 0.6, 1.5), _Sat);

                // --- Paper / gouache: broad mottling fixed to the room; a finer brush octave re-rolled with the boil.
                float mottle = VNoise(room * 38.0) * 0.6 + VNoise(room * 110.0) * 0.4;
                float brush = VNoise(float2(room.x * 9.0, room.y * 80.0) + bs * 0.37);
                float fibre = Hash21(floor(room * 700.0) + bs);
                rgb *= 1.0 + _Paper * ((mottle - 0.5) * 0.45 + (brush - 0.5) * 0.28 + (fibre - 0.5) * 0.1) * (0.5 + tone);

                // --- Ink outlines: brightness and colour edges, thick and thin, with small breaks.
                float gx = (Lum3(cr) - Lum3(cl)) * exposure;
                float gy = (Lum3(cu) - Lum3(cd)) * exposure;
                float chroma = length(cr - cl) + length(cu - cd);
                float edge = sqrt(gx * gx + gy * gy) + _ChromaEdge * chroma * 0.5 * exposure;
                float lo = _LineLo * (1.35 - 0.7 * lineVar);
                float ink = smoothstep(lo, max(_LineHi, lo + 0.02), edge);
                ink *= step(_Gap, VNoise(room * 170.0 + bs * 2.9)) * wInk;
                rgb = lerp(rgb, _InkColor.rgb, saturate(ink * _LineGain));

                // --- Colour and ink exist only where the camera sees (and fade towards the picture's border); the old-film
                // layer below does not depend on the camera at all, so it covers the whole view with no frame.
                rgb = pow(saturate(rgb), _Gamma);
                rgb = ToDisplayLinear(rgb);

                // --- Entering effect: ink spreads from the centre of the view with a noisy edge.
                float r = length(suv - 0.5) * 1.4 + (VNoise(room * 30.0) - 0.5) * 0.25;
                float reveal = 1.0 - smoothstep(_Reveal * 1.6 - 0.15, _Reveal * 1.6, r);
                float alphaC = reveal;   // opaque everywhere: this overlay draws the whole view, nothing of the system passthrough shows

                float3 fp;
                float fa;
                Film(i.pos.xy, suv, room, bs, reveal, 1.0, fp, fa);

                float3 base = rgb * alphaC;
                return fixed4(fp + (1.0 - fa) * base, fa + (1.0 - fa) * alphaC);
            }
            ENDCG
        }
    }
}
