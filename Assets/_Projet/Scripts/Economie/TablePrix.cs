using System;
using UnityEngine;

/// <summary>
/// Tableau des prix : combien rapporte chaque espèce (par kg).
/// L'asset est dans Prefabs/Decor/Vente/Resources/TablePrix.asset (créé par Outils → Ayoube → Créer la vente).
/// Valeur d'un poisson = prix au kg × poids, arrondi (au moins 1).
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

    /// <summary>Valeur de vente d'un poisson (sans table : 5 $/kg).</summary>
    public static int ValeurDe(Poisson poisson)
    {
        if (poisson == null) return 0;
        var table = Instance;
        return table != null ? table.Valeur(poisson.Espece, poisson.Poids)
                             : Mathf.Max(1, Mathf.RoundToInt(5f * poisson.Poids));
    }
}
