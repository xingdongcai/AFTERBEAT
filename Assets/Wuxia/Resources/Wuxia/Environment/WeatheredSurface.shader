Shader "Wuxia/WeatheredSurface"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Metallic smoothness", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0,1)) = .3
        _Metallic ("Metallic", Range(0,1)) = 0
        _MossSaturation ("Moss saturation", Range(0,1)) = .24
        _Cutoff ("Cutoff", Range(0,1)) = .5
        _MistColor ("Distance mist", Color) = (.44,.49,.53,1)
        _MistDensity ("Mist density", Float) = .028
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _MistColor;
            float _BumpScale, _Metallic, _Smoothness, _MossSaturation, _Cutoff, _MistDensity;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 tangentWS:TEXCOORD2; float2 uv:TEXCOORD3; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n=GetVertexNormalInputs(input.normalOS,input.tangentOS);
                output.positionCS=p.positionCS; output.positionWS=p.positionWS;
                output.normalWS=n.normalWS;
                output.tangentWS=half4(n.tangentWS,input.tangentOS.w*GetOddNegativeScale());
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return output;
            }
            half4 frag(Varyings input):SV_Target
            {
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                half moss=saturate((albedo.g-max(albedo.r,albedo.b)) * 12);
                half luminance=dot(albedo,half3(.2126,.7152,.0722));
                albedo=lerp(albedo,luminance.xxx,moss*(1-_MossSaturation));
                half4 metal=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,input.uv);
                half3 tangentNormal=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,input.uv),_BumpScale);
                half3 normal=normalize(input.normalWS);
                half3 tangent=normalize(input.tangentWS.xyz);
                half3 bitangent=cross(normal,tangent)*input.tangentWS.w;
                InputData lighting=(InputData)0;
                lighting.positionWS=input.positionWS;
                lighting.normalWS=normalize(TransformTangentToWorld(tangentNormal,half3x3(tangent,bitangent,normal)));
                lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord=TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI=SampleSH(lighting.normalWS);
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=albedo*_BaseColor.rgb;
                surface.metallic=metal.r*_Metallic;
                surface.smoothness=metal.a*_Smoothness;
                surface.normalTS=half3(0,0,1); surface.occlusion=1; surface.alpha=1;
                half4 color=UniversalFragmentPBR(lighting,surface);
                float mistDistance=distance(GetCameraPositionWS(),input.positionWS)*_MistDensity;
                float visibility=exp(-mistDistance*mistDistance);
                color.rgb=lerp(_MistColor.rgb,color.rgb,visibility);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
