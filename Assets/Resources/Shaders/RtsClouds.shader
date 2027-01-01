// Clouds over unexplored ground. _Mask has one texel per map tile; outside the map its edge repeats, which is always cloud.
Shader "Lakpura/Clouds"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Mask", 2D) = "white" {}
        [NoScaleOffset] _Puffs ("Puffs", 2D) = "gray" {}
        _MapSize ("Map size", Float) = 64
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Puffs); SAMPLER(sampler_Puffs);
            CBUFFER_START(UnityPerMaterial)
                float _MapSize;
            CBUFFER_END
            float4 _RtsTint; // daylight or night, set by the game

            struct Attributes { float4 position : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float2 ground : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.ground = world.xz;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y;
                half4 a = SAMPLE_TEXTURE2D(_Puffs, sampler_Puffs, i.ground * 0.055 + t * float2(0.006, 0.003));
                half4 b = SAMPLE_TEXTURE2D(_Puffs, sampler_Puffs, i.ground * 0.031 + 0.37 - t * float2(0.002, 0.004));
                half height = a.a * 0.6 + b.a * 0.4;
                half light = a.r * 0.6 + b.r * 0.4;
                half mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.ground / _MapSize).r;
                // High puffs reach further out than low ones, so the edge is billowy
                half cover = smoothstep(0.30, 0.66, mask + (height - 0.5) * 0.55);
                half3 color = lerp(half3(0.60, 0.68, 0.78), half3(1.0, 1.0, 0.98), saturate(light * 1.15));
                return half4(color * _RtsTint.rgb * _RtsTint.g, cover);
            }
            ENDHLSL
        }
    }
}
