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
    [Tooltip("Coché = suit le vrai sol (collider) sous lui ; sinon, le bas de la zone")]
    [SerializeField] bool suivreLeSol = false;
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

        Vector3 p = transform.position;
        p.y = Fond(p);
        transform.position = p;
        transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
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
        Quaternion voulu = Quaternion.LookRotation(regard, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, voulu, vitesseRotation * dt);

        // Avance seulement quand il est à peu près tourné dans la bonne direction.
        float alignement = Vector3.Dot(transform.forward, regard);
        if (alignement > 0.7f)
        {
            pos += dir * (vitesse * dt);
            pos = zone.LimiterXZ(pos);
            pos.y = Fond(pos);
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
        p.y = Fond(p);
        cible = p;

        EspecePoisson e = poisson.Espece;
        vitesse = e != null ? Random.Range(e.vitesseMin, e.vitesseMax) : 0.15f;
    }

    float Fond(Vector3 p)
    {
        float bas = zone.FondA(p); // fond mesuré par la zone (grille : approché au pied des falaises)
        if (suivreLeSol)
        {
            // Le vrai sol sous le crabe a la priorité : on cherche un peu plus bas que la grille (pied d'une falaise).
            Vector3 depart = new Vector3(p.x, zone.SurfaceY, p.z);
            float distance = zone.SurfaceY - bas + 25f;
            float sol = float.NegativeInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(depart, Vector3.down, distance, calquesSol, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<Poisson>() == null)
                    sol = Mathf.Max(sol, hit.point.y);
            if (!float.IsNegativeInfinity(sol)) bas = sol;
        }
        return bas + hauteurAuSol;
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
