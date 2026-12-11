Shader "Floret/Letterbox"
{
    // Fits a 4:3 camera image into the square model input without stretching it: the image sits in the
    // middle and the bars above and below are plain grey.
    Properties
    {
        _MainTex ("Camera Image", 2D) = "white" {}
        _Pad ("Bar height (fraction of the square)", Float) = 0.125
        _Crop ("Crop (x, y, width, height of the image, 0..1)", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Pad;
            float4 _Crop;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float v = (i.uv.y - _Pad) / (1.0 - 2.0 * _Pad);
                if (v < 0.0 || v > 1.0) return fixed4(0.447, 0.447, 0.447, 1);
                return fixed4(tex2D(_MainTex, float2(_Crop.x + i.uv.x * _Crop.z, _Crop.y + v * _Crop.w)).rgb, 1);
            }
            ENDCG
        }
    }
}
