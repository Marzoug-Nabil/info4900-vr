using UnityEngine;

// Comportement d'un crustacé (crabe, homard) : il marche au fond de la zone, s'arrête,
// repart, et entre dans un casier proche s'il a faim. Il ne nage pas et ne mord pas à l'hameçon.
// À mettre à la place de PoissonComportement (avec Poisson sur le même objet).
[RequireComponent(typeof(Poisson))]
public class CrustaceComportement : MonoBehaviour
{
    [Header("Marche")]
    [Tooltip("Pause entre deux promenades, en secondes (min, max)")]
    [SerializeField] Vector2 pause = new Vector2(1f, 4f);
    [Tooltip("Hauteur au-dessus du fond (m)")]
    [SerializeField] float hauteurAuSol = 0.02f;
    [Tooltip("Degrés par seconde")]
    [SerializeField] float vitesseRotation = 120f;
    [Tooltip("Coché = marche de côté, comme un vrai crabe")]
    [SerializeField] bool marcheDeCote = false;

    [Header("Fond")]
    [Tooltip("Coché = marche sur le vrai sol (relief, rochers) sous lui. Décoché = sur la grille de la zone (moins précis : il peut s'enfoncer dans le sol)")]
    [SerializeField] bool collerAuVraiSol = true; // nouveau nom : l'ancien réglage « suivreLeSol » (décoché partout) est ignoré
    [SerializeField] LayerMask calquesSol = ~0;

    [Header("Casier")]
    [Tooltip("Distance à laquelle il sent l'appât d'un casier (m)")]
    [SerializeField] float rayonCasier = 4f;

    [Header("Pas sans animation (modèles sans Animator)")]
    [Tooltip("Le modèle 3D (enfant). Il se dandine en marchant s'il n'y a pas d'animation.")]
    [SerializeField] Transform modele;
    [Tooltip("Hauteur du petit saut à chaque pas (m)")]
    [SerializeField] float hauteurPas = 0.01f;
    [Tooltip("Balancement gauche-droite (degrés)")]
    [SerializeField] float anglePas = 6f;
    [Tooltip("Pas par seconde")]
    [SerializeField] float frequencePas = 4f;

    [Header("Animation (états de l'Animator)")]
    [SerializeField] Animator animateur;
    [SerializeField] string etatMarche = "Marche";
    [SerializeField] string etatRepos = "Repos";

    ZoneNage zone;
    Poisson poisson;
    Vector3 cible;
    float vitesse;
    float minuteurPause;
    float prochaineRecherche;
    Casier casierVise;
    bool enMarche;
    Vector3 positionModele;
    Quaternion rotationModele;
    float phasePas;

    public bool VersUnCasier => casierVise != null;

    void Awake()
    {
        poisson = GetComponent<Poisson>();
        if (animateur == null) animateur = GetComponentInChildren<Animator>();
        if (modele != null)
        {
            positionModele = modele.localPosition;
            rotationModele = modele.localRotation;
        }
    }

