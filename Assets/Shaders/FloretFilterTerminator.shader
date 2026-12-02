Shader "Floret/FilterTerminator"
{
    // Red-monochrome camera feed for one eye (the Terminator HUD look): luminance -> contrast -> red ramp.
    // Same _MainTex/_Eye contract as Floret/CameraFeed. _Contrast/_Brightness use the same -1..1 scale as
    // Floret.RedRamp.Tone, which also builds the system passthrough colour map, so the periphery matches.
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Eye ("Eye (0 left, 1 right)", Float) = 0
        _Feather ("Edge fade, fraction of the image", Range(0, 0.4)) = 0.12
        _Lift ("Shadow lift (gamma, <1 brightens shadows)", Range(0.3, 1.5)) = 0.55
        _Contrast ("Contrast (-1..1)", Range(-1, 1)) = 0.25
        _Brightness ("Brightness (-1..1)", Range(-1, 1)) = 0.08
        _OutGamma ("Output gamma (ramp is defined in display space)", Range(1, 2.6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "FloretRamp.cginc"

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            UNITY_DECLARE_TEX2D(_MainTex);
            float _Eye;
            float _Feather;
            float _Lift;
            float _FloretExposure;   // global, set by AutoExposure
            float _Contrast;
            float _Brightness;
            float _OutGamma;

            fixed4 Feather(float2 uv, fixed3 rgb)
            {
                float e = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float a = smoothstep(0.0, max(_Feather, 0.0001), e);
                return fixed4(rgb * a, a);
            }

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

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(abs(unity_StereoEyeIndex - _Eye) < 0.5 ? 1.0 : -1.0);

                float3 c = UNITY_SAMPLE_TEX2D(_MainTex, i.uv).rgb;
                float g = dot(c, float3(0.299, 0.587, 0.114));
                g = saturate(g * (_FloretExposure > 0.0 ? _FloretExposure : 1.0));
                g = pow(max(g, 0.0001), _Lift);
                g = saturate((g - 0.5) * (1.0 + _Contrast) + 0.5 + _Brightness);
                float3 rgb = pow(FloretRedRamp(g), _OutGamma);
                return Feather(i.uv, rgb);
            }
            ENDCG
        }
    }
}
