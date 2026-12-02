Shader "Floret/MatrixRain"
{
    // The Matrix look, drawn over the (green-tinted) system passthrough:
    //  1. Scene stipple: everything in view, people included, is drawn as a fine stipple of tiny glyph dots whose
    //     density follows the camera picture's brightness (an ASCII halftone). Faces, clothes and walls read as
    //     continuous shaded surfaces; dark areas stay dark.
    //  2. Contour lines: thin glowing lines along the edges of objects (pixel-level edge detection).
    //  3. Falling rain on top, quieter: bold mosaic columns in front, fine 0/1 behind.
    // Drawn on the inside of a sphere that follows the head position (not its rotation), so everything is fixed to the
    // room's directions. Works in yaw and tan(pitch): a cylinder whose columns stay vertical.
    // Output is premultiplied alpha so the compositor shows it over the passthrough layer.
    Properties
    {
        _Columns ("Rain columns around the head", Float) = 200
        _Speed ("Fall speed multiplier", Float) = 1
        _Density ("Share of columns raining", Range(0, 1)) = 0.75
        _Color ("Code colour", Color) = (0.1, 1, 0.3, 1)
        _HeadColor ("Head / highlight colour", Color) = (0.85, 1, 0.9, 1)
        _Gain ("Rain brightness", Range(0, 2)) = 0.6
        _Gamma ("Output gamma", Range(1, 2.6)) = 1.6
        _Reveal ("Entering effect 0..1", Range(0, 1)) = 1
        _FillGain ("Stipple brightness", Range(0, 3)) = 2.2
        _FillScale ("Stipple grid: columns relative to the rain", Range(1, 8)) = 4
        _FillGamma ("Stipple shading curve (<1 lifts shadows)", Range(0.3, 2)) = 1.3
        _DarkCut ("Brightness below which nothing is drawn", Range(0, 0.5)) = 0.08
        _LevelHi ("Brightness that gives full stipple density", Range(0.1, 1)) = 0.7
        _LevelMax ("Cap on stipple density", Range(0.2, 1)) = 1.0
        _LineGain ("Contour line brightness", Range(0, 3)) = 1.6
        _LineLo ("Edge strength where lines begin", Range(0, 1)) = 0.12
        _LineHi ("Edge strength where lines are full", Range(0, 1)) = 0.3
        _LineWidth ("Contour line width in camera pixels", Range(0.5, 4)) = 1.5
        _BodyGain ("Whole body / animal: exposure multiplier", Range(1, 6)) = 2.5
        _FaceGain ("Face: exposure multiplier", Range(1, 6)) = 1.3
        _FaceDark ("Face: brightness below which nothing is drawn", Range(0, 0.3)) = 0.02
        _FaceHi ("Face: brightness that gives full density", Range(0.1, 1)) = 0.32
        _FaceGamma ("Face: shading curve", Range(0.3, 1.5)) = 0.8
        _FaceMax ("Face: cap on stipple density", Range(0.3, 1)) = 0.95
        _FaceLine ("Face: contour line strength (0 = none)", Range(0, 1)) = 0.5
        _FaceRain ("Face: rain strength over the face", Range(0, 1)) = 0.3
        _RainDark ("Rain brightness over dark scene", Range(0, 1.5)) = 0.3
        _RainBright ("Rain brightness over bright scene", Range(0.5, 3)) = 1.7
        _SceneTex ("Camera image (set by MatrixRain)", 2D) = "black" {}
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

            float _Columns, _Speed, _Density, _Gain, _Gamma, _Reveal;
            float _FillGain, _FillScale, _FillGamma, _DarkCut, _LevelHi, _LevelMax;
            float _LineGain, _LineLo, _LineHi, _LineWidth, _RainDark, _RainBright;
            float _FaceGain, _FaceDark, _FaceHi, _FaceGamma, _FaceMax, _FaceLine, _FaceRain, _BodyGain;

            // Faces found by the person detector, as ellipses in the rain's coordinates:
            // (centre yaw, centre tan(pitch), radius yaw, radius tan). Set per frame by MatrixRain.
            float4 _Faces[3];
            float4 _Bodies[3];      // the whole body or animal, same order and count as _Faces
            float _FaceCount;
            fixed4 _Color, _HeadColor;

            // Camera image and where it sits in the room (set per frame by MatrixRain).
            sampler2D _SceneTex;
            float4 _SceneTex_TexelSize;
            float4x4 _CamRot;           // world direction -> camera direction (inverse of the capture rotation)
            float4 _CamA;               // picture position = (a + b * x/z, c + d * y/z)
            float _SceneOn;
            float _FloretExposure;      // global, set by AutoExposure

            float Hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Hash31(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            // One glyph inside its cell. uv is 0..1 across the cell. style 0 = mosaic, 1 = binary 0/1.
            float Glyph(float style, float seed, float2 uv)
            {
                float2 p = (uv - float2(0.14, 0.10)) / float2(0.72, 0.80);
                if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0) return 0.0;

                if (style < 0.5)
                {
                    // Mosaic: 5x7 random pixels, biased to a vertical stroke, small gaps between pixels.
                    float2 grid = p * float2(5.0, 7.0);
                    float2 g = floor(grid);
                    float2 f = frac(grid);
                    float bias = abs(g.x - 2.0) < 0.5 ? 0.3 : 0.0;
                    float on = step(0.5 - bias, Hash31(float3(g, seed)));
                    float gap = step(0.12, f.x) * step(0.12, f.y);
                    return on * gap;
                }

                // Binary: a 0 (ring) or a 1 (bar with a small flag).
                float2 q = p - 0.5;
                float isOne = step(0.5, Hash21(float2(seed, 3.7)));
                float ring = abs(length(q / float2(0.34, 0.46)) - 1.0) < 0.28 ? 1.0 : 0.0;
                float bar = abs(q.x) < 0.09 ? 1.0 : 0.0;
                float flag = (q.y > 0.18 && q.x < 0.0 && q.x > -0.22 && abs(q.y - 0.18 + q.x * 0.9) < 0.1) ? 1.0 : 0.0;
                return isOne > 0.5 ? max(bar, flag) : ring;
            }

            // Where a room direction lands in the camera picture. Returns (u, v, weight): weight is 0 outside the
            // camera's view and fades in over the picture's border, so nothing has a hard edge.
            float3 ScenePoint(float yaw01, float tanPitch)
            {
                if (_SceneOn < 0.5) return float3(0.0, 0.0, 0.0);
                float a = (yaw01 - 0.5) * 6.2831853;
                float3 dc = mul((float3x3)_CamRot, float3(sin(a), tanPitch, cos(a)));
                if (dc.z < 0.1) return float3(0.0, 0.0, 0.0);
                float2 vp = float2(_CamA.x + _CamA.y * dc.x / dc.z, _CamA.z + _CamA.w * dc.y / dc.z);
                float edge = min(min(vp.x, 1.0 - vp.x), min(vp.y, 1.0 - vp.y));
                if (edge <= 0.0) return float3(0.0, 0.0, 0.0);
                return float3(vp, saturate(edge / 0.08));
            }

            float Lum(float2 uv)
            {
                return dot(tex2Dlod(_SceneTex, float4(uv, 0, 0)).rgb, float3(0.299, 0.587, 0.114));
            }

            float Exposure() { return _FloretExposure > 0.0 ? _FloretExposure : 1.0; }

            // Cheap lookup for the rain: (brightness 0..1, weight).
            float2 SceneBrightness(float yaw01, float tanPitch)
            {
                float3 sp = ScenePoint(yaw01, tanPitch);
                if (sp.z <= 0.0) return float2(0.0, 0.0);
                return float2(saturate(Lum(sp.xy) * Exposure()), sp.z);
            }

            // One layer of rain columns. Returns (colour * intensity, intensity).
            float4 Rain(float yaw01, float tanPitch, float cols, float seed, float speedMul, float gain, float style)
            {
                float colF = yaw01 * cols;
                float colId = floor(colF);
                float cu = frac(colF);

                float cellH = 1.35 * 6.2831853 / cols;      // row height in tan units
                float rowF = tanPitch / cellH;
                float rowId = floor(rowF);
                float cv = frac(rowF);

                // Entering effect: columns switch on one after another as _Reveal grows.
                if (Hash11(colId * 1.7 + seed) > _Density * _Reveal) return float4(0, 0, 0, 0);

                float speed = lerp(5.0, 18.0, Hash11(colId * 3.1 + seed)) * _Speed * speedMul;   // rows per second
                float len = lerp(10.0, 40.0, Hash11(colId * 5.3 + seed));
                const float LOOP = 64.0;
                float phase = Hash11(colId * 7.7 + seed) * 7.0;
                float head = frac(phase - _Time.y * speed / LOOP) * LOOP;
                float dist = frac((rowId - head) / LOOP) * LOOP;        // rows above the head (the trail)
                if (dist > len) return float4(0, 0, 0, 0);

                float trail = pow(1.0 - dist / len, 1.6);
                float isHead = dist < 1.0 ? 1.0 : 0.0;

                // Glyphs re-roll slowly so trails shimmer.
                float roll = floor(_Time.y * 0.9 + Hash21(float2(colId, rowId)) * 7.0);
                float seedG = roll + Hash21(float2(rowId, colId * 0.37)) * 100.0 + seed * 13.0;
                float glyph = Glyph(style, seedG, float2(cu, cv));
                if (glyph <= 0.0) return float4(0, 0, 0, 0);

                float intensity = (isHead > 0.5 ? 1.6 : trail) * glyph * gain;

                // Bolder where the camera sees something bright, fainter where it is dark.
                float2 scene = SceneBrightness((colId + 0.5) / cols, (rowId + 0.5) * cellH);
                float boost = lerp(_RainDark, _RainBright, smoothstep(0.04, 0.5, scene.x));
                intensity *= lerp(1.0, boost, scene.y);

                float3 tint = isHead > 0.5 ? _HeadColor.rgb : _Color.rgb;
                return float4(tint * intensity, intensity);
            }

            // 0..1: how much this direction is inside a detected face. Soft edge, so there is no visible outline of the
            // face area; the stipple just gets denser and brighter towards the face.
            float FaceMask(float yaw01, float tanPitch)
            {
                float m = 0.0;
                for (int i = 0; i < 3; i++)
                {
                    if (i >= (int)_FaceCount) break;
                    float4 f = _Faces[i];
                    float dy = (yaw01 - f.x) / max(f.z, 0.0001);
                    float dt = (tanPitch - f.y) / max(f.w, 0.0001);
                    m = max(m, 1.0 - smoothstep(0.7, 1.25, sqrt(dy * dy + dt * dt)));
                }
                return m;
            }

            // 0..1: how much this direction is inside a detected body (or animal). A wide soft edge: the person is lifted
            // out of the scene as a whole, without any outline.
            float BodyMask(float yaw01, float tanPitch)
            {
                float m = 0.0;
                for (int i = 0; i < 3; i++)
                {
                    if (i >= (int)_FaceCount) break;
                    float4 b = _Bodies[i];
                    if (b.z <= 0.0 || b.w <= 0.0) continue;
                    float dy = (yaw01 - b.x) / b.z;
                    float dt = (tanPitch - b.y) / b.w;
                    m = max(m, 1.0 - smoothstep(0.55, 1.15, sqrt(dy * dy + dt * dt)));
                }
                return m;
            }

            // Scene stipple: a fine grid of cells, each with 3x4 tiny dots; a dot is lit when a hash is below the
            // cell's brightness, so shading is carried by dot density (an ASCII halftone of the camera picture).
            // Over a face the exposure is raised and the density curve opened up, so the face reads clearly.
            float4 SceneStipple(float yaw01, float tanPitch)
            {
                if (_SceneOn < 0.5) return float4(0, 0, 0, 0);

                float cols = _Columns * _FillScale;
                float colF = yaw01 * cols;
                float colId = floor(colF);
                float cu = frac(colF);
                float cellH = 1.35 * 6.2831853 / cols;
                float rowF = tanPitch / cellH;
                float rowId = floor(rowF);
                float cv = frac(rowF);

                float3 sp = ScenePoint((colId + 0.5) / cols, (rowId + 0.5) * cellH);
                if (sp.z <= 0.0) return float4(0, 0, 0, 0);

                float l = Lum(sp.xy) * Exposure();
                float cellYaw = (colId + 0.5) / cols, cellTan = (rowId + 0.5) * cellH;
                // A detected person or animal is lifted out of the scene: exposure up over the whole body.
                if (_FaceCount > 0.5) l *= lerp(1.0, _BodyGain, BodyMask(cellYaw, cellTan));
                float levelScene = min(pow(saturate((l - _DarkCut) / max(_LevelHi - _DarkCut, 0.01)), _FillGamma), _LevelMax);

                float face = FaceMask(cellYaw, cellTan);
                float level = levelScene;
                if (face > 0.0)
                {
                    float lf = l * _FaceGain;
                    float levelFace = min(pow(saturate((lf - _FaceDark) / max(_FaceHi - _FaceDark, 0.01)), _FaceGamma), _FaceMax);
                    level = lerp(levelScene, levelFace, face);
                }
                if (level <= 0.0) return float4(0, 0, 0, 0);

                // 3x4 dots per cell, re-rolled a few times a second so the stipple shimmers a little.
                float2 grid = float2(cu, cv) * float2(3.0, 4.0);
                float2 g = floor(grid);
                float2 f = frac(grid);
                float roll = floor(_Time.y * 3.0 + Hash21(float2(colId, rowId)) * 5.0);
                float on = step(Hash31(float3(g + float2(colId, rowId) * 7.0, roll)), level);
                float dotMask = step(0.18, f.x) * step(0.18, f.y);   // small gaps keep the dots separate

                float intensity = on * dotMask * (0.3 + 0.7 * level) * sp.z * _FillGain * _Reveal;
                float3 tint = lerp(_Color.rgb, _HeadColor.rgb, level * level * 0.5);
                return float4(tint * intensity, intensity);
            }

            // Thin glowing contour lines at object edges, from the picture's brightness gradient at pixel resolution.
            float4 ContourLine(float yaw01, float tanPitch)
            {
                float3 sp = ScenePoint(yaw01, tanPitch);
                if (sp.z <= 0.0) return float4(0, 0, 0, 0);

                float2 o = _SceneTex_TexelSize.xy * _LineWidth;
                float e = Exposure();
                float gx = (Lum(sp.xy + float2(o.x, 0)) - Lum(sp.xy - float2(o.x, 0))) * e;
                float gy = (Lum(sp.xy + float2(0, o.y)) - Lum(sp.xy - float2(0, o.y))) * e;
                float lineAmount = smoothstep(_LineLo, _LineHi, sqrt(gx * gx + gy * gy));
                // Fewer contour lines over a face: they cut up the stipple that draws it.
                lineAmount *= lerp(1.0, _FaceLine, FaceMask(yaw01, tanPitch));
                float intensity = lineAmount * sp.z * _LineGain * _Reveal;
                return float4(lerp(_Color.rgb, _HeadColor.rgb, 0.35) * intensity, intensity);
            }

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

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 centre = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float3 d = normalize(i.wpos - centre);
                float yaw01 = atan2(d.x, d.z) * 0.15915494 + 0.5;
                float tanPitch = d.y / max(length(d.xz), 0.0001);
                float fade = saturate((2.2 - abs(tanPitch)) / 0.8);        // fade out toward the poles

                float4 stipple = SceneStipple(yaw01, tanPitch);
                float4 lines = ContourLine(yaw01, tanPitch);
                // Rain: fine binary 0/1 behind (dim), bold mosaic glyphs in front.
                float4 back = Rain(yaw01, tanPitch, _Columns * 1.8, 17.0, 0.7, 0.45 * _Gain, 1.0);
                float4 front = Rain(yaw01, tanPitch, _Columns, 0.0, 1.0, _Gain, 0.0);

                // Falling code over a face would hide it: let it fade back there.
                float rainKeep = lerp(1.0, _FaceRain, FaceMask(yaw01, tanPitch));
                back *= rainKeep;
                front *= rainKeep;

                float3 col = (stipple.rgb + lines.rgb + back.rgb + front.rgb) * fade;
                float alpha = saturate(max(max(stipple.a, lines.a), max(back.a, front.a))) * fade;
                col = pow(saturate(col), _Gamma);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
