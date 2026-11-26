using System;
using UnityEngine;

/// <summary>
/// Tableau des prix : combien rapporte chaque espèce.
/// Depuis le 24/11 : le prix vient de l'espèce elle-même (EspecePoisson.prixParPoisson, réglé par Nabil),
/// avec le bonus des versions rares (géant ×1,5, albinos ×5, doré ×10) → poisson.Valeur.
/// L'ancienne liste « prix au kg » reste seulement pour une espèce qui n'aurait pas de prix.
/// </summary>
[CreateAssetMenu(menuName = "Projet/Table des prix", fileName = "TablePrix")]
public class TablePrix : ScriptableObject
{
    [Serializable]
    public class Ligne
    {
        public EspecePoisson espece;
        [Min(0f)] public float prixParKg = 5f;
    }

    public Ligne[] lignes = new Ligne[0];
    [Tooltip("Prix au kg d'une espèce absente de la liste.")]
    public float prixParKgDefaut = 5f;

    static TablePrix instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reinitialiser() => instance = null;

    public static TablePrix Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<TablePrix>("TablePrix");
            return instance;
        }
    }

    public float PrixParKg(EspecePoisson espece)
    {
        if (espece != null && lignes != null)
            foreach (var l in lignes)
                if (l.espece == espece) return l.prixParKg;
        return prixParKgDefaut;
    }

    public int Valeur(EspecePoisson espece, float poidsKg) =>
        Mathf.Max(1, Mathf.RoundToInt(PrixParKg(espece) * poidsKg));

    /// <summary>Prix d'un poisson de cette espèce (sans bonus), pour le panneau des prix.</summary>
    public static float PrixDeLEspece(EspecePoisson espece) => espece != null ? espece.prixParPoisson : 0f;

    /// <summary>Valeur de vente d'un poisson : le prix de son espèce (+ bonus si rare).</summary>
    public static int ValeurDe(Poisson poisson)
    {
        if (poisson == null) return 0;
        if (poisson.Espece != null && poisson.Espece.prixParPoisson > 0f)
            return Mathf.Max(1, Mathf.RoundToInt(poisson.Valeur));

        // Ancien calcul (prix au kg), seulement si l'espèce n'a pas de prix.
        var table = Instance;
        return table != null ? table.Valeur(poisson.Espece, poisson.Poids)
                             : Mathf.Max(1, Mathf.RoundToInt(5f * poisson.Poids));
    }
}
