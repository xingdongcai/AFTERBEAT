Shader "Wuxia/DuskSky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.30,.35,.39,1)
        _Zenith ("Zenith", Color) = (.08,.13,.20,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Horizon, _Zenith;
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(vertex.xyz);
                output.direction=vertex.xyz;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float elevation=saturate(normalize(input.direction).y);
                return half4(lerp(_Horizon.rgb,_Zenith.rgb,smoothstep(-.025,.3,elevation)),1);
            }
            ENDHLSL
        }
    }
}
