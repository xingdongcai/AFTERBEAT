Shader "AFTERBEAT/UI/InkText"
{
    Properties
    {
        _MainTex ("Font atlas / wordmark", 2D) = "white" {}
        // Caller already linearizes the display color. A Color property would make
        // Unity linearize it again when binding uniforms; Vector keeps raw RGBA.
        _InkColor ("Ink or paper RGBA (linear input)", Vector) = (1,1,1,1)
        _Dryness ("Dry brush gaps", Range(0,0.35)) = 0.12
        _Grain ("Pigment variation", Range(0,0.25)) = 0.08
        _InkSpread ("Pigment edge weight", Range(0,0.3)) = 0.1
        _GrainScale ("Fiber scale", Range(0.1,2)) = 0.65
        [Toggle] _PreserveTextureRGB ("Preserve wordmark color", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _InkColor;
            float _Dryness, _Grain, _InkSpread, _GrainScale, _PreserveTextureRGB;
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 ink : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 ink : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output; output.position=UnityObjectToClipPos(input.vertex);
                output.uv=input.uv; output.ink=input.ink; return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float Noise(float2 p)
            {
                float2 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }
            float4 Frag(Varyings input) : SV_Target
            {
                float4 source=tex2D(_MainTex,input.uv);
                float2 stepUV=_MainTex_TexelSize.xy;
                float neighbour=(tex2D(_MainTex,input.uv+float2(stepUV.x,0)).a+tex2D(_MainTex,input.uv-float2(stepUV.x,0)).a+
                                 tex2D(_MainTex,input.uv+float2(0,stepUV.y)).a+tex2D(_MainTex,input.uv-float2(0,stepUV.y)).a)*0.25;
                float coverage=max(source.a,neighbour*_InkSpread);
                // Stable pigment in local lettering coordinates; no time, emission, additive
                // pass, glow, or bright outline. Dryness only removes existing coverage.
                float fiber=Noise(input.ink*float2(.19,1.7)*_GrainScale);
                float grain=Noise(input.ink*_GrainScale);
                coverage*=lerp(1,smoothstep(.16,.56,fiber),_Dryness);
                float3 color=lerp(_InkColor.rgb,source.rgb*_InkColor.rgb,_PreserveTextureRGB);
                color*=1-_Grain*(1-grain);
                return float4(color,coverage*_InkColor.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
