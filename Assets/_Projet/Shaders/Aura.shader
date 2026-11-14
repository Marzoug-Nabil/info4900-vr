// Aura de surbrillance : lueur additive sur les contours de l'objet (effet de Fresnel), qui pulse doucement.
// Ajoutée comme matériau supplémentaire sur les renderers de l'objet visé (voir Surbrillance.cs).
Shader "Projet/Aura"
{
    Properties
    {
        _Couleur ("Couleur", Color) = (0.35, 0.8, 1, 1)
        _Intensite ("Intensite", Float) = 1.6
        _Puissance ("Finesse du contour", Float) = 2.5
        _Epaisseur ("Epaisseur (m)", Float) = 0.003
        _Fond ("Lueur de fond", Range(0, 1)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Aura"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Couleur;
                half _Intensite;
                half _Puissance;
                float _Epaisseur;
                half _Fond;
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
                float3 normalWS : TEXCOORD0;
                float3 vueWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes entree)
            {
                Varyings sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                float3 normale = TransformObjectToWorldNormal(entree.normalOS);
                float3 position = TransformObjectToWorld(entree.positionOS.xyz) + normale * _Epaisseur;
                sortie.positionCS = TransformWorldToHClip(position);
                sortie.normalWS = normale;
                sortie.vueWS = GetWorldSpaceViewDir(position);
                return sortie;
            }

            half4 frag(Varyings entree) : SV_Target
            {
                float fresnel = pow(1.0 - saturate(dot(normalize(entree.normalWS), normalize(entree.vueWS))), _Puissance);
                half pulsation = 0.75 + 0.25 * sin(_Time.y * 4.0);
                return half4(_Couleur.rgb * (fresnel * _Intensite * pulsation + _Fond), 1.0);
            }
            ENDHLSL
        }
    }
}
