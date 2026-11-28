Shader "Hidden/PawsOnHand/ObrotNagrania"
{
    Properties { _MainTex ("Film", 2D) = "white" {} }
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
            fixed4 frag(v2f_img input) : SV_Target
            {
                return tex2D(_MainTex, float2(1.0 - input.uv.y, input.uv.x));
            }
            ENDCG
        }
    }
    Fallback Off
}
