Shader "PawsOnHand/KotekCienDloni"
{
    Properties
    {
        _Color ("Shadow Color", Color) = (0, 0, 0, 0.2)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float radius = length((input.uv - 0.5) * 2.0);
                float softness = 1.0 - smoothstep(0.12, 1.0, radius);
                return fixed4(_Color.rgb, _Color.a * softness);
            }
            ENDCG
        }
    }
    Fallback Off
}
