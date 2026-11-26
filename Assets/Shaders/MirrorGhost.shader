// The face in the mirror: an unlit, alpha-blended picture that flickers and tears a little, slightly
// desaturated and cold, as if it were really behind the glass.
Shader "TheLastNight/MirrorGhost"
{
    Properties
    {
        _MainTex ("Face", 2D) = "black" {}
        _Alpha ("Alpha", Range(0, 1)) = 0
        _Tint ("Tint", Color) = (0.85, 0.9, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Alpha;
                float4 _Tint;
            CBUFFER_END

            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;
                uv.x += (hash(float2(floor(uv.y * 60.0), floor(t * 30.0))) - 0.5) * 0.015;   // tearing
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float lum = dot(c.rgb, float3(0.3, 0.59, 0.11));
                half3 col = lerp(c.rgb, lum.xxx, 0.45) * _Tint.rgb;
                float flicker = 0.8 + 0.2 * step(0.3, hash(float2(floor(t * 24.0), 3.0)));
                return half4(col, c.a * _Alpha * flicker);
            }
            ENDHLSL
        }
    }
}
