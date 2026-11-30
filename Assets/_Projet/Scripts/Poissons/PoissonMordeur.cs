using UnityEngine;

// Pêche à la canne, côté poisson :
// repère un appât -> s'approche -> grignote -> mord -> (ferré) combat -> épuisé -> ramené.
// Pendant ce temps, PoissonComportement est désactivé : c'est ce script qui déplace le poisson.
[RequireComponent(typeof(Poisson))]
public class PoissonMordeur : MonoBehaviour
{
    public enum Etat { Libre, Approche, Grignote, Mord, Accroche, Epuise }

    [Header("Détection")]
    [SerializeField] float rayonDetection = 5f;
    [SerializeField] float intervalleRecherche = 0.5f;
    [Tooltip("Temps (s) pendant lequel un poisson effrayé ignore les appâts")]
    [SerializeField] float pauseApresFuite = 10f;

    [Header("Approche et touches")]
    [SerializeField] float vitesseApproche = 0.7f;
    [SerializeField] float vitesseRotation = 180f;
    [Tooltip("Distance entre la bouche et l'appât")]
    [SerializeField] float distanceAppat = 0.2f;
    [Tooltip("Nombre de touches avant la morsure (min, max)")]
    [SerializeField] Vector2Int nombreTouches = new Vector2Int(1, 4);
    [Tooltip("Temps entre deux touches (min, max)")]
    [SerializeField] Vector2 intervalleTouches = new Vector2(0.8f, 1.8f);

    [Header("Combat")]
    [Tooltip("Le poisson change de direction toutes les X secondes (min, max)")]
    [SerializeField] Vector2 changementDirection = new Vector2(1f, 2.5f);
    [Tooltip("Le moulinet fatigue le poisson X fois plus vite")]
    [SerializeField] float fatigueParMoulinet = 2f;

    public Etat EtatActuel { get; private set; } = Etat.Libre;
    public Appat AppatCible { get; private set; }
    public float Force01 { get; private set; }
    public Vector3 DirectionTraction { get; private set; }
    public float Endurance01 => enduranceMax > 0f ? endurance / enduranceMax : 0f;

    Poisson poisson;
    PoissonComportement comportement;
    float minuteurRecherche;
    float pauseJusqua;
    int touchesRestantes;
    float minuteur;
    float elan;          // petit coup de tête vers l'appât (1 = touche, 0 = repos)
    float angleOrbite;
    float endurance;
    float enduranceMax;
    Vector3 directionVoulue;

    void Awake()
    {
        poisson = GetComponent<Poisson>();
        comportement = GetComponent<PoissonComportement>();
    }

    // Les gros poissons (requins, thons, baleines...) ne mordent pas à l'hameçon : trop lourds pour la canne.
    public static float PoidsMaxHamecon = 20f;     // kg
    public static float LongueurMaxHamecon = 1.5f; // m (longueur visible du modèle)
    bool tropGros, tailleMesuree;
    public bool TropGrosPourHamecon { get { MesurerTaille(); return tropGros; } }

    // Appelé par Poisson.Initialiser à chaque apparition.
    public void Reinitialiser()
    {
        tailleMesuree = false; // mesurée à la première recherche d'appât (hitbox à jour)
        Liberer();
        EtatActuel = Etat.Libre;
        Force01 = 0f;
        pauseJusqua = 0f;
        minuteurRecherche = Random.value * intervalleRecherche;
    }

    void Update()
    {
        // Attrapé autrement (flèche, main) : on lâche l'appât.
        if (poisson.EtatActuel != Poisson.Etat.Nage)
        {
            if (AppatCible != null) Liberer();
            EtatActuel = Etat.Libre;
            return;
        }

        // L'appât a disparu ou est sorti de l'eau avant la morsure.
        if (EtatActuel != Etat.Libre && (AppatCible == null || !AppatCible.isActiveAndEnabled ||
            (!AppatCible.EstDansLEau && EtatActuel < Etat.Accroche)))
        {
            Fuir(false);
            return;
        }

        float dt = Time.deltaTime;
        switch (EtatActuel)
        {
            case Etat.Libre: ChercherAppat(dt); break;
            case Etat.Approche: Approcher(dt); break;
            case Etat.Grignote: Grignoter(dt); break;
            case Etat.Mord: AttendreFerrage(dt); break;
            case Etat.Accroche: Combattre(dt); break;
            case Etat.Epuise: SeLaisserTirer(dt); break;
        }
    }

    // ---------- 1. Repérer un appât ----------

