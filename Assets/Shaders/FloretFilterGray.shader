Shader "Floret/FilterGrayscale"
{
    // Black-and-white, high-contrast camera feed for one eye (the HUD filter's look).
    // Same _MainTex/_Eye contract as Floret/CameraFeed. _Contrast and _Brightness use the same -1..1 scale as
    // OVRPassthroughLayer.SetBrightnessContrastSaturation, so the system passthrough at the periphery can match.
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Eye ("Eye (0 left, 1 right)", Float) = 0
        _Feather ("Edge fade, fraction of the image", Range(0, 0.4)) = 0.12
        _Contrast ("Contrast (-1..1)", Range(-1, 1)) = 0.15
        _Brightness ("Brightness (-1..1)", Range(-1, 1)) = 0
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
            float _Contrast;
            float _Brightness;

            // The camera image covers only the middle of the view. Fading its border (premultiplied alpha) lets it
            // melt into the system passthrough around it, so the filtered view has no visible window edge.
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

                fixed3 c = UNITY_SAMPLE_TEX2D(_MainTex, i.uv).rgb;
                float g = dot(c, float3(0.299, 0.587, 0.114));
                g = (g - 0.5) * (1.0 + _Contrast) + 0.5 + _Brightness;
                g = saturate(g);
                return Feather(i.uv, fixed3(g, g, g));
            }
            ENDCG
        }
    }
}
