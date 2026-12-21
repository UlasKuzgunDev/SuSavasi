// Stylized procedural skybox for the look-dev scene: blue gradient, sun glow and puffy scrolling clouds.
Shader "WaterWar/LookDevSky"
{
    Properties
    {
        _ZenithColor("Zenith Color", Color) = (0.20, 0.45, 0.95, 1)
        _HorizonColor("Horizon Color", Color) = (0.74, 0.88, 1.0, 1)
        _GroundColor("Below Horizon Color", Color) = (0.74, 0.88, 1.0, 1)
        _GradientPower("Gradient Power", Range(0.2, 2)) = 0.6
        _Exposure("Exposure", Range(0, 3)) = 1

        [Header(Sun)]
        _SunDirection("Sun Direction (towards the sun)", Vector) = (0.4, 0.7, 0.5, 0)
        [HDR] _SunColor("Sun Color", Color) = (1.0, 0.95, 0.8, 1)
        _SunSize("Sun Angular Size", Range(0.005, 0.2)) = 0.045
        _SunGlow("Sun Glow", Range(0, 1)) = 0.35

        [Header(Clouds)]
        _CloudColor("Cloud Light Color", Color) = (1, 1, 1, 1)
        _CloudShadeColor("Cloud Shade Color", Color) = (0.72, 0.80, 0.95, 1)
        _CloudCover("Cloud Cover", Range(0, 1)) = 0.52
        _CloudSoftness("Cloud Edge Softness", Range(0.01, 0.4)) = 0.1
        _CloudScale("Cloud Scale", Range(0.2, 6)) = 1.6
        _CloudSpeed("Cloud Speed", Range(0, 0.1)) = 0.012
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "PreviewType" = "Skybox"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half _GradientPower;
                half _Exposure;
                float4 _SunDirection;
                half4 _SunColor;
                half _SunSize;
                half _SunGlow;
                half4 _CloudColor;
                half4 _CloudShadeColor;
                half _CloudCover;
                half _CloudSoftness;
                half _CloudScale;
                half _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(cell);
                float b = Hash21(cell + float2(1, 0));
                float c = Hash21(cell + float2(0, 1));
                float d = Hash21(cell + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = p * 2.03 + 17.7;
                    amplitude *= 0.5;
                }
                return sum;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionWS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.directionWS);
                float3 sunDir = normalize(_SunDirection.xyz);

                half up = saturate(dir.y);
                half gradient = smoothstep(0.0h, 1.0h, pow(up, _GradientPower));
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, gradient);
                sky = lerp(sky, _GroundColor.rgb, (1.0h - smoothstep(-0.25h, 0.0h, dir.y)));

                float sunDot = dot(dir, sunDir);
                half glow = pow(saturate(sunDot), 24.0h) * _SunGlow + pow(saturate(sunDot), 6.0h) * _SunGlow * 0.25h;
                sky += _SunColor.rgb * glow * 0.6h;

                float cloudAlpha = 0.0;
                half3 cloudColor = _CloudColor.rgb;
                if (dir.y > 0.0)
                {
                    float2 uv = dir.xz / (dir.y + 0.25) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float density = Fbm(uv);
                    float shape = smoothstep(_CloudCover, _CloudCover + _CloudSoftness, density);
                    float fade = smoothstep(0.02, 0.22, dir.y);
                    cloudAlpha = shape * fade;

                    float2 towardSun = normalize(sunDir.xz + 0.0001) * 0.12;
                    float densitySun = Fbm(uv + towardSun);
                    half lightAmount = saturate((density - densitySun) * 5.0 + 0.62);
                    cloudColor = lerp(_CloudShadeColor.rgb, _CloudColor.rgb, lightAmount);
                    cloudColor = lerp(cloudColor, _CloudColor.rgb, saturate((1.0 - density) * 0.6));
                }

                half disc = smoothstep(cos(_SunSize), cos(_SunSize) + 0.0004, sunDot);
                sky += _SunColor.rgb * disc * (1.0h - cloudAlpha * 0.85h) * 4.0h;

                half3 color = lerp(sky, cloudColor, cloudAlpha * 0.95h);
                return half4(color * _Exposure, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
