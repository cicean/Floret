Shader "Floret/ObjectOutline"
{
    // White traced outline of the object inside a box: Sobel edges of the camera crop, solid where strong and dashed
    // where weak, drawn on radially (_Progress) and faded (_Alpha). _Rect = crop in image viewport coordinates (y up).
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Rect ("Crop rect", Vector) = (0, 0, 1, 1)
        _Progress ("Draw-on 0..1", Range(0, 1)) = 1
        _Alpha ("Opacity", Range(0, 1)) = 1
        _Low ("Weak edge threshold", Range(0, 1)) = 0.16
        _High ("Strong edge threshold", Range(0, 1)) = 0.34
        _Step ("Sobel step in texels", Range(1, 6)) = 2
        _Tint ("Line colour", Color) = (0.96, 1, 0.98, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+2" }
        ZWrite Off
        Cull Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            UNITY_DECLARE_TEX2D(_MainTex);
            float4 _MainTex_TexelSize;
            float4 _Rect;
            float _Progress, _Alpha, _Low, _High, _Step;
            float4 _Tint;
            float _FloretExposure;   // global, set by AutoExposure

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

            float Lum(float2 uv)
            {
                float3 c = UNITY_SAMPLE_TEX2D(_MainTex, uv).rgb;
                float g = dot(c, float3(0.299, 0.587, 0.114));
                return sqrt(saturate(g * (_FloretExposure > 0.0 ? _FloretExposure : 1.0)));   // lift shadows a little
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = _Rect.xy + i.uv * _Rect.zw;
                float2 d = _MainTex_TexelSize.xy * _Step;

                float tl = Lum(uv + float2(-d.x,  d.y)), t = Lum(uv + float2(0,  d.y)), tr = Lum(uv + float2(d.x,  d.y));
                float l  = Lum(uv + float2(-d.x, 0)),                                    r  = Lum(uv + float2(d.x, 0));
                float bl = Lum(uv + float2(-d.x, -d.y)), b = Lum(uv + float2(0, -d.y)), br = Lum(uv + float2(d.x, -d.y));
                float gx = (tr + 2 * r + br) - (tl + 2 * l + bl);
                float gy = (tl + 2 * t + tr) - (bl + 2 * b + br);
                float e = length(float2(gx, gy)) * 0.25;

                // Ignore the very rim of the box, where the neighbours' edges would show.
                float2 q = abs(i.uv - 0.5) * 2.0;
                float rim = 1.0 - smoothstep(0.88, 0.99, max(q.x, q.y));

                float solid = smoothstep(_High, _High * 1.25, e);
                float weak = smoothstep(_Low, _Low * 1.25, e);
                float stripe = step(0.5, frac((i.uv.x + i.uv.y) * 26.0));
                float edgeLine = max(solid, weak * stripe) * rim;

                // Radial draw-on around the box centre, starting at the top.
                float2 p = i.uv - 0.5;
                float a = atan2(p.x, p.y);
                if (a < 0.0) a += 6.2831853;
                float reveal = step(a / 6.2831853, _Progress);

                float alpha = edgeLine * reveal * _Alpha;
                return fixed4(_Tint.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
