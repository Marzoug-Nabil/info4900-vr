// Fonctions communes aux shaders du fond marin (sol et décor).
#ifndef FOND_MARIN_COMMUN_INCLUDED
#define FOND_MARIN_COMMUN_INCLUDED

// Reflets de lumière qui dansent sur le fond (caustiques), sans texture : deux réseaux de vagues croisés.
// Retourne 0 (rien) à 1 (ligne de lumière vive).
half Caustiques(float3 positionWS, float temps)
{
    float2 p = positionWS.xz * 0.45;
    float a = sin(p.x * 2.1 + sin(p.y * 1.7 + temps * 0.9) * 1.6 + temps * 0.6);
    float b = sin(p.y * 2.3 + sin(p.x * 1.9 - temps * 0.7) * 1.6 - temps * 0.5);
    float c = sin((p.x + p.y) * 1.6 + sin(p.x * 1.1 + temps * 0.4) * 1.2 + temps * 0.8);
    float v = abs(a + b + c) / 3.0;
    return (half)pow(saturate(1.0 - v * 2.2), 4.0);
}

// Lampe de plongée du joueur (LampePoche) : variables globales, calculées ici (le décor en instancing n'a pas
// les lumières URP par objet). _LampePosition.w = 1 si allumée ; _LampeParams = (1/portée², cos extérieur, 1/(cos int - cos ext), intensité).
float4 _LampePosition;
float4 _LampeDirection;
float4 _LampeParams;
half4 _LampeCouleur;

half3 Lampe(half3 albedo, half3 normalWS, float3 positionWS)
{
    if (_LampePosition.w < 0.5) return half3(0, 0, 0);
    float3 d = _LampePosition.xyz - positionWS;
    float d2 = max(dot(d, d), 1e-4);
    float3 l = d * rsqrt(d2);
    float att = saturate(1.0 - d2 * _LampeParams.x);
    att *= att;
    float cone = saturate((dot(-l, _LampeDirection.xyz) - _LampeParams.y) * _LampeParams.z);
    half eclaire = (half)(att * cone * cone * _LampeParams.w);
    return albedo * _LampeCouleur.rgb * eclaire * saturate(dot(normalWS, (half3)l) * 0.8h + 0.2h);
}

// Éclairage simple et léger (Quest) : lumière principale enveloppante, ambiance (SH) et caustiques.
half3 EclairageFond(half3 albedo, half3 normalWS, float3 positionWS, half enveloppe, half forceCaustiques, float niveauEau)
{
    Light lumiere = GetMainLight();
    half ndl = saturate((dot(normalWS, lumiere.direction) + enveloppe) / (1.0h + enveloppe));
    half3 ambiance = SampleSH(normalWS);
    // Les caustiques s'éteignent avec la profondeur et sur les faces tournées vers le bas.
    half profondeur = (half)saturate((niveauEau - positionWS.y) / 25.0);
    half sousLEau = (half)step(positionWS.y, niveauEau); // pas de caustiques hors de l'eau (rochers du large)
    half caus = Caustiques(positionWS, _Time.y) * forceCaustiques * saturate(normalWS.y) * (1.0h - profondeur * 0.8h) * sousLEau;
    half3 lumiereDirecte = lumiere.color * (ndl + caus);
    return albedo * (lumiereDirecte * (1.0h - profondeur * 0.5h * sousLEau) + ambiance) + Lampe(albedo, normalWS, positionWS);
}

#endif
