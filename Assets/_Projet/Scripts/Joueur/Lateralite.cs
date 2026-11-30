using System;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Option « Main » du menu pause : Droitier ou Gaucher. Le choix est gardé (PlayerPrefs).
/// - Droitier : propulseur au poignet gauche (bouton X), montre au poignet droit.
/// - Gaucher : tout est inversé (propulseur au poignet droit, bouton A ; montre au poignet gauche).
/// Ajoutée toute seule au XR Origin par le propulseur et la montre (Installer).
/// </summary>
public class Lateralite : MonoBehaviour, IOptionMenu
{
    const string Cle = "Options.Lateralite";

    /// Vrai si le joueur a choisi Gaucher.
    public static bool Gaucher => PlayerPrefs.GetInt(Cle, 0) == 1;
    /// Main du propulseur (la main qui ne sert pas aux outils).
    public static MainVirtuelle.Cote CotePropulseur => Gaucher ? MainVirtuelle.Cote.Droite : MainVirtuelle.Cote.Gauche;
    /// Main de la montre (l'autre poignet que le propulseur).
    public static MainVirtuelle.Cote CoteMontre => Gaucher ? MainVirtuelle.Cote.Gauche : MainVirtuelle.Cote.Droite;
    /// Appelé quand le joueur change de main.
    public static event Action Change;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() => Change = null;

    public string Titre => "Main";
    public string[] Choix => new[] { "Droitier", "Gaucher" };
    public int ChoixActuel => Gaucher ? 1 : 0;
    public int Ordre => 2;

    public void Choisir(int index)
    {
        int valeur = Mathf.Clamp(index, 0, 1);
        if (valeur == ChoixActuel) return;
        PlayerPrefs.SetInt(Cle, valeur);
        Change?.Invoke();
    }

    /// Met l'option sur le XR Origin si elle n'y est pas encore (une seule dans la scène).
    public static void Installer()
    {
        if (FindAnyObjectByType<Lateralite>() != null) return;
        var origine = FindAnyObjectByType<XROrigin>();
        if (origine != null) origine.gameObject.AddComponent<Lateralite>();
    }
}
