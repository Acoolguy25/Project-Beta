// Sky Obby power bubble (shield, Rainbow Rush): a soap-bubble shell. The rim, where the surface turns
// away from the camera, glows in the tint; the middle stays almost clear, so the racer inside is never
// hidden, even on the chase camera's own racer filling the middle of the screen. Unlit, so it looks the
// same on every client whatever the lighting and post effects do to a lit transparent surface.
// The tint comes from _BaseColor (OB_PowerUps sets it per racer through a property block).
Shader "Universes/Obby/Bubble"
{
    Properties
    {
        _BaseColor("Tint (alpha = middle)", Color) = (0.26,0.88,1,0.04)
        _RimAlpha("Rim Alpha", Range(0,1)) = 0.75
        _RimPower("Rim Sharpness", Range(0.5,8)) = 3
        _RimGlow("Rim Glow", Range(0,4)) = 1.4
        _Sheen("Highlight", Range(0,1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // Front faces only: the back of the shell would double the rim into a solid ring.
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _RimAlpha;
                half _RimPower;
                half _RimGlow;
                half _Sheen;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normal = normalize(input.normalWS);
                float3 toCamera = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(dot(normal, toCamera));
                half rim = pow(1.0h - facing, _RimPower);
                // A soft highlight up and to the left, like light on a soap film.
                half sheen = pow(saturate(dot(normal, normalize(float3(-0.45, 0.8, 0.0) + toCamera * 0.6))), 24.0h) * _Sheen;
                half alpha = saturate(lerp(_BaseColor.a, _RimAlpha, rim) + sheen);
                // Kept at or under 1: brighter, the rim crosses the bloom threshold and haloes over the name tags in front.
                half3 color = min(_BaseColor.rgb * (1.0h + rim * _RimGlow) + sheen, 1.0h);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
