using System;
using UnityEngine;

/// <summary>
/// Portefeuille du joueur. Statique : l'argent reste d'une scène à l'autre.
/// Exemples : Argent.Ajouter(12); if (Argent.Depenser(30)) { ... }
/// </summary>
public static class Argent
{
    public static int Solde { get; private set; }

    /// <summary>(nouveau solde, variation)</summary>
    public static event Action<int, int> Change;

    // Remise à zéro quand on relance le mode Play sans recharger les scripts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        Solde = 0;
        Change = null;
    }

    public static void Ajouter(int montant)
    {
        if (montant == 0) return;
        Solde += montant;
        Change?.Invoke(Solde, montant);
    }

    /// <summary>Retire l'argent si le joueur en a assez. Retourne false sinon.</summary>
    public static bool Depenser(int montant)
    {
        if (montant < 0 || montant > Solde) return false;
        Solde -= montant;
        if (montant != 0) Change?.Invoke(Solde, -montant);
        return true;
    }

    public static void Reinitialiser()
    {
        int ancien = Solde;
        Solde = 0;
        if (ancien != 0) Change?.Invoke(0, -ancien);
    }
}
