// Darkens clear ground that nobody of the player's is near, and what stands on it. Green of _Mask is how much.
Shader "Lakpura/Dim"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Mask", 2D) = "black" {}
        _MapSize ("Map size", Float) = 64
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float _MapSize;
            CBUFFER_END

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
                half2 m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.ground / _MapSize).rg;
                // None under cloud, which is out of sight anyway and should stay white
                return half4(0.05, 0.08, 0.16, smoothstep(0.1, 0.9, m.g) * 0.42 * saturate(1 - m.r * 1.6));
            }
            ENDHLSL
        }
    }
}