    void ChercherAppat(float dt)
    {
        minuteurRecherche -= dt;
        if (minuteurRecherche > 0f || Time.time < pauseJusqua) return;
        minuteurRecherche = intervalleRecherche;

        if (comportement != null && (!comportement.enabled || comportement.EnSaut)) return;
        EspecePoisson e = poisson.Espece;
        if (e == null || e.appetit <= 0f || !e.attrapable || TropGrosPourHamecon) return; // décor et gros poissons : pas de morsure

        Appat meilleur = null;
        float meilleureDist = rayonDetection * rayonDetection;
        foreach (Appat a in Appat.Actifs)
        {
            if (a == null || !a.PeutAccueillir || !a.EstDansLEau) continue;
            if (a.Zone != null && !DansZoneXZ(a.Zone, a.transform.position)) continue;
            float d = (a.transform.position - transform.position).sqrMagnitude;
            if (d < meilleureDist) { meilleureDist = d; meilleur = a; }
        }

        // Le poisson n'a pas toujours faim.
        if (meilleur == null || Random.value > e.appetit * intervalleRecherche) return;
        if (!meilleur.Reserver(this)) return;

        AppatCible = meilleur;
        if (comportement != null) comportement.enabled = false;
        EtatActuel = Etat.Approche;
    }

    void MesurerTaille()
    {
        if (tailleMesuree || poisson == null) return;
        tailleMesuree = true;
        tropGros = poisson.Poids > PoidsMaxHamecon || LongueurHitbox() > LongueurMaxHamecon;
    }

