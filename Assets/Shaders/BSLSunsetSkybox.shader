Shader "AhmedabadRTO/BSLSunsetSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.09, 0.14, 0.34, 1)
        _UpperMidColor ("Upper Mid (Purple)", Color) = (0.31, 0.21, 0.44, 1)
        _LowerMidColor ("Lower Mid (Rose)", Color) = (0.78, 0.34, 0.36, 1)
        _HorizonColor ("Horizon (Orange)", Color) = (0.98, 0.56, 0.24, 1)
        _GroundColor ("Ground Bounce", Color) = (0.14, 0.13, 0.18, 1)
        _SunColor ("Sun Disc Color", Color) = (1.0, 0.88, 0.62, 1)
        _SunGlowColor ("Sun Halo Color", Color) = (1.0, 0.52, 0.20, 1)
        _CloudLitColor ("Cloud Sunlit Edge", Color) = (1.0, 0.72, 0.42, 1)
        _CloudShadowColor ("Cloud Shadow", Color) = (0.30, 0.24, 0.40, 1)
        _SunDir ("Sun Direction", Vector) = (0.92, 0.18, -0.35, 0)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.46
        _CloudSpeed ("Cloud Speed", Float) = 0.012
        _Exposure ("Exposure", Float) = 1.15
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _UpperMidColor;
                half4 _LowerMidColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunGlowColor;
                half4 _CloudLitColor;
                half4 _CloudShadowColor;
                float4 _SunDir;
                half _CloudCoverage;
                float _CloudSpeed;
                half _Exposure;
            CBUFFER_END

            // Lightweight value noise for soft drifting BSL-style clouds (zero texture reads)
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * Noise(p);
                    p = mul(rot, p) * 2.04 + float2(1.7, 9.2);
                    amp *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirWS);
                float3 sunDir = normalize(_SunDir.xyz);
                float h = d.y;

                // 4-stop sunset atmospheric gradient (deep blue -> purple -> rose -> golden orange)
                half3 sky;
                if (h >= 0.0)
                {
                    half t1 = smoothstep(0.0, 0.14, h);
                    half t2 = smoothstep(0.11, 0.34, h);
                    half t3 = smoothstep(0.30, 0.82, h);
                    sky = lerp(_HorizonColor.rgb, _LowerMidColor.rgb, t1);
                    sky = lerp(sky, _UpperMidColor.rgb, t2);
                    sky = lerp(sky, _ZenithColor.rgb, t3);
                }
                else
                {
                    sky = lerp(_HorizonColor.rgb * 0.72, _GroundColor.rgb, smoothstep(0.0, -0.22, h));
                }

                // Warm horizon band glow near sun azimuth
                float sunDot = max(dot(d, sunDir), 0.0001);
                float horizonFactor = max(1.0 - abs(h), 0.0001);
                float horizonGlow = pow(horizonFactor, 6.0) * pow(sunDot, 2.2);
                sky += _SunGlowColor.rgb * (horizonGlow * 0.52);

                // Crisp glowing solar disc + soft Mie atmospheric halo
                float sunHalo = pow(sunDot, 16.0) * 0.42 + pow(sunDot, 110.0) * 0.85;
                float sunDisc = smoothstep(0.9986, 0.99935, dot(d, sunDir));
                sky += _SunGlowColor.rgb * sunHalo * saturate(h * 6.0 + 0.35);
                sky = lerp(sky, _SunColor.rgb * 2.2, sunDisc * saturate(h * 10.0 + 0.2));

                // Slowly drifting layered BSL clouds with golden sunlit rim lighting
                if (h > 0.015 && _CloudCoverage > 0.01)
                {
                    float2 uv = (d.xz / (h + 0.16)) * 1.15;
                    float2 drift = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.38);
                    float n = Fbm(uv + drift);
                    float nSun = Fbm(uv + drift + sunDir.xz * 0.16);
                    float threshold = lerp(0.72, 0.36, _CloudCoverage);
                    float cloudMask = smoothstep(threshold, threshold + 0.22, n);
                    float horizonFade = smoothstep(0.015, 0.16, h);
                    cloudMask *= horizonFade;

                    float litRim = saturate((n - nSun) * 2.4 + 0.35) + pow(sunDot, 5.0) * 0.65;
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, saturate(litRim));
                    sky = lerp(sky, cloudCol, cloudMask * 0.82);
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