    // Appelé par Poisson.Initialiser à chaque apparition.
    public void Initialiser(ZoneNage nouvelleZone)
    {
        zone = nouvelleZone;
        casierVise = null;
        minuteurPause = Random.Range(0f, pause.y);
        if (zone == null) return;

        transform.rotation = Quaternion.identity; // mesure le modèle bien à plat (il a pu rester penché d'une vie précédente)
        MesurerBasDuModele();
        Vector3 p = transform.position;
        p.y = Fond(p, true, 1f);
        transform.position = p;
        Vector3 cap = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(cap, normalSol), normalSol);
        NouvelleCible();
        Animer(false);
    }

    void Update()
    {
        if (zone == null) return;
        float dt = Time.deltaTime;

        ChercherCasier();
        if (casierVise != null)
        {
            if (!casierVise.Accepte) casierVise = null;
            else { cible = casierVise.Entree; minuteurPause = 0f; }
        }

        if (minuteurPause > 0f)
        {
            minuteurPause -= dt;
            Animer(false);
            return;
        }

        Vector3 pos = transform.position;
        Vector3 vers = cible - pos;
        vers.y = 0f;

        if (vers.magnitude < 0.08f)
        {
            if (casierVise != null)
            {
                Casier c = casierVise;
                casierVise = null;
                if (c.Capturer(poisson)) return; // il est dans le casier
            }
            minuteurPause = Random.Range(pause.x, pause.y);
            NouvelleCible();
            Animer(false);
            return;
        }

        Vector3 dir = vers.normalized;

        // Un crabe regarde sur le côté de sa marche ; un homard regarde devant.
        Vector3 regard = marcheDeCote ? Vector3.Cross(Vector3.up, dir) : dir;
        // Le corps suit la pente du sol (sinon un côté rentre dans la pente).
        Quaternion voulu = Quaternion.LookRotation(Vector3.ProjectOnPlane(regard, normalSol), normalSol);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, voulu, vitesseRotation * dt);

        // Avance seulement quand il est à peu près tourné dans la bonne direction.
        float alignement = Vector3.Dot(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, regard);
        if (alignement > 0.7f)
        {
            pos += dir * (vitesse * dt);
            pos = zone.LimiterXZ(pos);
            pos.y = Fond(pos, false, 0.25f);
            transform.position = pos;
        }
        Animer(true);
    }

    void ChercherCasier()
    {
        if (casierVise != null || Time.time < prochaineRecherche) return;
        prochaineRecherche = Time.time + 1f;

        EspecePoisson e = poisson.Espece;
        float appetit = e != null ? e.appetit : 0.5f;
        Casier c = Casier.ChercherProche(transform.position, rayonCasier);
        if (c != null && Random.value < appetit) casierVise = c;
    }

    void NouvelleCible()
    {
        Vector3 p = zone.PointAleatoire(Vector2.zero);
        p.y = Fond(p, true);
        cible = p;

        EspecePoisson e = poisson.Espece;
        vitesse = e != null ? Random.Range(e.vitesseMin, e.vitesseMax) : 0.15f;
    }

    // Distance entre le point de pivot et le bas du modèle : un modèle dont le pivot est au milieu
    // ne doit pas avoir la moitié du corps dans le sol.
    float basDuModele;
    Vector3 normalSol = Vector3.up; // pente du sol sous le crabe (max 35°)

    void MesurerBasDuModele()
    {
        basDuModele = 0f;
        bool trouve = false;
        Bounds b = default;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
        }
        if (trouve) basDuModele = Mathf.Max(0f, transform.position.y - b.min.y);
    }

    // Hauteur du sol sous ce point (+ le bas du modèle + hauteurAuSol).
    // depuisLaSurface : on cherche depuis la surface (apparition, nouvelle destination) ; sinon depuis
    // un peu au-dessus du crabe, pour qu'il reste sur le sol où il marche (pas sur le haut d'une arche).
    float Fond(Vector3 p, bool depuisLaSurface, float suivrePente = 0f)
    {
        float bas = zone.FondA(p); // grille de la zone : approximative entre deux mesures
        if (collerAuVraiSol)
        {
            float departY = depuisLaSurface ? zone.SurfaceY : Mathf.Min(zone.SurfaceY, transform.position.y - basDuModele + 1.5f);
            var depart = new Vector3(p.x, departY, p.z);
            float distance = Mathf.Max(2f, departY - bas + 25f);
            // Premier sol réellement touché en descendant (on passe à travers les poissons et les objets mobiles).
            // Un seul contact à la fois : avec des milliers de rochers, une liste de contacts peut oublier le plus proche.
            float sol = float.NaN;
            Vector3 normale = Vector3.up;
            Vector3 origine = depart;
            float reste = distance;
            for (int essai = 0; essai < 8 && reste > 0f; essai++)
            {
                if (!Physics.Raycast(origine, Vector3.down, out RaycastHit hit, reste, calquesSol, QueryTriggerInteraction.Ignore)) break;
                Collider c = hit.collider;
                if (c.transform.IsChildOf(transform) || c.attachedRigidbody != null || c.GetComponentInParent<Poisson>() != null)
                {
                    reste -= hit.distance + 0.01f;
                    origine = hit.point + Vector3.down * 0.01f;
                    continue;
                }
                sol = hit.point.y;
                normale = hit.normal;
                break;
            }
            if (!float.IsNaN(sol)) bas = sol;
            if (suivrePente > 0f)
            {
                if (Vector3.Angle(Vector3.up, normale) > 35f) normale = Vector3.RotateTowards(Vector3.up, normale, 35f * Mathf.Deg2Rad, 0f);
                normalSol = Vector3.Slerp(normalSol, normale, suivrePente).normalized; // en marchant : doucement, pas de secousses
            }
        }
        return bas + basDuModele + hauteurAuSol;
    }

    void Animer(bool marche)
    {
        Dandiner(marche);
        if (animateur == null || animateur.runtimeAnimatorController == null || marche == enMarche) return;
        enMarche = marche;
        string etat = marche ? etatMarche : etatRepos;
        if (animateur.HasState(0, Animator.StringToHash(etat))) animateur.CrossFade(etat, 0.2f);
    }

    // Petit pas procédural (pour les modèles sans animation).
    void Dandiner(bool marche)
    {
        if (modele == null || (animateur != null && animateur.runtimeAnimatorController != null)) return;
        if (!marche)
        {
            modele.localPosition = Vector3.Lerp(modele.localPosition, positionModele, Time.deltaTime * 8f);
            modele.localRotation = Quaternion.Slerp(modele.localRotation, rotationModele, Time.deltaTime * 8f);
            return;
        }
        phasePas += Time.deltaTime * frequencePas * Mathf.PI * 2f;
        float echelle = Mathf.Max(0.0001f, transform.lossyScale.y);
        float saut = Mathf.Abs(Mathf.Sin(phasePas)) * hauteurPas / echelle;
        modele.localPosition = positionModele + Vector3.up * saut;
        modele.localRotation = rotationModele * Quaternion.Euler(0f, 0f, Mathf.Sin(phasePas) * anglePas);
    }

    void OnEnable() => enMarche = !enMarche; // force la mise à jour de l'animation au prochain Animer()

    void OnDisable()
    {
        casierVise = null;
    }
}
