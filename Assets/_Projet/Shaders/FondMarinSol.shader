// Sol du fond marin : sable, gravier et roche mélangés par les couleurs de sommet (R = gravier, G = roche, B = ombre),
// textures Poly Haven (CC0). Le sable et le gravier sont plaqués vu du dessus, la roche des trois côtés (pentes).
// Caustiques animées, brouillard, rendu stéréo (Quest). Créé par Outils > Noah > Créer le fond marin.
Shader "Projet/FondMarinSol"
{
    Properties
    {
        _Sable ("Sable", 2D) = "white" {}
        _SableNormale ("Sable (normale)", 2D) = "bump" {}
        _Gravier ("Gravier", 2D) = "white" {}
        _Roche ("Roche", 2D) = "white" {}
        _TeinteSable ("Teinte du sable", Color) = (1, 0.95, 0.85, 1)
        _TeinteGravier ("Teinte du gravier", Color) = (0.85, 0.85, 0.8, 1)
        _TeinteRoche ("Teinte de la roche", Color) = (0.6, 0.65, 0.62, 1)
        _EchelleSable ("Échelle du sable (1/m)", Float) = 0.22
        _EchelleGravier ("Échelle du gravier (1/m)", Float) = 0.3
        _EchelleRoche ("Échelle de la roche (1/m)", Float) = 0.15
        _ForceNormale ("Relief du sable", Range(0, 2)) = 0.8
        _Caustiques ("Caustiques", Range(0, 2)) = 0.9
        _NiveauEau ("Niveau de l'eau (y)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FondMarinCommun.hlsl"

            TEXTURE2D(_Sable); SAMPLER(sampler_Sable);
            TEXTURE2D(_SableNormale); SAMPLER(sampler_SableNormale);
            TEXTURE2D(_Gravier); SAMPLER(sampler_Gravier);
            TEXTURE2D(_Roche); SAMPLER(sampler_Roche);

            CBUFFER_START(UnityPerMaterial)
                float4 _Sable_ST, _SableNormale_ST, _Gravier_ST, _Roche_ST;
                half4 _TeinteSable, _TeinteGravier, _TeinteRoche;
                float _EchelleSable, _EchelleGravier, _EchelleRoche;
                half _ForceNormale, _Caustiques;
                float _NiveauEau;
            CBUFFER_END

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
                half4 color : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                float2 xz = i.positionWS.xz;

                half3 sable = SAMPLE_TEXTURE2D(_Sable, sampler_Sable, xz * _EchelleSable).rgb * _TeinteSable.rgb;
                half3 gravier = SAMPLE_TEXTURE2D(_Gravier, sampler_Gravier, xz * _EchelleGravier).rgb * _TeinteGravier.rgb;

                // Roche plaquée des trois côtés (pas d'étirement sur les pentes raides).
                half3 poids = pow(abs(n), 4.0h);
                poids /= (poids.x + poids.y + poids.z);
                float3 pr = i.positionWS * _EchelleRoche;
                half3 roche = (SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.zy).rgb * poids.x +
                               SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.xz).rgb * poids.y +
                               SAMPLE_TEXTURE2D(_Roche, sampler_Roche, pr.xy).rgb * poids.z) * _TeinteRoche.rgb;

                half g = i.color.r, r = i.color.g;
                half3 albedo = lerp(lerp(sable, gravier, g), roche, r);
                albedo *= 1.0h - 0.75h * i.color.b; // B = ombre (intérieur des tunnels)

                // Rides du sable : la normale de la texture penche la normale du sol (sauf sur la roche).
                half3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_SableNormale, sampler_SableNormale, xz * _EchelleSable));
                n = normalize(n + half3(tn.x, 0, tn.y) * _ForceNormale * (1.0h - r));

                half3 couleur = EclairageFond(albedo, n, i.positionWS, 0.35h, _Caustiques * (1.0h - r * 0.5h), _NiveauEau);
                couleur = MixFog(couleur, i.fog);
                return half4(couleur, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
