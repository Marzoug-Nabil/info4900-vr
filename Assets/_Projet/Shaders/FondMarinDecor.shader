// Décor du fond marin (coraux, algues, rochers…) dessiné en GPU instancing par DecorInstancie.
// Couleur = couleur de sommet (ombrage) × couleur de la copie (_Couleur, une par copie).
// L'alpha des couleurs de sommet dit combien la pointe ondule (algues, anémones, gorgones).
// _TRIPLANAR : texture de roche plaquée des trois côtés (rochers). Brouillard, caustiques, rendu stéréo (Quest).
Shader "Projet/FondMarinDecor"
{
    Properties
    {
        _Ondulation ("Ondulation (m)", Float) = 0
        _VitesseOndulation ("Vitesse de l'ondulation", Float) = 1.2
        _Lumineux ("Lumière propre", Range(0, 1)) = 0.12
        _Caustiques ("Caustiques", Range(0, 2)) = 0.7
        _NiveauEau ("Niveau de l'eau (y)", Float) = 0
        [Toggle(_TRIPLANAR)] _Triplanar ("Texture de roche", Float) = 0
        _Roche ("Roche", 2D) = "white" {}
        _EchelleRoche ("Échelle de la roche (1/m)", Float) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces cachées", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _TRIPLANAR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FondMarinCommun.hlsl"

            TEXTURE2D(_Roche); SAMPLER(sampler_Roche);

            CBUFFER_START(UnityPerMaterial)
                float4 _Roche_ST;
                float _Ondulation, _VitesseOndulation, _EchelleRoche, _NiveauEau;
                half _Lumineux, _Caustiques;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(ParCopie)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Couleur)
            UNITY_INSTANCING_BUFFER_END(ParCopie)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 couleur : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                // Ondulation : la pointe se balance avec le courant, la base reste fixe.
                float w = v.color.a * v.color.a;
                float3 racine = TransformObjectToWorld(float3(0, 0, 0));
                float t = _Time.y * _VitesseOndulation + racine.x * 0.35 + racine.z * 0.27;
                ws += float3(sin(t) + 0.4 * sin(t * 2.3 + ws.y), 0, cos(t * 0.8) + 0.4 * sin(t * 1.7 + ws.y * 1.3)) * (_Ondulation * w);

                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                half4 c = (half4)UNITY_ACCESS_INSTANCED_PROP(ParCopie, _Couleur);
                o.couleur = half4(v.color.rgb * c.rgb, 1);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool face : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS) * (face ? 1.0h : -1.0h); // feuilles vues des deux côtés
                half3 albedo = i.couleur.rgb;
            #if defined(_TRIPLANAR)
                half3 poids = pow(abs(n), 4.0h);
                poids /= (poids.x + poids.y + poids.z);
                float3 pr = i.positionWS * _EchelleRoche;
                half3 roche = SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.zy).rgb * poids.x +
                              SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.xz).rgb * poids.y +
                              SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.xy).rgb * poids.z;
                albedo *= roche * 1.6h;
            #endif
                half3 couleur = EclairageFond(albedo, n, i.positionWS, 0.6h, _Caustiques, _NiveauEau) + albedo * _Lumineux;
                couleur = MixFog(couleur, i.fog);
                return half4(couleur, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
