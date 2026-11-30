// Lueur douce et additive (boule lumineuse de la baudroie) : brillante au centre, transparente sur les bords,
// pulse doucement. À mettre sur une sphère. Léger pour le Quest (pas de vraie lumière), compatible stéréo.
Shader "Projet/Lueur"
{
    Properties
    {
        [HDR] _Couleur ("Couleur", Color) = (0.6, 1, 0.9, 1)
        _Intensite ("Intensite", Float) = 2
        _Puissance ("Concentration au centre", Float) = 2
        _Pulsation ("Pulsation (0 = fixe)", Range(0, 1)) = 0.25
        _Vitesse ("Vitesse de pulsation", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Lueur"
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
                half _Pulsation;
                half _Vitesse;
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
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 vue = normalize(GetWorldSpaceViewDir(i.positionWS));
                half face = saturate(dot(normalize(i.normalWS), vue));
                half pulse = 1.0h - _Pulsation * (0.5h + 0.5h * sin(_Time.y * _Vitesse));
                return half4(_Couleur.rgb * (pow(face, _Puissance) * _Intensite * pulse), 1.0h);
            }
            ENDHLSL
        }
    }
}
