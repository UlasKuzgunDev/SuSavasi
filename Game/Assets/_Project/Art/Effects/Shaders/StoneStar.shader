// Faceted emissive team crystal: fresnel rim, slow procedural swirl and star specks. No textures.
Shader "WaterWar/StoneStar"
{
    Properties
    {
        // Linear colour. A Vector keeps Unity from applying a gamma conversion.
        _TeamColor("Team Color (linear)", Vector) = (0.04, 1, 0.12, 1)
        _Intensity("Intensity", Range(0, 4)) = 1.1
        _SwirlStrength("Swirl Strength", Range(0, 1)) = 1
        _SwirlScale("Swirl Scale", Range(1, 10)) = 5
        _SwirlSpeed("Swirl Speed", Range(0, 1)) = 0.12
        _SpeckStrength("Speck Strength", Range(0, 4)) = 1.6
        _Fresnel("Fresnel Strength", Range(0, 2)) = 0.55
        _ShadeContrast("Facet Contrast", Range(0, 1)) = 0.7
        _CoreStrength("Hot Core Strength", Range(0, 1)) = 1
        _CoreRadius("Hot Core Radius", Range(0.05, 1)) = 0.33
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _TeamColor;
        float _Intensity;
        float _SwirlStrength;
        float _SwirlScale;
        float _SwirlSpeed;
        float _SpeckStrength;
        float _Fresnel;
        float _ShadeContrast;
        float _CoreStrength;
        float _CoreRadius;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 positionOS : TEXCOORD1;
        float3 normalWS : TEXCOORD2;
        float fog : TEXCOORD3;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    Varyings Vert(Attributes input)
    {
        Varyings output = (Varyings)0;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
        output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
        output.positionCS = TransformWorldToHClip(output.positionWS);
        output.positionOS = input.positionOS.xyz;
        output.normalWS = TransformObjectToWorldNormal(input.normalOS);
        output.fog = ComputeFogFactor(output.positionCS.z);
        return output;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            float Hash31(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash31(cell), Hash31(cell + float3(1, 0, 0)), f.x),
                         lerp(Hash31(cell + float3(0, 1, 0)), Hash31(cell + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash31(cell + float3(0, 0, 1)), Hash31(cell + float3(1, 0, 1)), f.x),
                         lerp(Hash31(cell + float3(0, 1, 1)), Hash31(cell + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            // Sparse round dots that twinkle slowly.
            float Specks(float3 p)
            {
                float3 cell = floor(p);
                float3 centre = 0.3 + 0.4 * float3(Hash31(cell), Hash31(cell + 7.1), Hash31(cell + 13.7));
                float dot1 = 1.0 - smoothstep(0.16, 0.27, distance(frac(p), centre));
                float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.0 + Hash31(cell + 3.3) * 6.283);
                return dot1 * step(0.45, Hash31(cell + 21.0)) * twinkle;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 normal = normalize(input.normalWS);
                float facing = saturate(dot(normal, viewDir));

                float3 team = _TeamColor.rgb;
                // Low saturation teams (white) get indigo and lavender shading so that the facets stay readable.
                float peak = max(max(team.r, team.g), max(team.b, 0.0001));
                float white = saturate(1.0 - (peak - min(team.r, min(team.g, team.b))) / peak * 1.5);
                float3 color = team;

                float3 viewOS = normalize(TransformWorldToObjectDir(viewDir));
                if (_SwirlStrength > 0.0)
                {
                    // Sample below the surface, so that the nebula reads as an interior.
                    float t = _Time.y * _SwirlSpeed;
                    float3 p = (input.positionOS - viewOS * 0.14) * _SwirlScale;
                    float3 warp = float3(Noise(p + t), Noise(p + 5.2 - t), Noise(p + 9.4 + t)) - 0.5;
                    float3 q = p + warp * 2.8;
                    float n = Noise(q + float3(0, t * 2.0, 0)) * 0.68 + Noise(q * 2.2 + 3.7) * 0.32;
                    float cloud = smoothstep(0.44, 0.58, n);
                    float filament = saturate(1.0 - abs(n - 0.53) * 11.0);

                    float3 deep = lerp(team * 0.025 + float3(0.002, 0.0, 0.045), float3(0.07, 0.06, 0.24), white);
                    float3 mid = lerp(team * 0.5, float3(0.36, 0.32, 0.68), white);
                    float3 bright = lerp(team * 1.7 + 0.03, float3(0.92, 0.92, 0.98), white);
                    float3 nebula = lerp(lerp(deep, mid, cloud), bright, filament * filament);
                    color = lerp(team, nebula, _SwirlStrength);
                }

                // Hot core around the object centre, seen along the view ray.
                float3 centreWS = TransformObjectToWorld(float3(0, 0, 0));
                float reach = length(cross(input.positionWS - centreWS, viewDir)) / _CoreRadius;
                float3 hot = lerp(team * 2.4 + 0.10, float3(1.7, 1.7, 1.65), white);
                color = lerp(color, hot, exp(-reach * reach * 5.0) * _CoreStrength);

                float3 rimColor = lerp(team, float3(0.45, 0.4, 0.9), white);
                color += rimColor * pow(1.0 - facing, 2.0) * _Fresnel;

                float key = dot(normal, normalize(float3(-0.3, 0.75, -0.6)));
                color *= clamp(lerp(1.0, 0.68 + 0.75 * key, _ShadeContrast), 0.35, 1.25);
                color *= _Intensity * lerp(1.0, 0.82, white);

                if (_SpeckStrength > 0.0)
                    color += (team * 0.4 + 0.6) * Specks((input.positionOS - viewOS * 0.07) * 11.0) * _SpeckStrength * _Intensity;

                color = MixFog(color, input.fog);
                return half4(color, 1.0);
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

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half Frag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
