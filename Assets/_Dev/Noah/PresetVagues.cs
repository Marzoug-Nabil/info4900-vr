using System.Reflection;
using NaughtyWaterBuoyancy;
using UnityEngine;

/// <summary>
/// Scène démo de Noah : ligne « Vagues » du menu pause.
/// - Issa (par défaut) : le matériau et la hauteur des vagues du prefab EauJour, tels qu'ils sont au lancement.
/// - Aaron : son matériau EauMaritimeTest et des vagues presque plates (0,035), comme dans 01_Bateau.
/// L'horizon reprend le matériau de l'eau proche (même méthode que HorizonSuitEau, d'Issa).
/// Le choix est gardé (PlayerPrefs). Ne modifie pas le code d'Issa : la hauteur est réglée par réflexion.
/// </summary>
[DefaultExecutionOrder(50)] // après WaterWaves et HorizonSuitEau
public class PresetVagues : MonoBehaviour, IOptionMenu
{
    const string Cle = "Options.Vagues";

    public WaterWaves eau;
    public Renderer horizon;
    [Header("Aaron")]
    public Material materiauAaron;
    public float hauteurAaron = 0.035f;

    Material materiauIssa;
    float hauteurIssa;
    int actuel;

    static readonly FieldInfo ChampHauteur = typeof(WaterWaves).GetField("heightMultiplier", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly MethodInfo AjusterCollider = typeof(WaterWaves).GetMethod("ResizeBoxCollider", BindingFlags.NonPublic | BindingFlags.Instance);

    public string Titre => "Vagues";
    public string[] Choix => new[] { "Issa", "Aaron" };
    public int ChoixActuel => actuel;
    public int Ordre => 10;

    void Awake()
    {
        if (eau == null) eau = FindAnyObjectByType<WaterWaves>();
        if (eau == null) return;
        materiauIssa = eau.GetComponent<Renderer>().sharedMaterial;
        hauteurIssa = eau.HeightMultiplier;
    }

    void Start()
    {
        if (eau == null) return;
        actuel = PlayerPrefs.GetInt(Cle, 0);
        if (actuel != 0) Appliquer();
    }

    public void Choisir(int index)
    {
        actuel = Mathf.Clamp(index, 0, 1);
        PlayerPrefs.SetInt(Cle, actuel);
        Appliquer();
    }

    void Appliquer()
    {
        if (eau == null) return;
        bool issa = actuel == 0 || materiauAaron == null;
        var rendu = eau.GetComponent<Renderer>();
        rendu.sharedMaterial = issa ? materiauIssa : materiauAaron; // la prochaine instance part de ce matériau
        ChampHauteur?.SetValue(eau, issa ? hauteurIssa : hauteurAaron);
        eau.SyncMaterialParameters();
        AjusterCollider?.Invoke(eau, null);

        if (horizon != null)
        {
            Material source = rendu.material;
            Material copie = horizon.material;
            copie.shader = source.shader;
            copie.CopyPropertiesFromMaterial(source);
            copie.shaderKeywords = source.shaderKeywords;
        }
    }
}
