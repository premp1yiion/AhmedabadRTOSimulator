Shader "AhmedabadRTO/AutoGlass"
{
    Properties
    {
        _TintColor ("Glass Tint", Color) = (0.04, 0.08, 0.12, 1)
        _BaseAlpha ("Center Opacity", Range(0.05, 0.9)) = 0.34
        _EdgeAlpha ("Grazing Opacity", Range(0.2, 1.0)) = 0.92
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 4.2
        _F0 ("Reflectance F0", Range(0.02, 0.25)) = 0.07
        _Smoothness ("Reflection Sharpness", Range(0.5, 1.0)) = 0.985
        _ReflectionBoost ("Reflection Intensity", Range(0.2, 2.5)) = 1.25
        _FritColor ("Rubber/Frit Border", Color) = (0.02, 0.02, 0.025, 1)
        _FritWidth ("Frit Border Width", Range(0.0, 0.12)) = 0.045
        _SpecStrength ("Sun Specular Strength", Range(0.0, 3.0)) = 1.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        LOD 200
        Cull [_Cull]
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "AutoGlassForward"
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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                half _BaseAlpha;
                half _EdgeAlpha;
                half _FresnelPower;
                half _F0;
                half _Smoothness;
                half _ReflectionBoost;
                half4 _FritColor;
                half _FritWidth;
                half _SpecStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(nrmInputs.normalWS);
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float NdotV = saturate(dot(N, V));

                // Physical Schlick Fresnel: clearer straight-on, strong sharp reflection at side angles
                float fresnel = _F0 + (1.0 - _F0) * pow(max(1.0 - NdotV, 0.0001), _FresnelPower);

                // Sample active URP Reflection Probes (car realtime probe + street probes + HDR sky)
                float3 R = reflect(-V, N);
                half perceptualRoughness = saturate(1.0 - _Smoothness);
                half3 envRefl = GlossyEnvironmentReflection(R, IN.positionWS, perceptualRoughness, 1.0) * _ReflectionBoost;

                // Subtle directional sun specular highlight gliding smoothly across curved glass
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(N, H));
                float specPow = lerp(64.0, 520.0, saturate((_Smoothness - 0.5) * 2.0));
                half3 sunSpec = mainLight.color * (pow(max(NdotH, 0.0001), specPow) * _SpecStrength);

                // Built-in dark ceramic frit edge border (authentic automotive windshield perimeter!)
                float edgeX = min(IN.uv.x, 1.0 - IN.uv.x);
                float edgeY = min(IN.uv.y, 1.0 - IN.uv.y);
                float edgeDist = min(edgeX, edgeY);
                float fritMask = (_FritWidth > 0.001)
                    ? 1.0 - smoothstep(_FritWidth * 0.45, _FritWidth, edgeDist)
                    : 0.0;

                // Glass body combines dark tinted interior veil + crisp Fresnel reflection + sun glint
                half3 glassCol = lerp(_TintColor.rgb, envRefl, saturate(fresnel * 1.15)) + sunSpec;
                half glassAlpha = lerp(_BaseAlpha, _EdgeAlpha, saturate(fresnel));

                half3 finalCol = lerp(glassCol, _FritColor.rgb + envRefl * 0.14 + sunSpec * 0.25, fritMask);
                half finalAlpha = lerp(glassAlpha, 0.96, fritMask);

                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, finalAlpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
