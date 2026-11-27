using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Relie la canne de Noah (CanneAPeche) à la pêche des poissons (Appat), sans modifier son script.
// À mettre sur le même objet que CanneAPeche.
//   - Le flotteur devient l'appât (Appat ajouté au démarrage) et flotte à la surface de l'eau.
//   - Coup de canne vers le haut pendant la morsure -> appat.Ferrer()
//     (les petits gestes pendant le grignotage sont ignorés : seul un vrai coup trop tôt fait fuir)
//   - Manivelle qui tourne        -> appat.Mouliner(vitesse)
//   - Élan vers l'arrière/le haut avec un poisson épuisé -> canne.SortirFlotteur() (le poisson sort de l'eau)
//   - Touches, morsure, tension   -> vibrations des manettes
[RequireComponent(typeof(CanneAPeche))]
public class LiaisonCannePoissons : MonoBehaviour
{
    [Header("Ferrage (coup de canne vers le haut)")]
    [Tooltip("Vitesse du bout de la canne vers le haut (m/s) pour ferrer")]
    [SerializeField] float vitesseFerrage = 1.5f;
    [Tooltip("Un coup de canne avant la morsure fait fuir le poisson seulement s'il dépasse cette vitesse (m/s)")]
    [SerializeField] float vitesseFerrageTropTot = 4f;
    [Tooltip("Temps minimal (s) entre deux ferrages")]
    [SerializeField] float pauseFerrage = 0.5f;

    [Header("Sortir le poisson (élan vers l'arrière)")]
    [Tooltip("Vitesse du bout de la canne vers l'arrière et le haut (m/s) pour sortir le poisson")]
    [SerializeField] float vitesseSortie = 2.5f;
    [Tooltip("Le poisson doit être épuisé (sinon, il faut d'abord le fatiguer au moulinet)")]
    [SerializeField] bool sortieSeulementSiEpuise = true;

    [Header("Moulinet")]
    [Tooltip("Tours de manivelle par seconde qui comptent comme « mouliner à fond »")]
    [SerializeField] float toursParSecondeMax = 1.5f;

    [Header("Flotteur sur l'eau")]
    [SerializeField] bool flottaison = true;
    [Tooltip("Profondeur à laquelle le flotteur se stabilise (m)")]
    [SerializeField] float enfoncement = 0.05f;
    [SerializeField] float raideurFlottaison = 40f;
    [Tooltip("Freinage horizontal dans l'eau")]
    [SerializeField] float freinageEau = 3f;
    [Tooltip("Freinage vertical : proche de 2·√raideur, le flotteur se pose sans rebondir")]
    [SerializeField] float freinageVertical = 11f;

    [Header("Vibrations")]
    [SerializeField] bool vibrations = true;

    CanneAPeche canne;
    XRGrabInteractable grab;
    Appat appat;
    Rigidbody flotteur;
    ZoneNage zone;
    NaughtyWaterBuoyancy.WaterVolume eau;

    Vector3 boutPrecedent, rigPrecedent;
    Transform rig; // XR Origin : on enlève le mouvement du bateau qui flotte
    Quaternion manivellePrecedente;
    float dernierFerrage = -10f;
    float minuteurVibration;

    // Poissons qui pendent à l'hameçon : rotation de base (tête en haut) et moment de la prise.
    readonly System.Collections.Generic.List<(Poisson poisson, Quaternion baseLocale, float debut)> pendus =
        new System.Collections.Generic.List<(Poisson, Quaternion, float)>();

    public Appat Appat => appat;

