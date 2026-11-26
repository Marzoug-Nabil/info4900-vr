// Simulation des vaguelettes (équation des ondes) sur une texture qui suit le joueur.
// Piloté par RemousEau.cs : un pas de simulation par Graphics.Blit.
// r = hauteur de l'eau maintenant, g = hauteur au pas précédent.
Shader "Hidden/SimulationRemous"
{
    Properties
    {
        _MainTex ("État", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define IMPULSIONS_MAX 24 // = ImpulsionsMax dans RemousEau.cs

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _Decalage;      // déplacement de la zone depuis le pas précédent (UV) : l'eau reste fixe dans le monde
            float _Amortissement;  // perte d'énergie à chaque pas
            float4 _Impulsions[IMPULSIONS_MAX]; // u, v, rayon (UV), hauteur ajoutée
            int _NbImpulsions;

            float2 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv + _Decalage;
                float2 t = _MainTex_TexelSize.xy;
                float2 etat = tex2D(_MainTex, uv).rg;
                float voisins = tex2D(_MainTex, uv + float2(t.x, 0)).r + tex2D(_MainTex, uv - float2(t.x, 0)).r
                              + tex2D(_MainTex, uv + float2(0, t.y)).r + tex2D(_MainTex, uv - float2(0, t.y)).r;

                // Équation des ondes : chaque point est tiré vers la moyenne de ses voisins, avec l'élan du pas précédent.
                float h = (voisins * 0.5 - etat.g) * _Amortissement;

                // Ce qui pousse l'eau (mains, corps) : bosse ou creux en forme de cloche.
                for (int k = 0; k < _NbImpulsions; k++)
                {
                    float4 p = _Impulsions[k];
                    float2 d = (i.uv - p.xy) / p.z;
                    h += p.w * exp(-dot(d, d));
                }

                // Près des bords de la zone, les vagues s'éteignent au lieu de rebondir.
                float2 bord = min(i.uv, 1.0 - i.uv);
                h *= saturate(min(bord.x, bord.y) * 20.0);

                return float2(h, etat.r);
            }
            ENDCG
        }
    }
}
