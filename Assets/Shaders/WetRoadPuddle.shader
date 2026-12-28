Shader "AhmedabadRTO/WetRoadPuddle"
{
    Properties
    {
        _MaskTex ("Puddle Alpha Mask", 2D) = "white" {}
        _BaseColor ("Puddle Tint", Color) = (0.04, 0.05, 0.07, 1)
        _ReflectionTex ("Planar Reflection RT", 2D) = "black" {}
        _HasPlanar ("Use Planar RT", Float) = 0
        _ReflectionStrength ("Reflection Strength", Range(0, 1.5)) = 0.92
        _FresnelF0 ("Fresnel F0", Range(0.02, 0.35)) = 0.08
        _RainAmount ("Rain Ripples", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        LOD 200
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "WetPuddleForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);
            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            float4x4 _PlanarReflVP;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _HasPlanar;
                half _ReflectionStrength;
                half _FresnelF0;
                half _RainAmount;
            CBUFFER_END

            // Lightweight animated concentric raindrop ripples (zero extra texture reads!)
            float2 RainRippleDistort(float2 worldXZ, float t)
            {
                float2 g = floor(worldXZ * 1.45);
                float2 f = frac(worldXZ * 1.45) - 0.5;
                float h = frac(sin(dot(g, float2(127.1, 311.7))) * 43758.5453);
                float phase = frac(t * 0.95 + h);
                float d = length(f);
                float ring = sin((d - phase * 0.48) * 52.0) * exp(-abs(d - phase * 0.48) * 18.0) * (1.0 - phase);
                return normalize(f + 0.0001) * ring * 0.018;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half maskA = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, IN.uv).a;
                if (maskA < 0.02) discard;

                float2 ripple = _RainAmount > 0.02 ? RainRippleDistort(IN.positionWS.xz, _Time.y) * _RainAmount : float2(0.0, 0.0);
                float3 N = normalize(float3(ripple.x * 16.0, 1.0, ripple.y * 16.0));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float NdotV = saturate(dot(N, V));

                float fresnel = _FresnelF0 + (1.0 - _FresnelF0) * pow(max(1.0 - NdotV, 0.0001), 3.6);

                half3 reflCol;
                if (_HasPlanar > 0.5)
                {
                    float4 reflClip = mul(_PlanarReflVP, float4(IN.positionWS, 1.0));
                    float2 reflUV = (reflClip.xy / max(reflClip.w, 0.0001)) * 0.5 + 0.5 + ripple;
                    reflUV = clamp(reflUV, 0.002, 0.998);
                    reflCol = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, reflUV).rgb;
                }
                else
                {
                    float3 R = reflect(-V, N);
                    reflCol = GlossyEnvironmentReflection(R, IN.positionWS, 0.06, 1.0);
                }

                // Subtle golden sun sparkle directly across ripple crests
                Light mainLight = GetMainLight();
                float3 H = normalize(normalize(mainLight.direction) + V);
                half sunGlint = pow(max(saturate(dot(N, H)), 0.0001), 240.0) * 1.15;

                half3 finalCol = lerp(_BaseColor.rgb, reflCol * _ReflectionStrength, saturate(fresnel * 1.15)) + mainLight.color * sunGlint;
                finalCol = MixFog(finalCol, IN.fogCoord);
                half alpha = maskA * lerp(0.55, 0.95, saturate(fresnel));
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
