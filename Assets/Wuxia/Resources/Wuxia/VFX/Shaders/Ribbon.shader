Shader "AFTERBEAT/Wuxia/BladeRibbon"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Intensity("Intensity", Range(0,3)) = 1.15
        _Breakup("Dry ink breakup", Range(0,1)) = .72
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+1" "IgnoreProjector"="True" }
        Pass
        {
            Name "BladeRibbon"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensity;
                half _Breakup;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _BaseColor;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                // Longitudinal grain follows the real blade, without a detached brush sprite.
                half grain = .5 + .5 * sin(uv.y * 153 + sin(uv.y * 47) * 2.4 + uv.x * 21);
                half holes = smoothstep(.16, .59, grain + uv.x * .28);
                half ink = lerp(1, holes, _Breakup * (1 - uv.x * .55));
                half endFade = smoothstep(0, .12, uv.x) * smoothstep(0, .12, uv.y);
                half tip = smoothstep(.85, .96, uv.y) * (1 - smoothstep(.987, 1, uv.y));
                half leading = smoothstep(.9, 1, uv.x) * .28;
                half alpha = input.color.a * ink * endFade;
                clip(alpha - .001);
                half3 color = input.color.rgb * (_Intensity + tip * .46 + leading);
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
