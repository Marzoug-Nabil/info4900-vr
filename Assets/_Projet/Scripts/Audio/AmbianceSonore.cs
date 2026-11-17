using NaughtyWaterBuoyancy;
using UnityEngine;

/// <summary>
/// Ambiance de la mer : boucles 2D (mer, vent) + sons 3D ponctuels autour du joueur (mouettes, vagues, grincements).
/// Sous l'eau (UnderwaterEffect d'Issa, ou caméra sous « niveauEau »), on passe en fondu à l'ambiance sous-marine.
/// À placer une fois par scène (prefab Prefabs/Decor/AmbianceSonore).
/// </summary>
public class AmbianceSonore : MonoBehaviour
{
    [Header("Boucles")]
    public AudioClip mer;
    public AudioClip vent;
    public AudioClip sousLeau;
    public AudioClip bulles;
    [Range(0f, 1f)] public float volumeMer = 0.6f;
    [Range(0f, 1f)] public float volumeVent = 0.25f;
    [Range(0f, 1f)] public float volumeSousLeau = 0.7f;
    [Range(0f, 1f)] public float volumeBulles = 0.3f;
    [Tooltip("Durée du fondu entre surface et sous l'eau (s).")]
    public float dureeFondu = 0.6f;

    [Header("Sons ponctuels (secondes entre deux sons, min et max)")]
    public Vector2 delaiMouettes = new Vector2(6f, 16f);
    public Vector2 delaiVagues = new Vector2(3f, 7f);
    public Vector2 delaiGrincements = new Vector2(5f, 12f);
    public Vector2 delaiBullesSousLeau = new Vector2(2f, 5f);
    [Tooltip("Coché dans la scène du bateau, décoché sous l'eau.")]
    public bool surBateau = true;

    [Header("Détection sous l'eau")]
    [Tooltip("Vide : cherché automatiquement dans la scène.")]
    public UnderwaterEffect effetSousLeau;
    [Tooltip("Utilisé seulement s'il n'y a pas d'UnderwaterEffect.")]
    public float niveauEau = 0f;

    AudioSource sourceMer, sourceVent, sourceSousLeau, sourceBulles;
    Transform tete;
    float melange; // 0 = surface, 1 = sous l'eau
    bool etaitDessous;
    float prochaineMouette, prochaineVague, prochainGrincement, prochaineBulle;

    void Awake()
    {
        sourceMer = Boucle("Mer", mer);
        sourceVent = Boucle("Vent", vent);
        sourceSousLeau = Boucle("Sous l'eau", sousLeau);
        sourceBulles = Boucle("Bulles", bulles);
        if (effetSousLeau == null) effetSousLeau = FindAnyObjectByType<UnderwaterEffect>();
    }

    void Start()
    {
        float t = Time.time;
        prochaineMouette = t + Random.Range(1f, delaiMouettes.y);
        prochaineVague = t + Random.Range(0.5f, delaiVagues.y);
        prochainGrincement = t + Random.Range(2f, delaiGrincements.y);
        prochaineBulle = t + delaiBullesSousLeau.x;
        etaitDessous = EstDessous();
        melange = etaitDessous ? 1f : 0f;
        AppliquerVolumes();
    }

    AudioSource Boucle(string nom, AudioClip clip)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.spatialBlend = 0f; // 2D : l'ambiance entoure le joueur
        s.playOnAwake = false;
        s.volume = 0f;
        if (clip != null)
        {
            s.Play();
            s.time = Random.Range(0f, clip.length); // départ décalé : pas toujours le même début
        }
        return s;
    }

    bool EstDessous()
    {
        if (effetSousLeau != null && effetSousLeau.isActiveAndEnabled) return effetSousLeau.IsUnderwater;
        return Tete() != null && tete.position.y < niveauEau;
    }

    Transform Tete()
    {
        if (tete == null && Camera.main != null) tete = Camera.main.transform;
        return tete;
    }

    void Update()
    {
        if (Tete() == null) return;

        // Entrée et sortie de l'eau.
        bool dessous = EstDessous();
        if (dessous != etaitDessous)
        {
            Sons.Jouer(dessous ? "PloufGrand" : "PloufPetit", tete.position);
            etaitDessous = dessous;
        }

        float cible = dessous ? 1f : 0f;
        if (melange != cible)
        {
            melange = Mathf.MoveTowards(melange, cible, Time.deltaTime / Mathf.Max(0.01f, dureeFondu));
            AppliquerVolumes();
        }

        float t = Time.time;
        if (!dessous)
        {
            if (t >= prochaineMouette)
            {
                Sons.Jouer("Mouette", Autour(15f, 35f, 6f, 15f));
                prochaineMouette = t + Random.Range(delaiMouettes.x, delaiMouettes.y);
            }
            if (t >= prochaineVague)
            {
                Sons.Jouer("Vague", Autour(4f, 12f, -1.5f, -0.5f), Random.Range(0.5f, 1f));
                prochaineVague = t + Random.Range(delaiVagues.x, delaiVagues.y);
            }
            if (surBateau && t >= prochainGrincement)
            {
                Sons.Jouer("BateauGrincement", Autour(1f, 3f, -1.5f, -0.5f));
                prochainGrincement = t + Random.Range(delaiGrincements.x, delaiGrincements.y);
            }
        }
        else if (t >= prochaineBulle)
        {
            Sons.Jouer("Bulle", Autour(0.5f, 2f, -0.5f, 1f));
            prochaineBulle = t + Random.Range(delaiBullesSousLeau.x, delaiBullesSousLeau.y);
        }
    }

    void AppliquerVolumes()
    {
        float surface = 1f - melange;
        sourceMer.volume = volumeMer * surface;
        sourceVent.volume = volumeVent * surface;
        sourceSousLeau.volume = volumeSousLeau * melange;
        sourceBulles.volume = volumeBulles * melange;
    }

    /// Point au hasard autour de la tête : distance horizontale [dMin, dMax], hauteur relative [hMin, hMax].
    Vector3 Autour(float dMin, float dMax, float hMin, float hMax)
    {
        Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(dMin, dMax);
        return tete.position + new Vector3(dir.x, Random.Range(hMin, hMax), dir.y);
    }
}
