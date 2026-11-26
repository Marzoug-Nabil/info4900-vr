Shader "Aaron/CielCotier"
{
    Properties
    {
        _Nuages ("Nuages", 2D) = "black" {}
        _Soleil ("Direction du soleil", Vector) = (-0.8, 0.4, -0.3, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Nuages);
            SAMPLER(sampler_Nuages);
            CBUFFER_START(UnityPerMaterial)
                float4 _Soleil;
            CBUFFER_END

            struct Entree
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Interpolants
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Interpolants Vert(Entree entree)
            {
                Interpolants sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.positionCS = TransformObjectToHClip(entree.positionOS.xyz);
                sortie.direction = TransformObjectToWorldDir(entree.positionOS.xyz, false);
                return sortie;
            }

            half4 Frag(Interpolants entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                float3 direction = normalize(entree.direction);
                float altitude = max(0, direction.y);
                half3 horizon = half3(0.58, 0.75, 0.80);
                half3 zenith = half3(0.075, 0.27, 0.51);
                half3 couleur = lerp(horizon, zenith, sqrt(saturate(altitude * 1.4)));
                float azimut = atan2(direction.x, direction.z) * 0.159154943 + 0.5;
                half4 nuage = SAMPLE_TEXTURE2D(_Nuages, sampler_Nuages, float2(azimut, saturate(direction.y * 2)));
                half3 teinteNuage = lerp(half3(0.39, 0.47, 0.56), half3(0.96, 0.96, 0.93), nuage.r);
                couleur = lerp(couleur, teinteNuage, nuage.a * smoothstep(0.01, 0.07, altitude));

                float alignement = dot(direction, normalize(_Soleil.xyz));
                half halo = 0.22 * smoothstep(0.96, 0.9997, alignement)
                          + 0.56 * smoothstep(0.996, 0.9999, alignement);
                half coeur = smoothstep(0.99983, 0.99992, alignement);
                couleur += half3(0.43, 0.27, 0.12) * halo * (1 - nuage.a * 0.65);
                couleur = lerp(couleur, half3(1.0, 0.95, 0.78), coeur * (1 - nuage.a));
                return half4(couleur, 1);
            }
            ENDHLSL
        }
    }
}
