Shader "Farm/Sunlight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 color : COLOR;
            };
            Varyings Vert(float3 position : POSITION, half3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings v;
                v.world = TransformObjectToWorld(position);
                v.clip = TransformWorldToHClip(v.world);
                v.normal = TransformObjectToWorldNormal(normal);
                v.color = color.rgb;
                return v;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world));
                half3 normal = normalize(v.normal);
                half facing = saturate(dot(normal, sun.direction));
                half3 sky = half3(.44,.44,.53) * (.8 + .2 * normal.y);
                half3 light = sky + half3(.77,.71,.55) * facing * sun.shadowAttenuation;
                return half4(v.color * light, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
