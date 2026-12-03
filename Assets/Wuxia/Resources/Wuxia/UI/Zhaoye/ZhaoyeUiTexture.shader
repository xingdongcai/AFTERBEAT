Shader "AFTERBEAT/Wuxia/ZhaoyeUiTexture"
{
    Properties { _MainTex ("UI image", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                // sRGB texture sampling decodes RGB in Linear projects; tint is already
                // linear. Leave alpha unchanged and let the framebuffer encode once.
                // Unlike Internal-GUITexture, vertex white is neutral (no 2x multiplier).
                return tex2D(_MainTex, input.uv) * input.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
