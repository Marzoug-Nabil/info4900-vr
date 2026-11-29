using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scène démo de Noah : ligne « Ciel » du menu pause.
/// - Ayoube : son ciel (Ciel.mat), le prefab CielEtHorizon (îles lointaines, nuages), sa brume et sa lumière.
/// - Aaron (par défaut, choisi pour 01_Bateau) : son ciel côtier (CielMaritime), ses îles côtières, sa brume et sa lumière (celles de 01_Bateau).
/// Le choix est gardé (PlayerPrefs).
/// </summary>
public class PresetCiel : MonoBehaviour, IOptionMenu
{
    const string Cle = "Options.Ciel2"; // nouvelle clé : les anciens choix (Ayoube par défaut) sont oubliés

    [Header("Ayoube")]
    public Material cielAyoube;
    public GameObject decorAyoube;
    [Header("Aaron")]
    public Material cielAaron;
    public GameObject[] decorAaron;

    // Réglages d'Ayoube (CreerDecorAyoube.cs).
    static readonly Color BrumeAyoube = new Color(0.68f, 0.78f, 0.88f);
    const float BrumeDebutAyoube = 120f, BrumeFinAyoube = 600f;

    // Réglages d'Aaron : ceux de la scène au lancement (copie de 01_Bateau).
    AmbientMode ambianceAaron;
    Color cielAmbiantAaron, horizonAmbiantAaron, solAmbiantAaron, brumeAaron;
    float brumeDebutAaron, brumeFinAaron;
    int actuel;

    public string Titre => "Ciel";
    public string[] Choix => new[] { "Ayoube", "Aaron" };
    public int ChoixActuel => actuel;
    public int Ordre => 20;

    void Awake()
    {
        ambianceAaron = RenderSettings.ambientMode;
        cielAmbiantAaron = RenderSettings.ambientSkyColor;
        horizonAmbiantAaron = RenderSettings.ambientEquatorColor;
        solAmbiantAaron = RenderSettings.ambientGroundColor;
        brumeAaron = RenderSettings.fogColor;
        brumeDebutAaron = RenderSettings.fogStartDistance;
        brumeFinAaron = RenderSettings.fogEndDistance;
    }

    void Start()
    {
        // Les îles lointaines d'Ayoube sont à ~500 m : la caméra doit voir assez loin.
        var cam = Camera.main;
        if (cam != null && cam.farClipPlane < 1000f) cam.farClipPlane = 1000f;
        actuel = PlayerPrefs.GetInt(Cle, 1); // Aaron par défaut
        Appliquer();
    }

    public void Choisir(int index)
    {
        actuel = Mathf.Clamp(index, 0, 1);
        PlayerPrefs.SetInt(Cle, actuel);
        Appliquer();
    }

    void Appliquer()
    {
        bool ayoube = actuel == 0;
        if (decorAyoube != null) decorAyoube.SetActive(ayoube);
        if (decorAaron != null)
            foreach (var go in decorAaron) if (go != null) go.SetActive(!ayoube);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        if (ayoube)
        {
            RenderSettings.skybox = cielAyoube;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fogColor = BrumeAyoube;
            RenderSettings.fogStartDistance = BrumeDebutAyoube;
            RenderSettings.fogEndDistance = BrumeFinAyoube;
        }
        else
        {
            RenderSettings.skybox = cielAaron;
            RenderSettings.ambientMode = ambianceAaron;
            RenderSettings.ambientSkyColor = cielAmbiantAaron;
            RenderSettings.ambientEquatorColor = horizonAmbiantAaron;
            RenderSettings.ambientGroundColor = solAmbiantAaron;
            RenderSettings.fogColor = brumeAaron;
            RenderSettings.fogStartDistance = brumeDebutAaron;
            RenderSettings.fogEndDistance = brumeFinAaron;
        }
        DynamicGI.UpdateEnvironment(); // lumière ambiante recalculée d'après le nouveau ciel
    }
}