    // Longueur de la hitbox solide du poisson (pas les zones de détection), à son échelle actuelle.
    public float LongueurHitbox()
    {
        float longueur = 0f;
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            Vector3 e = c.transform.lossyScale;
            float m = Mathf.Max(Mathf.Abs(e.x), Mathf.Max(Mathf.Abs(e.y), Mathf.Abs(e.z)));
            float l = c switch
            {
                CapsuleCollider k => Mathf.Max(k.height, 2f * k.radius) * m,
                BoxCollider b => Mathf.Max(Mathf.Abs(b.size.x * e.x), Mathf.Max(Mathf.Abs(b.size.y * e.y), Mathf.Abs(b.size.z * e.z))),
                SphereCollider sp => 2f * sp.radius * m,
                _ => c.bounds.size.magnitude * 0.7f
            };
            longueur = Mathf.Max(longueur, l);
        }
        return longueur;
    }

    static bool DansZoneXZ(ZoneNage zone, Vector3 p)
    {
        Bounds b = zone.Boite;
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    // ---------- 2. Course vers l'appât ----------

    void Approcher(float dt)
    {
        // Les espèces rapides gagnent plus souvent la course.
        EspecePoisson e = poisson.Espece;
        float vitesse = vitesseApproche * (e != null ? e.vitesseMax : 1f);

        Vector3 cible = PointPresAppat(0.6f);
        NagerVers(cible, vitesse, dt);

        if ((cible - transform.position).sqrMagnitude < 0.15f * 0.15f)
        {
            // Premier arrivé ? Sinon, un autre a déjà gagné : on repart.
            if (!AppatCible.Gagner(this)) { Fuir(false); return; }

            touchesRestantes = Random.Range(nombreTouches.x, nombreTouches.y + 1);
            minuteur = Random.Range(intervalleTouches.x, intervalleTouches.y);
            angleOrbite = Random.Range(0f, 360f);
            EtatActuel = Etat.Grignote;
        }
    }

    // ---------- 3. Grignoter (le bouchon bouge) ----------

    void Grignoter(float dt)
    {
        angleOrbite += 25f * dt; // tourne doucement autour de l'appât
        elan = Mathf.MoveTowards(elan, 0f, dt * 3f);
        float distance = distanceAppat + 0.4f * (1f - elan);
        PlacerPresAppat(distance, dt);

        minuteur -= dt;
        if (minuteur > 0f) return;

        if (touchesRestantes > 0)
        {
            touchesRestantes--;
            elan = 1f;
            AppatCible.SignalerTouche();
            minuteur = Random.Range(intervalleTouches.x, intervalleTouches.y);
        }
        else
        {
            elan = 1f;
            EtatActuel = Etat.Mord;
            minuteur = AppatCible.FenetreFerrage;
            AppatCible.SignalerMorsure();
        }
    }

    // ---------- 4. Morsure : le joueur doit ferrer ----------

    void AttendreFerrage(float dt)
    {
        PlacerPresAppat(distanceAppat, dt);
        minuteur -= dt;
        if (minuteur <= 0f)
        {
            AppatCible.SignalerRate(); // trop tard
            Fuir(true);
        }
    }

    // Appelé par Appat.Ferrer() pendant la morsure.
    public void Accrocher()
    {
        if (EtatActuel != Etat.Mord) return;

        EspecePoisson e = poisson.Espece;
        float poidsRelatif = e != null ? Mathf.InverseLerp(e.poidsMin, e.poidsMax, poisson.Poids) : 0.5f;
        enduranceMax = (e != null ? e.enduranceCombat : 6f) * Mathf.Lerp(0.7f, 1.4f, poidsRelatif);
        endurance = enduranceMax;
        ChoisirDirection();
        DirectionTraction = directionVoulue;
        EtatActuel = Etat.Accroche;
    }

    // ---------- 5. Combat ----------

    void Combattre(float dt)
    {
        EspecePoisson e = poisson.Espece;

        minuteur -= dt;
        if (minuteur <= 0f) ChoisirDirection();
        DirectionTraction = Vector3.Slerp(DirectionTraction, directionVoulue, dt * 2f).normalized;

        // La force varie un peu (secousses), et baisse quand le poisson se fatigue.
        float secousse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
        float fatigue = Mathf.Lerp(0.4f, 1f, Endurance01);
        Force01 = (e != null ? e.forceCombat : 0.6f) * secousse * fatigue;

        endurance -= dt * (1f + AppatCible.VitesseMoulinet * fatigueParMoulinet);
        if (endurance <= 0f)
        {
            endurance = 0f;
            Force01 = 0f;
            EtatActuel = Etat.Epuise;
            AppatCible.SignalerEpuise();
        }

        SuivreAppat(DirectionTraction, 0.25f, dt);
    }

    void ChoisirDirection()
    {
        // Tire surtout à l'opposé du joueur, un peu vers le fond.
        Vector3 loin = Vector3.forward;
        Camera cam = Camera.main;
        if (cam != null)
        {
            loin = AppatCible.transform.position - cam.transform.position;
            loin.y = 0f;
            if (loin.sqrMagnitude < 0.01f) loin = Vector3.forward;
        }
        Vector2 hasard = Random.insideUnitCircle.normalized;
        Vector3 cote = new Vector3(hasard.x, 0f, hasard.y);
        directionVoulue = (Vector3.Slerp(loin.normalized, cote, Random.Range(0.2f, 0.7f)) + Vector3.down * 0.3f).normalized;
        minuteur = Random.Range(changementDirection.x, changementDirection.y);
    }

    // ---------- 6. Épuisé : il se laisse tirer ----------

    void SeLaisserTirer(float dt)
    {
        Vector3 bas = Vector3.down;
        SuivreAppat(bas, 0.2f, dt);
    }

    // Appelé par l'appât quand on sort le poisson épuisé de l'eau.
    public void EtreRamene(Transform porteur)
    {
        Appat appat = AppatCible;
        Liberer();
        EtatActuel = Etat.Libre;
        if (poisson.Attraper(porteur) && appat != null) appat.SignalerRamene();
    }

    // ---------- Fuite / libération ----------

    // Le poisson repart nager. 'effraye' = il ignore les appâts pendant un moment.
    public void Fuir(bool effraye)
    {
        Liberer();
        EtatActuel = Etat.Libre;
        Force01 = 0f;
        if (effraye) pauseJusqua = Time.time + pauseApresFuite;
        if (comportement != null && poisson.EtatActuel == Poisson.Etat.Nage) comportement.enabled = true;
    }

    void Liberer()
    {
        if (AppatCible != null) AppatCible.Liberer(this);
        AppatCible = null;
    }

    void OnDisable()
    {
        if (AppatCible != null) Liberer();
        EtatActuel = Etat.Libre;
        Force01 = 0f;
    }

    // ---------- Déplacements ----------

    Vector3 PointPresAppat(float distance)
    {
        Vector3 a = AppatCible.transform.position;
        Vector3 depuis = transform.position - a;
        depuis.y = 0f;
        if (depuis.sqrMagnitude < 0.0001f) depuis = Vector3.back;
        Vector3 p = a + depuis.normalized * distance;
        p.y = Mathf.Min(a.y, AppatCible.SurfaceY - 0.1f);
        return p;
    }

    void PlacerPresAppat(float distance, float dt)
    {
        Vector3 a = AppatCible.transform.position;
        Vector3 cote = Quaternion.Euler(0f, angleOrbite, 0f) * Vector3.forward;
        Vector3 cible = a + cote * distance;
        cible.y = Mathf.Min(a.y, AppatCible.SurfaceY - 0.1f);
        transform.position = Vector3.Lerp(transform.position, cible, dt * 4f);
        Regarder(a - transform.position, dt);
    }

    void SuivreAppat(Vector3 direction, float distance, float dt)
    {
        Vector3 a = AppatCible.transform.position;
        Vector3 cible = a + direction * distance;
        if (AppatCible.EstDansLEau) cible.y = Mathf.Min(cible.y, AppatCible.SurfaceY - 0.1f);
        transform.position = Vector3.Lerp(transform.position, cible, dt * 10f);
        Regarder(direction, dt);
    }

    void NagerVers(Vector3 cible, float vitesse, float dt)
    {
        Regarder(cible - transform.position, dt);
        transform.position = Vector3.MoveTowards(transform.position, cible, vitesse * dt);
    }

    void Regarder(Vector3 direction, float dt)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        Quaternion regard = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, regard, vitesseRotation * dt);
    }
}
