// URP stylized shader for the look-dev scene: soft wrap diffuse, cool shadow tint, rim and soft specular.
Shader "WaterWar/LookDevStylized"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_WORLDUV)] _WorldUV("World-Space UV (box projection, ignores normal map)", Float) = 0
        _WorldUVScale("World UV Tiles Per Meter", Float) = 0.25
        _MacroVariation("World UV Macro Variation (hides tiling)", Range(0, 1)) = 0

        [Toggle(_NORMALMAP)] _UseNormalMap("Use Normal Map", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 2)) = 1

        [Header(Light)]
        _Wrap("Wrap Amount", Range(0, 1)) = 0.5
        _ShadowTint("Shadow Tint", Color) = (0.70, 0.78, 1, 1)
        _ShadowSaturation("Shadow Saturation Boost", Range(0, 1)) = 0.25

        [Header(Specular)]
        _SmoothnessMap("Smoothness Map (R)", 2D) = "white" {}
        [Toggle(_SMOOTHNESSMAP)] _UseSmoothnessMap("Use Smoothness Map", Float) = 0
        [Toggle] _MapIsRoughness("Map Is Roughness", Float) = 0
        [Toggle] _SmoothnessFromAlpha("Smoothness In Map Alpha (Unity metallic-smoothness packing)", Float) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.3
        _SpecIntensity("Specular Intensity", Range(0, 2)) = 0.5

        [Header(Team Mask)]
        [Toggle(_TEAMMASK)] _UseTeamMask("Tint Team Mask Area (mask R channel)", Float) = 0
        _TeamMaskMap("Team Mask Map (R)", 2D) = "black" {}
        _TeamColor("Team Color", Color) = (1, 1, 1, 1)

        [Header(Rim)]
        _RimColor("Rim Color", Color) = (1, 1, 1, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        _RimIntensity("Rim Intensity", Range(0, 2)) = 0.25

        [Header(Emission)]
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_BaseMap);
    SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);
    SAMPLER(sampler_BumpMap);
    TEXTURE2D(_SmoothnessMap);
    SAMPLER(sampler_SmoothnessMap);
    TEXTURE2D(_EmissionMap);
    SAMPLER(sampler_EmissionMap);
    TEXTURE2D(_TeamMaskMap);
    SAMPLER(sampler_TeamMaskMap);

    CBUFFER_START(UnityPerMaterial)
        half4 _TeamColor;
        half _SmoothnessFromAlpha;
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float _WorldUVScale;
        half _MacroVariation;
        half _BumpScale;
        half _Wrap;
        half4 _ShadowTint;
        half _ShadowSaturation;
        half _MapIsRoughness;
        half _Smoothness;
        half _SpecIntensity;
        half4 _RimColor;
        half _RimPower;
        half _RimIntensity;
        half4 _EmissionColor;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local_fragment _NORMALMAP
            #pragma shader_feature_local_fragment _SMOOTHNESSMAP
            #pragma shader_feature_local_fragment _TEAMMASK
            #pragma shader_feature_local _WORLDUV

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // Wrap the lambert term and smooth the terminator.
            half SoftDiffuse(half nl)
            {
                half wrapped = saturate((nl + _Wrap) / (1.0h + _Wrap));
                return wrapped * wrapped * (3.0h - 2.0h * wrapped);
            }

            half SoftSpecular(half3 normalWS, half3 lightDirWS, half3 viewDirWS, half smoothness)
            {
                half3 halfDir = SafeNormalize(lightDirWS + viewDirWS);
                half nh = saturate(dot(normalWS, halfDir));
                half exponent = lerp(4.0h, 96.0h, smoothness * smoothness);
                return pow(nh, exponent) * smoothness * saturate(dot(normalWS, lightDirWS) * 4.0h);
            }

            half4 SampleBox(float3 positionWS, half3 weights, float scale)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.zy * scale) * weights.x
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.xz * scale) * weights.y
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.xy * scale) * weights.z;
            }

            half4 SampleBase(float2 uv, float3 positionWS, half3 geometryNormalWS)
            {
            #if defined(_WORLDUV)
                half3 weights = pow(abs(geometryNormalWS), 4.0h);
                weights /= max(weights.x + weights.y + weights.z, 0.0001h);
                half4 color = SampleBox(positionWS, weights, _WorldUVScale);
                // A second, slower sample breaks up the visible tile grid.
                half macroTone = saturate(Luminance(SampleBox(positionWS, weights, _WorldUVScale * 0.137).rgb) * 2.4h);
                color.rgb *= lerp(1.0h, macroTone * 1.15h, _MacroVariation);
                return color;
            #else
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
            #endif
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = (half3)normalInput.normalWS;
                output.tangentWS = half4((half3)normalInput.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 geometryNormalWS = normalize(input.normalWS);
                half4 baseSample = SampleBase(input.uv, input.positionWS, geometryNormalWS) * _BaseColor;
                half3 albedo = baseSample.rgb;
            #if defined(_TEAMMASK)
                // The mask marks the white (untinted) texels; multiplying keeps the painted shading.
                half teamMask = SAMPLE_TEXTURE2D(_TeamMaskMap, sampler_TeamMaskMap, input.uv).r;
                albedo = lerp(albedo, albedo * _TeamColor.rgb, teamMask);
            #endif

                half3 normalWS = geometryNormalWS;
            #if defined(_NORMALMAP) && !defined(_WORLDUV)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 bitangentWS = input.tangentWS.w * cross(geometryNormalWS, input.tangentWS.xyz);
                normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangentWS, geometryNormalWS)));
            #endif

                half3 viewDirWS = (half3)GetWorldSpaceNormalizeViewDir(input.positionWS);

                half smoothness = _Smoothness;
            #if defined(_SMOOTHNESSMAP)
                half4 mapSample = SAMPLE_TEXTURE2D(_SmoothnessMap, sampler_SmoothnessMap, input.uv);
                half mapValue = lerp(mapSample.r, mapSample.a, _SmoothnessFromAlpha);
                smoothness = lerp(mapValue, 1.0h - mapValue, _MapIsRoughness) * _Smoothness;
            #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);

                float2 screenUV = inputData.normalizedScreenSpaceUV;
                float4 shadowCoord = inputData.shadowCoord;

                Light mainLight = GetMainLight(shadowCoord, true, false);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV, false);

                half lit = SoftDiffuse(dot(normalWS, mainLight.direction)) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half3 direct = mainLight.color * lit * aoFactor.directAmbientOcclusion;
                half3 ambient = SampleSH(normalWS) * aoFactor.indirectAmbientOcclusion;
                half3 specular = mainLight.color * SoftSpecular(normalWS, mainLight.direction, viewDirWS, smoothness)
                    * mainLight.shadowAttenuation * mainLight.distanceAttenuation * aoFactor.directAmbientOcclusion;

                half3 extra = 0.0;
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light dirLight = GetAdditionalLight(lightIndex, input.positionWS);
                    half dirAtten = dirLight.distanceAttenuation;
                    extra += dirLight.color * dirAtten * SoftDiffuse(dot(normalWS, dirLight.direction));
                    specular += dirLight.color * dirAtten * SoftSpecular(normalWS, dirLight.direction, viewDirWS, smoothness);
                }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    half atten = light.distanceAttenuation;
                    extra += light.color * atten * SoftDiffuse(dot(normalWS, light.direction));
                    specular += light.color * atten * SoftSpecular(normalWS, light.direction, viewDirWS, smoothness);
                LIGHT_LOOP_END
                #endif

                half shade = saturate(lit);
                half3 shadeTint = lerp(_ShadowTint.rgb, half3(1, 1, 1), smoothstep(0.0h, 0.75h, shade));
                half3 shadowAlbedo = lerp(Luminance(albedo).xxx, albedo, 1.0h + (1.0h - shade) * _ShadowSaturation);

                half3 color = shadowAlbedo * (ambient + direct + extra) * shadeTint;
                color += specular * _SpecIntensity;

                half rim = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                color += _RimColor.rgb * rim * _RimIntensity * saturate(0.3h + shade);

                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                color = BlendDistanceFog(color, input.positionCS);

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            void NormalsFrag(
                Varyings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                outNormalWS = half4(PackNormalWSToTexture(normalize(input.normalWS)), 0.0h);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    Fallback Off
}
