using UnityEngine;

/// <summary>
/// Effets sonores de la canne à pêche : cliquetis du moulinet, fin du moulinet, touches, morsure,
/// ferrage et fil cassé. S'ajoute tout seul à chaque CanneAPeche au chargement de la scène
/// (lancer et plouf sont déjà dans CanneAPeche).
/// </summary>
[RequireComponent(typeof(CanneAPeche))]
public class SonsCanne : MonoBehaviour
{
    [Tooltip("Un cliquetis tous les X degrés de manivelle.")]
    [SerializeField] float degresParClic = 60f;

    CanneAPeche canne;
    Appat appat;
    float angleManivelle, cumul, dernierMoulinet = -10f;
    bool ligneALEau;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        foreach (var c in Object.FindObjectsByType<CanneAPeche>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.GetComponent<SonsCanne>() == null) c.gameObject.AddComponent<SonsCanne>();
    }

    void Awake() => canne = GetComponent<CanneAPeche>();

    void Start()
    {
        if (canne.axeManivelle != null) angleManivelle = canne.axeManivelle.localEulerAngles.x;
    }

    void OnDestroy()
    {
        if (appat == null) return;
        appat.quandTouche.RemoveListener(Touche);
        appat.quandMord.RemoveListener(Mord);
        appat.quandFerre.RemoveListener(Ferre);
        appat.quandRupture.RemoveListener(Rupture);
    }

    void Update()
    {
        // L'appât est créé par LiaisonCannePoissons : on le cherche jusqu'à ce qu'il existe.
        if (appat == null && canne.flotteur != null)
        {
            appat = canne.flotteur.GetComponent<Appat>();
            if (appat != null)
            {
                appat.quandTouche.AddListener(Touche);
                appat.quandMord.AddListener(Mord);
                appat.quandFerre.AddListener(Ferre);
                appat.quandRupture.AddListener(Rupture);
            }
        }

        Moulinet();

        // Ligne revenue au repos en mouliner = « clac » de fin (pas quand on la sort d'un coup).
        bool aLEau = canne.LigneALEau;
        if (ligneALEau && !aLEau && Time.time - dernierMoulinet < 0.3f && canne.axeManivelle != null)
            Sons.Jouer("MoulinetFin", canne.axeManivelle.position);
        ligneALEau = aLEau;
    }

    void Moulinet()
    {
        if (canne.axeManivelle == null) return;
        float angle = canne.axeManivelle.localEulerAngles.x;
        float delta = Mathf.Abs(Mathf.DeltaAngle(angleManivelle, angle));
        angleManivelle = angle;
        if (delta < 0.01f || delta > 90f) return;

        dernierMoulinet = Time.time;
        cumul += delta;
        if (cumul < degresParClic) return;

        cumul = 0f;
        // Plus on tourne vite, plus le cliquetis est aigu.
        float vitesse = delta / Mathf.Max(Time.deltaTime, 0.001f); // °/s
        Sons.Jouer("Moulinet", canne.axeManivelle.position, 0.8f, Mathf.Clamp(0.9f + vitesse / 1500f, 0.9f, 1.3f));

        // Poisson accroché : le fil tendu grince en plus, plus fort quand la tension monte.
        if (appat != null && appat.PoissonAccroche)
            Sons.Jouer("CanneEffort", canne.axeManivelle.position, Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(appat.Tension)), Random.Range(0.9f, 1.1f));
    }

    Vector3 Position => canne.flotteur != null ? canne.flotteur.position : transform.position;

    void Touche() => Sons.Jouer("TouchePoisson", Position, 0.6f);
    void Mord() => Sons.Jouer("TouchePoisson", Position, 1f, 1.25f);
    void Ferre() => Sons.Jouer("FlecheImpact", canne.bout.position, 0.5f, 1.3f);
    void Rupture() => Sons.Jouer("UIErreur", canne.bout.position);
}
