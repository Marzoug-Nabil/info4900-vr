// Voile collé devant les yeux (piloté par ApneeJoueur.cs) : la vue se rétrécit et s'assombrit
// quand on manque d'air, puis devient noire à l'évanouissement. Sans post-traitement (léger pour le Quest).
Shader "Hidden/VisionApnee"
{
    Properties
    {
        _Ouverture ("Ouverture (tangente de l'angle resté clair)", Float) = 2
        _Flou ("Largeur du dégradé", Float) = 0.8
        _Intensite ("Intensité du tunnel", Range(0, 1)) = 0
        _Noir ("Noir complet", Range(0, 1)) = 0
        _Etendue ("Demi-taille du voile / distance aux yeux", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing // rendu dans les deux yeux (VR)

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float _Ouverture;
                float _Flou;
                float _Intensite;
                float _Noir;
                float _Etendue;
            CBUFFER_END

            Varyings vert(Attributes entree)
            {
                Varyings sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.positionCS = TransformObjectToHClip(entree.positionOS.xyz);
                sortie.uv = entree.uv;
                return sortie;
            }

            half4 frag(Varyings entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                // Angle depuis le centre du regard (en tangente) : plus on s'éloigne du centre, plus c'est sombre.
                float tangente = length(entree.uv - 0.5) * 2.0 * _Etendue;
                float bord = smoothstep(_Ouverture, _Ouverture + _Flou, tangente) * _Intensite;
                return half4(0, 0, 0, saturate(bord + _Noir));
            }
            ENDHLSL
        }
    }
}
