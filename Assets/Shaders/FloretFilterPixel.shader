Shader "Floret/FilterPixelArt"
{
    // Retro pixel-art look for one eye: the camera image is cut into big square cells, each cell gets one flat
    // colour limited to a few levels per channel, with a light ordered dither between levels (8-bit game feel).
    // Same _MainTex/_Eye contract as Floret/CameraFeed.
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Eye ("Eye (0 left, 1 right)", Float) = 0
        _Feather ("Edge fade, fraction of the image", Range(0, 0.4)) = 0.12
        _Columns ("Pixel columns across the image", Float) = 160
        _Rows ("Pixel rows across the image", Float) = 120
        _Levels ("Colour levels per channel", Float) = 5
        _Saturation ("Saturation boost", Float) = 1.15
        _Gain ("Exposure gain before quantizing", Float) = 1.8
        _Gamma ("Shadow lift (lower = brighter shadows)", Float) = 0.6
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
            float _Columns;
            float _Rows;
            float _Levels;
            float _Saturation;
            float _Gain;
            float _Gamma;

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

            // 4x4 ordered dither threshold in 0..1.
            float Bayer4(float2 cell)
            {
                const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                int x = (int)fmod(cell.x, 4.0);
                int y = (int)fmod(cell.y, 4.0);
                return (m[y * 4 + x] + 0.5) / 16.0;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(abs(unity_StereoEyeIndex - _Eye) < 0.5 ? 1.0 : -1.0);

                float2 grid = float2(_Columns, _Rows);
                float2 cell = floor(i.uv * grid);
                float2 uv = (cell + 0.5) / grid;
                float3 c = UNITY_SAMPLE_TEX2D(_MainTex, uv).rgb;

                // Lift dark rooms first, otherwise most cells fall to black before the palette step.
                c = saturate(pow(max(c, 0.0001), _Gamma) * _Gain);
                float g = dot(c, float3(0.299, 0.587, 0.114));
                c = saturate(lerp(float3(g, g, g), c, _Saturation));

                float steps = max(_Levels - 1.0, 1.0);
                float d = Bayer4(cell) - 0.5;
                c = floor(c * steps + 0.5 + d * 0.35) / steps;
                return Feather(i.uv, saturate(c));
            }
            ENDCG
        }
    }
}
