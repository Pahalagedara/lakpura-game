// The ground. _Map holds soft weights (water, sand, dry, noise) at 4 texels per tile; cutting them here keeps edges curved and sharp at any zoom.
Shader "Lakpura/Ground"
{
    Properties
    {
        [NoScaleOffset] _Map ("Map", 2D) = "black" {}
        _MapSize ("Map size", Float) = 64
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Map); SAMPLER(sampler_Map);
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
                float4 m = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.ground / _MapSize);
                float noise = m.a - 0.5;
                float3 sand = float3(0.831, 0.753, 0.549);
                float3 land = lerp(float3(0.494, 0.643, 0.306), float3(0.722, 0.651, 0.424), smoothstep(0.40, 0.60, m.b));
                land = lerp(land, sand, smoothstep(0.44, 0.56, m.g));
                land = lerp(land, sand, smoothstep(0.03, 0.10, m.r) * 0.75); // beach
                land *= 1 + noise * 0.45;

                float wave = sin(_Time.y * 1.3 + (i.ground.x + i.ground.y) * 1.7) * 0.02;
                float3 water = lerp(float3(0.33, 0.64, 0.74), float3(0.21, 0.50, 0.66), smoothstep(0.55, 1.0, m.r));
                water = lerp(water, float3(0.80, 0.92, 0.94), 1 - smoothstep(0.03, 0.07, m.r - 0.5 + wave)); // foam
                float edge = saturate((m.r - 0.5) / max(fwidth(m.r), 0.001) + 0.5);
                return half4(lerp(land, water, edge) * float3(1.09, 1.05, 0.93) * _RtsTint.rgb, 1);
            }
            ENDHLSL
        }
    }
}
