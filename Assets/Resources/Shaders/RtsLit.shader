// Vertex colours with one fixed sun, used for the ground. Cheap enough for low-end phones.
Shader "Lakpura/Lit"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; half3 color : COLOR0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position.xyz);
                float3 n = TransformObjectToWorldNormal(v.normal);
                half sun = saturate(dot(n, normalize(float3(-0.35, 0.8, -0.15))));
                half3 light = lerp(half3(0.42, 0.46, 0.58), half3(0.55, 0.55, 0.55), n.y * 0.5 + 0.5) + sun * half3(0.60, 0.55, 0.42);
                o.color = v.color.rgb * light;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
    }
}
