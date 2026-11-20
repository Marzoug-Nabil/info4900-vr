using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Relie la canne de Noah (CanneAPeche) à la pêche des poissons (Appat), sans modifier son script.
// À mettre sur le même objet que CanneAPeche.
//   - Le flotteur devient l'appât (Appat ajouté au démarrage) et flotte à la surface de l'eau.
//   - Coup de canne vers le haut  -> appat.Ferrer()
//   - Manivelle qui tourne        -> appat.Mouliner(vitesse)
//   - Touches, morsure, tension   -> vibrations des manettes
[RequireComponent(typeof(CanneAPeche))]
public class LiaisonCannePoissons : MonoBehaviour
{
    [Header("Ferrage (coup de canne vers le haut)")]
    [Tooltip("Vitesse du bout de la canne vers le haut (m/s) pour ferrer")]
    [SerializeField] float vitesseFerrage = 1.5f;
    [Tooltip("Temps minimal (s) entre deux ferrages")]
    [SerializeField] float pauseFerrage = 0.5f;

    [Header("Moulinet")]
    [Tooltip("Tours de manivelle par seconde qui comptent comme « mouliner à fond »")]
    [SerializeField] float toursParSecondeMax = 1.5f;

    [Header("Flotteur sur l'eau")]
    [SerializeField] bool flottaison = true;
    [Tooltip("Profondeur à laquelle le flotteur se stabilise (m)")]
    [SerializeField] float enfoncement = 0.05f;
    [SerializeField] float raideurFlottaison = 40f;
    [Tooltip("Freinage dans l'eau")]
    [SerializeField] float freinageEau = 3f;

    [Header("Vibrations")]
    [SerializeField] bool vibrations = true;

    CanneAPeche canne;
    XRGrabInteractable grab;
    Appat appat;
    Rigidbody flotteur;
    ZoneNage zone;

    Vector3 boutPrecedent;
    Quaternion manivellePrecedente;
    float dernierFerrage = -10f;
    float minuteurVibration;

    public Appat Appat => appat;

    void Start()
    {
        canne = GetComponent<CanneAPeche>();
        grab = GetComponent<XRGrabInteractable>();
        flotteur = canne.flotteur;
        zone = FindFirstObjectByType<ZoneNage>();

        if (flotteur == null)
        {
            Debug.LogWarning("[Pêche] La canne n'a pas de flotteur : liaison désactivée.");
            enabled = false;
            return;
        }

        appat = flotteur.GetComponent<Appat>();
        if (appat == null) appat = flotteur.gameObject.AddComponent<Appat>();

        appat.quandTouche.AddListener(() => VibrerCanne(0.2f, 0.05f));
        appat.quandMord.AddListener(() => VibrerCanne(0.8f, 0.25f));
        appat.quandFerre.AddListener(() => VibrerCanne(1f, 0.15f));
        appat.quandRupture.AddListener(() => VibrerCanne(1f, 0.4f));
        appat.quandRamene.AddListener(PoissonRamene);

        boutPrecedent = canne.bout.position;
        if (canne.axeManivelle != null) manivellePrecedente = canne.axeManivelle.localRotation;
    }

    void Update()
    {
        if (appat == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        DetecterFerrage(dt);
        DetecterMoulinet(dt);
        VibrerTension(dt);
    }

    // ---------- Ferrage ----------

    void DetecterFerrage(float dt)
    {
        Vector3 bout = canne.bout.position;
        float vitesseHaut = (bout.y - boutPrecedent.y) / dt;
        boutPrecedent = bout;

        // Seulement si un poisson s'intéresse à l'appât (sinon les gestes normaux ne font rien).
        if (!grab.isSelected || appat.PoissonInteresse == null || appat.PoissonAccroche) return;
        if (vitesseHaut < vitesseFerrage || Time.time - dernierFerrage < pauseFerrage) return;

        dernierFerrage = Time.time;
        appat.Ferrer();
    }

    // ---------- Moulinet ----------

    void DetecterMoulinet(float dt)
    {
        if (canne.axeManivelle == null) return;

        Quaternion r = canne.axeManivelle.localRotation;
        float degres = Quaternion.Angle(manivellePrecedente, r);
        manivellePrecedente = r;

        float toursParSeconde = degres / 360f / dt;
        if (toursParSeconde > 0.05f)
            appat.Mouliner(toursParSeconde / toursParSecondeMax);
    }

    // ---------- Flotteur ----------

    void FixedUpdate()
    {
        if (!flottaison || flotteur == null || flotteur.isKinematic || zone == null) return;

        float profondeur = zone.SurfaceY - flotteur.position.y;
        if (profondeur <= 0f) return; // dans l'air : la gravité fait son travail

        // Annule la gravité, puis ressort vers la ligne de flottaison (plus faible si un poisson tire).
        float raideur = raideurFlottaison * (appat != null && appat.PoissonAccroche ? 0.3f : 1f);
        Vector3 acceleration = -Physics.gravity + Vector3.up * ((profondeur - enfoncement) * raideur);
        acceleration -= flotteur.linearVelocity * freinageEau;
        flotteur.AddForce(acceleration, ForceMode.Acceleration);
    }

    // ---------- Poisson sorti de l'eau ----------

    void PoissonRamene()
    {
        VibrerCanne(0.6f, 0.2f);

        // Le poisson pend au flotteur : il ne doit pas cogner le flotteur ni la canne.
        Collider[] canneColliders = GetComponentsInChildren<Collider>();
        Collider colliderFlotteur = flotteur.GetComponent<Collider>();
        foreach (Poisson p in flotteur.GetComponentsInChildren<Poisson>())
        foreach (Collider cp in p.GetComponentsInChildren<Collider>())
        {
            if (colliderFlotteur != null) Physics.IgnoreCollision(cp, colliderFlotteur);
            foreach (Collider cc in canneColliders) Physics.IgnoreCollision(cp, cc);
        }
    }

    // ---------- Vibrations ----------

    void VibrerTension(float dt)
    {
        if (!vibrations || !appat.PoissonAccroche) return;

        minuteurVibration -= dt;
        if (minuteurVibration > 0f) return;
        minuteurVibration = 0.1f;

        float force = 0.15f + appat.Tension * 0.75f;
        VibrerCanne(force, 0.12f);
        if (canne.zoneManivelle != null && canne.zoneManivelle.isSelected)
            Haptique.Vibrer(canne.zoneManivelle.firstInteractorSelecting, force * 0.6f, 0.12f);
    }

    void VibrerCanne(float force, float duree)
    {
        if (vibrations && grab != null && grab.isSelected)
            Haptique.Vibrer(grab.firstInteractorSelecting, force, duree);
    }
}
