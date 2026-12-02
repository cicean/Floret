Shader "Floret/ZoomCrop"
{
    // Magnified crop of the camera image in the red look, drawn inside a target's zoom box.
    // _Rect = (x, y, width, height) of the crop in image viewport coordinates (0..1, y up).
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Rect ("Crop rect", Vector) = (0, 0, 1, 1)
        _Lift ("Shadow lift (gamma, <1 brightens shadows)", Range(0.3, 1.5)) = 0.55
        _Contrast ("Contrast (-1..1)", Range(-1, 1)) = 0.25
        _Brightness ("Brightness (-1..1)", Range(-1, 1)) = 0.08
        _OutGamma ("Output gamma", Range(1, 2.6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent+1" }
        ZWrite Off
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
            float4 _Rect;
            float _Lift;
            float _FloretExposure;   // global, set by AutoExposure
            float _Contrast;
            float _Brightness;
            float _OutGamma;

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
                float2 uv = _Rect.xy + i.uv * _Rect.zw;
                float3 c = UNITY_SAMPLE_TEX2D(_MainTex, uv).rgb;
                float g = dot(c, float3(0.299, 0.587, 0.114));
                g = saturate(g * (_FloretExposure > 0.0 ? _FloretExposure : 1.0));
                g = pow(max(g, 0.0001), _Lift);
                g = saturate((g - 0.5) * (1.0 + _Contrast) + 0.5 + _Brightness);
                return fixed4(pow(FloretRedRamp(g), _OutGamma), 1);
            }
            ENDCG
        }
    }
}