    void Start()
    {
        canne = GetComponent<CanneAPeche>();
        grab = GetComponent<XRGrabInteractable>();
        flotteur = canne.flotteur;
        zone = FindFirstObjectByType<ZoneNage>();
        eau = FindFirstObjectByType<NaughtyWaterBuoyancy.WaterVolume>();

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
        var origine = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origine != null) { rig = origine.transform; rigPrecedent = rig.position; }
        if (canne.axeManivelle != null) manivellePrecedente = canne.axeManivelle.localRotation;
    }

    void Update()
    {
        if (appat == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        InformerCanne();
        AnimerPoissonsPendus();
        DetecterFerrage(dt);
        DetecterSortie();
        DetecterMoulinet(dt);
        VibrerTension(dt);
    }

    // ---------- État de la ligne pour la canne ----------

    void InformerCanne()
    {
        bool poissonPendu = flotteur.GetComponentInChildren<Poisson>() != null;
        // Pas de relance tant qu'un poisson s'occupe de l'appât ou pend à l'hameçon (il faut le déposer).
        canne.ligneOccupee = appat.PoissonInteresse != null || poissonPendu;
        // Un poisson pas encore épuisé ne se laisse pas sortir de l'eau : il tire du fil.
        canne.retenirDansLEau = appat.PoissonAccroche &&
            appat.PoissonInteresse.EtatActuel != PoissonMordeur.Etat.Epuise;

        // La tige plie vers le poisson : tension du combat, ou poids du poisson qui pend.
        float tension = appat.PoissonAccroche ? 0.25f + appat.Tension * 0.75f : 0f;
        foreach (var p in pendus)
            if (p.poisson != null)
                tension = Mathf.Max(tension, 0.3f + 0.5f * Mathf.Clamp01(p.poisson.Poids / 5f));
        canne.tensionPoisson = tension;
    }

    // ---------- Ferrage ----------

    void DetecterFerrage(float dt)
    {
        Vector3 bout = canne.bout.position;
        float deplacement = bout.y - boutPrecedent.y;
        boutPrecedent = bout;
        if (rig != null)
        {
            deplacement -= rig.position.y - rigPrecedent.y; // le bateau qui monte n'est pas un coup de canne
            rigPrecedent = rig.position;
        }
        float vitesseHaut = deplacement / dt;

        // Seulement si un poisson s'intéresse à l'appât (sinon les gestes normaux ne font rien).
        if (!grab.isSelected || appat.PoissonInteresse == null || appat.PoissonAccroche) return;
        float seuil = appat.PeutFerrer ? vitesseFerrage : vitesseFerrageTropTot;
        if (vitesseHaut < seuil || Time.time - dernierFerrage < pauseFerrage) return;

        dernierFerrage = Time.time;
        appat.Ferrer();
    }

    // ---------- Sortir le poisson d'un élan ----------

    void DetecterSortie()
    {
        if (!canne.EstTenue || !canne.LigneALEau || !appat.PoissonAccroche || !appat.EstDansLEau) return;
        if (sortieSeulementSiEpuise && appat.PoissonInteresse.EtatActuel != PoissonMordeur.Etat.Epuise) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        // Geste naturel : lever la canne en la ramenant vers soi.
        Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 arriereHaut = (Vector3.up - avant).normalized;
        if (Vector3.Dot(canne.VitesseBout, arriereHaut) > vitesseSortie)
            canne.SortirFlotteur();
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

        // Le flotteur suit les vagues d'Issa (sinon le niveau plat de la zone).
        float surface = eau != null ? eau.GetWaterLevel(flotteur.position) : zone.SurfaceY;
        float profondeur = surface - flotteur.position.y;
        if (profondeur <= 0f) return; // dans l'air : la gravité fait son travail

        // Annule la gravité, puis ressort vers la ligne de flottaison (plus faible si un poisson tire).
        float raideur = raideurFlottaison * (appat != null && appat.PoissonAccroche ? 0.3f : 1f);
        Vector3 acceleration = -Physics.gravity + Vector3.up * ((profondeur - enfoncement) * raideur);
        Vector3 v = flotteur.linearVelocity;
        acceleration -= new Vector3(v.x * freinageEau, v.y * freinageVertical, v.z * freinageEau);
        flotteur.AddForce(acceleration, ForceMode.Acceleration);
    }

    // ---------- Poisson sorti de l'eau ----------

    void PoissonRamene()
    {
        VibrerCanne(0.6f, 0.2f);

        // Le poisson pend au flotteur : il ne doit pas cogner le flotteur ni la canne.
        Collider[] canneColliders = GetComponentsInChildren<Collider>(true);
        Collider colliderFlotteur = flotteur.GetComponent<Collider>();
        foreach (Poisson p in flotteur.GetComponentsInChildren<Poisson>())
        {
            foreach (Collider cp in p.GetComponentsInChildren<Collider>())
            {
                if (colliderFlotteur != null) Physics.IgnoreCollision(cp, colliderFlotteur);
                foreach (Collider cc in canneColliders) Physics.IgnoreCollision(cp, cc);
            }

            if (pendus.Exists(x => x.poisson == p)) continue;
            AccrocherAHamecon(p, Quaternion.identity);
            pendus.Add((p, p.transform.localRotation, Time.time));
        }
    }

    // ---------- Poisson à l'hameçon ----------

    /// Place le poisson tête en haut, la bouche sur l'hameçon. Il était attaché là où il nageait
    /// (souvent à 20-50 cm du flotteur), ce qui le faisait flotter dans le vide à côté de la ligne.
    void AccrocherAHamecon(Poisson p, Quaternion balancement)
    {
        Transform t = p.transform;
        CapsuleCollider cap = p.GetComponent<CapsuleCollider>();
        Vector3 axe = cap == null ? Vector3.forward : cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;

        // Axe de la longueur (tête = +axe) vers le haut du flotteur, donc vers la ligne.
        Transform f = flotteur.transform;
        t.rotation = Quaternion.FromToRotation(t.TransformDirection(axe), f.up) * t.rotation;
        t.rotation = t.rotation * balancement;

        Vector3 boucheLocale = cap != null ? cap.center + axe * (cap.height * 0.5f - cap.radius * 0.5f) : Vector3.zero;
        t.position += canne.PointHamecon - t.TransformPoint(boucheLocale);
    }

    /// Le poisson pendu se débat (fort au début, puis il se fatigue), en restant accroché par la bouche.
    void AnimerPoissonsPendus()
    {
        for (int i = pendus.Count - 1; i >= 0; i--)
        {
            var (p, baseLocale, debut) = pendus[i];
            // Déposé dans la glacière (ou décroché) : on arrête.
            if (p == null || p.transform.parent != flotteur.transform || p.EtatActuel != Poisson.Etat.Attrape)
            {
                pendus.RemoveAt(i);
                continue;
            }

            float age = Time.time - debut;
            float force = Mathf.Lerp(28f, 6f, Mathf.Clamp01(age / 4f));
            float secousse = Mathf.Sin(age * 13f) * force + Mathf.Sin(age * 5.3f) * force * 0.35f;

            CapsuleCollider cap = p.GetComponent<CapsuleCollider>();
            Vector3 dos = cap == null || cap.direction != 1 ? Vector3.up : Vector3.forward; // axe autour duquel la queue bat
            p.transform.localRotation = baseLocale;
            AccrocherAHamecon(p, Quaternion.AngleAxis(secousse, dos));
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
