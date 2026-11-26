using UnityEngine;

/// <summary>
/// Signal visuel et sonore quand on attrape un poisson : son 2D + texte « Fish1 / 1,2 kg · 6 $ » qui monte.
/// S'installe tout seul au chargement du jeu, rien à placer.
/// (La vente a son propre signal, dans SeauVente.)
/// </summary>
public static class RetoursPeche
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Brancher()
    {
        Poisson.PoissonAttrape -= PoissonAttrape;
        Poisson.PoissonAttrape += PoissonAttrape;
    }

    static void PoissonAttrape(Poisson poisson)
    {
        if (poisson == null) return;
        Sons.Jouer2D("PoissonAttrape");

        string nom = poisson.Espece != null ? poisson.Espece.nomAffiche : "Poisson";
        string texte = $"{nom}\n{poisson.Poids:0.0} kg · {TablePrix.ValeurDe(poisson)} $";
        TexteFlottant.Afficher(texte, poisson.transform.position + Vector3.up * 0.3f, new Color(0.6f, 1f, 0.7f), 0.35f, 1.8f);
    }
}
