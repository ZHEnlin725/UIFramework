Shader "UIFramework/PopupBackgroundBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _BlurStep;
            float _SourceIsScreenshot;

            half4 Frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = lerp(uv.y, 1.0 - uv.y, _SourceIsScreenshot);
                #endif
                float2 stepUV = _BlurStep.xy;
                half3 color = tex2D(_MainTex, uv).rgb * 0.227027h;
                color += (tex2D(_MainTex, uv - stepUV * 1.384615).rgb +
                          tex2D(_MainTex, uv + stepUV * 1.384615).rgb) * 0.316216h;
                color += (tex2D(_MainTex, uv - stepUV * 3.230769).rgb +
                          tex2D(_MainTex, uv + stepUV * 3.230769).rgb) * 0.070270h;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
