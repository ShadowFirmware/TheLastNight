// Surveillance monitor (basement): shows a camera feed (render texture) as an old green-phosphor CRT -
// monochrome, scanlines, grain, a slow rolling bar, vignette, a blinking REC dot, line tearing when _Glitch
// rises and pure snow with _NoSignal. Unlit (the screen is its own light).
Shader "TheLastNight/CCTV"
{
    Properties
    {
        _MainTex ("Feed", 2D) = "black" {}
        _Tint ("Phosphor", Color) = (0.72, 1.0, 0.78, 1)
        _Brightness ("Brightness", Float) = 2.4
        _Glitch ("Glitch", Range(0, 1)) = 0
        _NoSignal ("No signal", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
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
                float4 _Tint;
                float _Brightness, _Glitch, _NoSignal, _Seed;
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
                float row = floor(uv.y * 90.0);
                float tear = (hash(float2(row, floor(t * 24.0) + _Seed)) - 0.5) * 0.12 * _Glitch;
                uv.x += tear + sin(uv.y * 40.0 + t * 6.0) * 0.0015;
                float lum = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb, float3(0.3, 0.59, 0.11)) * _Brightness;

                float snow = hash(i.uv * float2(320.0, 240.0) + floor(t * 30.0) + _Seed * 7.0);
                lum = lerp(lum, snow, saturate(0.1 + _NoSignal + _Glitch * 0.5));
                lum *= 0.82 + 0.18 * sin(i.uv.y * 760.0);                       // scanlines
                float roll = frac(i.uv.y * 0.6 - t * 0.12 + _Seed);
                lum *= 0.88 + 0.12 * smoothstep(0.0, 0.08, roll);                // rolling bar
                float2 d = i.uv - 0.5;
                lum *= saturate(1.0 - dot(d, d) * 1.6);                          // tube vignette
                lum *= 0.95 + 0.05 * sin(t * 50.0 + _Seed);                      // flicker

                half3 col = lum * _Tint.rgb;
                float rec = step(length((i.uv - float2(0.08, 0.9)) * float2(1.33, 1.0)), 0.022)
                          * step(0.0, sin(t * 3.5 + _Seed)) * (1.0 - _NoSignal);
                col = lerp(col, half3(1.0, 0.12, 0.06), rec);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
