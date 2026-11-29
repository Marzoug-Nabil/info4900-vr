Shader "Aaron/FaisceauTeleportation"
{
    Properties { _Teinte ("Teinte du faisceau", Color) = (0.08, 0.48, 1, 0.7) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Teinte;
            CBUFFER_END

            struct Entree
            {
                float4 position : POSITION;
                float3 normale : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Sortie
            {
                float4 position : SV_POSITION;
                float3 monde : TEXCOORD0;
                half3 normale : TEXCOORD1;
                float hauteur : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Sortie Vert(Entree e)
            {
                Sortie s;
                UNITY_SETUP_INSTANCE_ID(e);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(s);
                s.position = TransformObjectToHClip(e.position.xyz);
                s.monde = TransformObjectToWorld(e.position.xyz);
                s.normale = TransformObjectToWorldNormal(e.normale);
                s.hauteur = e.uv.y;
                return s;
            }
            half4 Frag(Sortie s) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(s);
                half face = abs(dot(normalize(s.normale), normalize(GetWorldSpaceViewDir(s.monde))));
                half fondu = (1 - smoothstep(0.20, 1, s.hauteur)) * lerp(0.27, 0.78, face);
                return half4(_Teinte.rgb, _Teinte.a * fondu);
            }
            ENDHLSL
        }
    }
}
