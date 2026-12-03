Shader "AFTERBEAT/Wuxia/Particle"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Intensity("Intensity", Range(0,3)) = 1
        _Softness("Soft radial dust", Range(0,1)) = 0
        _HotCore("Warm white steel core", Range(0,1)) = 0
        _UseMaterialTint("Use system palette instead of particle RGB", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "WuxiaParticle"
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
                half _Softness;
                half _HotCore;
                half _UseMaterialTint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Palette-bound systems deliberately take RGB from their material rather than
                // depending on mesh-particle color packing; alpha still comes from the particle
                // lifetime. Ordinary meshes retain full vertex tint.
                output.color.rgb = lerp(input.color.rgb * _BaseColor.rgb, _BaseColor.rgb, _UseMaterialTint);
                output.color.a = input.color.a * _BaseColor.a;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half radial = saturate(1 - dot(input.uv - .5, input.uv - .5) * 4);
                half alpha = input.color.a * lerp(1, radial * radial, _Softness);
                clip(alpha - .001);
                half core = pow(saturate(1 - abs(input.uv.x - .5) * 2), 6) * _HotCore;
                half3 color = lerp(input.color.rgb * _Intensity, half3(1.65, 1.5, 1.19), core * .8);
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
