Shader "Floret/MinecraftBlock"
{
    // Block models of the Minecraft filter: vertex colour = block colour, face shading like the game (top 1.0,
    // front/back 0.8, sides 0.6, bottom 0.5), small texel noise per face and a darker rim where blocks meet.
    Properties
    {
        _Brightness ("Brightness", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        ZWrite On
        ZTest LEqual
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
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 col : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _Brightness;

            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.n = v.normal;             // model space: z is the depth axis
                o.col = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = i.n;
                float shade = n.y > 0.5 ? 1.0 : (n.y < -0.5 ? 0.5 : (abs(n.z) > 0.5 ? 0.8 : 0.6));
                float2 texel = floor(i.uv * 4.0);
                float h = Hash21(texel + i.col.a * 91.0);
                float tex = 1.0 + (h - 0.5) * 0.2;
                if (Hash21(texel * 3.0 + i.col.a * 17.0 + 1.3) > 0.9) tex *= 0.85;
                float2 e = min(i.uv, 1.0 - i.uv);
                float rim = min(e.x, e.y) < 0.045 ? 0.8 : 1.0;
                return fixed4(saturate(i.col.rgb * shade * tex * rim * _Brightness), 1.0);
            }
            ENDCG
        }
    }
}
