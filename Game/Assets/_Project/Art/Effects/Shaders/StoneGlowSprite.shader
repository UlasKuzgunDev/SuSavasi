// Additive team tinted glow for the halo, the flash (camera facing quad) and the sparks (particles).
Shader "WaterWar/StoneGlowSprite"
{
    Properties
    {
        _TeamColor("Team Color (linear)", Vector) = (0.04, 1, 0.12, 1)
        _Intensity("Intensity", Range(0, 4)) = 0.4
        _WhiteMix("White Mix", Range(0, 1)) = 0
        _Falloff("Falloff Power", Range(0.5, 4)) = 2
        [Toggle] _Diamond("Diamond Shape", Float) = 0
        [Toggle] _Billboard("Billboard Quad", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TeamColor;
                float _Intensity;
                float _WhiteMix;
                float _Falloff;
                float _Diamond;
                float _Billboard;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alpha : TEXCOORD1;
                float fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                if (_Billboard > 0.5)
                {
                    float4x4 model = GetObjectToWorldMatrix();
                    float scale = length(float3(model[0][0], model[1][0], model[2][0]));
                    float3 view = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                    view.xy += (input.uv - 0.5) * scale;
                    output.positionCS = TransformWViewToHClip(view);
                    output.alpha = 1.0;
                }
                else
                {
                    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                    output.alpha = input.color.a;
                }
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float radius = _Diamond > 0.5 ? abs(p.x) * 1.6 + abs(p.y) : length(p);
                float glow = pow(saturate(1.0 - radius), _Falloff);
                float3 color = lerp(_TeamColor.rgb, 1.0, _WhiteMix) * glow * _Intensity * input.alpha;
                color = MixFogColor(color, half3(0, 0, 0), input.fog);
                return half4(color, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
