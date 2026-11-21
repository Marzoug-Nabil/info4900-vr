using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Canne à pêche.
/// - Grip sur le manche : prendre la canne.
/// - Lancer : ramener la canne vers l'arrière puis la fouetter vers l'avant. La ligne part toute seule
///   juste après le moment le plus rapide du mouvement vers l'avant (pas de bouton).
/// - Autre main : grip sur la manivelle du moulinet et faire des cercles pour ramener la ligne.
/// La tige plie (ressort) et le flotteur se balance comme un pendule.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class CanneAPeche : MonoBehaviour
{
    [Header("Références")]
    public Transform baseTige;          // haut du manche
    public Transform bout;              // bout de la canne sans flexion
    public Rigidbody flotteur;
    public LineRenderer ligne;          // espace local
    public LineRenderer tige;           // espace local
    public XRSimpleInteractable zoneManivelle;
    public Transform axeManivelle;      // tourne autour de son axe X local
    [Tooltip("Centre de la poignée de la manivelle (enfant de axeManivelle).")]
    public Transform poigneeManivelle;
    [Tooltip("Repère des mains sur la manivelle : suit la poignée sans tourner avec elle (voir PoseMain).")]
    public Transform repereMainsManivelle;
    [Tooltip("Optionnel : anneaux de ligne (enfants directs de la canne) qui suivent la flexion de la tige.")]
    public Transform[] anneaux;

    [Header("Flexion de la tige")]
    public float raideur = 150f;
    public float amortissement = 6f;
    public float flexionMax = 0.5f;

    [Header("Lancer")]
    [Tooltip("Multiplie la vitesse du flotteur au moment où la ligne part.")]
    public float multiplicateurLancer = 1.6f;
    [Tooltip("Vitesse du bout vers l'arrière (m/s) pour armer le lancer.")]
    public float vitesseArmer = 2f;
    [Tooltip("Vitesse du bout vers l'avant (m/s) pour lancer.")]
    public float vitesseLancer = 3f;
    [Tooltip("Temps maximal (s) entre l'élan arrière et le mouvement vers l'avant.")]
    public float delaiLancer = 1.2f;
    public float longueurRepos = 0.5f;
    public float longueurMax = 20f;

    [Header("Moulinet")]
    public float metresParTour = 0.8f;

    enum Etat { Repos, Lance, Recuperation }
    Etat etat = Etat.Repos;
    float longueur;

    XRGrabInteractable grab;
    NaughtyWaterBuoyancy.WaterVolume eau; // eau d'Issa (optionnelle) : la ligne tendue traîne le flotteur sur l'eau
    float tempsArme = -10f, picAvant;
    Vector3 boutFlex, vitesseFlex, boutFlexPrecedent, vitesseBoutFlex;

    IXRSelectInteractor mainManivelle;
    float angleManivelle, angleMainPrecedent, degresDepuisVibration;

    // Anneaux : position sur la courbe (t), décalage et rotation au repos par rapport à la tige.
    float[] tAnneaux;
    Vector3[] decalageAnneaux;
    Quaternion[] rotationAnneaux;

    const int PointsLigne = 20;
    const int PointsTige = 12;
    const float ControleTige = 0.6f; // la base de la tige reste droite jusqu'à 60 %

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.selectEntered.AddListener(CannePrise);
        grab.selectExited.AddListener(CanneLachee);

        zoneManivelle.selectEntered.AddListener(ManivellePrise);
        zoneManivelle.selectExited.AddListener(ManivelleLachee);
        zoneManivelle.enabled = false; // la manivelle marche seulement quand la canne est tenue

        // Le flotteur vit indépendamment de la canne pendant le jeu.
        flotteur.transform.SetParent(null, true);
        var colliderFlotteur = flotteur.GetComponent<Collider>();
        foreach (var c in GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(c, colliderFlotteur);

        eau = FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        ligne.useWorldSpace = false;
        ligne.positionCount = PointsLigne;
        tige.useWorldSpace = false;
        tige.positionCount = PointsTige;

        boutFlex = boutFlexPrecedent = bout.position;
        longueur = longueurRepos;
        flotteur.isKinematic = false;
        flotteur.position = bout.position + Vector3.down * longueurRepos;

        PreparerAnneaux();
    }

    /// Calcule où chaque anneau se trouve sur la courbe de la tige (au repos, la tige est droite).
    void PreparerAnneaux()
    {
        if (anneaux == null || anneaux.Length == 0) return;
        int n = anneaux.Length;
        tAnneaux = new float[n];
        decalageAnneaux = new Vector3[n];
        rotationAnneaux = new Quaternion[n];

        Vector3 a = baseTige.localPosition, b = bout.localPosition;
        Vector3 dir = (b - a).normalized;
        float longueurTige = Vector3.Distance(a, b);
        Quaternion repereTige = Quaternion.LookRotation(dir, Vector3.up);
        float k = 2f * ControleTige - 1f;

        for (int i = 0; i < n; i++)
        {
            Vector3 p = anneaux[i].localPosition;
            float s = Mathf.Clamp01(Vector3.Dot(p - a, dir) / longueurTige);
            // Au repos : position(t) = 2·c·t − (2c − 1)·t² ; on inverse pour trouver t.
            tAnneaux[i] = Mathf.Abs(k) < 1e-4f ? s
                : (2f * ControleTige - Mathf.Sqrt(4f * ControleTige * ControleTige - 4f * k * s)) / (2f * k);
            decalageAnneaux[i] = Quaternion.Inverse(repereTige) * (p - (a + dir * s * longueurTige));
            rotationAnneaux[i] = Quaternion.Inverse(repereTige) * anneaux[i].localRotation;
        }
    }

    void OnDestroy()
    {
        if (flotteur != null) Destroy(flotteur.gameObject);
    }

    // ---------- Événements XR ----------

    void CannePrise(SelectEnterEventArgs args) => zoneManivelle.enabled = true;

    void CanneLachee(SelectExitEventArgs args)
    {
        zoneManivelle.enabled = false;
        tempsArme = -10f;
    }

    void ManivellePrise(SelectEnterEventArgs args)
    {
        mainManivelle = args.interactorObject;
        angleMainPrecedent = AngleMain();
    }

    void ManivelleLachee(SelectExitEventArgs args) => mainManivelle = null;

    // ---------- Boucle ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Flexion : le bout simulé suit le vrai bout avec un ressort amorti (en petits pas pour rester stable).
        int pas = Mathf.CeilToInt(dt / 0.005f);
        float h = dt / pas;
        Vector3 cible = bout.position;
        for (int i = 0; i < pas; i++)
        {
            Vector3 acceleration = (cible - boutFlex) * raideur - vitesseFlex * amortissement;
            vitesseFlex += acceleration * h;
            boutFlex += vitesseFlex * h;
        }
        Vector3 ecart = boutFlex - cible;
        if (ecart.magnitude > flexionMax) boutFlex = cible + ecart.normalized * flexionMax;

        vitesseBoutFlex = (boutFlex - boutFlexPrecedent) / dt;
        boutFlexPrecedent = boutFlex;

        DetecterLancer();
        TournerManivelle();

        // La main qui tourne suit la poignée, mais garde son orientation (le poignet ne fait pas des tours).
        if (repereMainsManivelle != null && poigneeManivelle != null)
            repereMainsManivelle.position = poigneeManivelle.position;
    }

    // ---------- Lancer par le geste ----------

    /// Élan vers l'arrière, puis fouet vers l'avant : la ligne part juste après le pic de vitesse.
    /// La direction « avant » est celle du regard (à plat), pour ne pas dépendre de l'angle de la canne.
    void DetecterLancer()
    {
        if (!grab.isSelected || etat != Etat.Repos || Camera.main == null)
        {
            picAvant = 0f;
            return;
        }

        Vector3 avant = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
        float v = Vector3.Dot(vitesseBoutFlex, avant);

        if (picAvant > 0f && v < picAvant * 0.8f)
        {
            // Le mouvement vers l'avant ralentit : c'est le moment de lâcher la ligne.
            etat = Etat.Lance;
            flotteur.linearVelocity *= multiplicateurLancer;
            Haptique.Vibrer(grab.firstInteractorSelecting, 0.3f, 0.05f);
            tempsArme = -10f;
            picAvant = 0f;
        }
        else if (v < -vitesseArmer)
        {
            tempsArme = Time.time; // élan arrière
            picAvant = 0f;
        }
        else if (v > vitesseLancer && (picAvant > 0f || Time.time - tempsArme < delaiLancer))
        {
            picAvant = Mathf.Max(picAvant, v); // fouet vers l'avant
        }
    }

    void FixedUpdate()
    {
        // Bobine libre : la ligne sort tant que le flotteur s'éloigne.
        if (etat == Etat.Lance)
        {
            float d = Vector3.Distance(flotteur.position, boutFlex);
            longueur = Mathf.Min(Mathf.Max(longueur, d), longueurMax);
        }
        ContraindreLigne();
    }

    void LateUpdate()
    {
        DessinerTige();
        DessinerLigne();
    }

    // ---------- Moulinet ----------

    void TournerManivelle()
    {
        if (mainManivelle == null) return;

        float angle = AngleMain();
        float delta = Mathf.DeltaAngle(angleMainPrecedent, angle);
        angleMainPrecedent = angle;
        if (Mathf.Abs(delta) > 90f) return; // saut bizarre (main trop proche de l'axe)

        angleManivelle += delta;
        axeManivelle.localRotation = Quaternion.Euler(angleManivelle, 0f, 0f);

        if (etat == Etat.Lance) etat = Etat.Recuperation; // tourner referme la bobine
        if (etat != Etat.Recuperation) return;

        longueur -= Mathf.Abs(delta) / 360f * metresParTour;

        degresDepuisVibration += Mathf.Abs(delta);
        if (degresDepuisVibration >= 90f)
        {
            degresDepuisVibration = 0f;
            Haptique.Vibrer(mainManivelle, 0.15f, 0.03f);
        }

        if (longueur <= longueurRepos)
        {
            longueur = longueurRepos;
            etat = Etat.Repos;
            Haptique.Vibrer(mainManivelle, 0.5f, 0.1f);
        }
    }

    /// Angle de la manette autour de l'axe de la manivelle (axe X de la canne).
    /// On utilise la vraie manette, car la main visuelle est collée à la poignée.
    float AngleMain()
    {
        Vector3 main = ((Component)mainManivelle).transform.position;
        Vector3 v = main - axeManivelle.position;
        return Mathf.Atan2(Vector3.Dot(v, transform.forward), Vector3.Dot(v, transform.up)) * Mathf.Rad2Deg;
    }

    // ---------- Ligne ----------

    /// La ligne agit comme une corde : le flotteur ne peut pas aller plus loin que « longueur ».
    void ContraindreLigne()
    {
        Vector3 versFlotteur = flotteur.position - boutFlex;
        float d = versFlotteur.magnitude;
        if (d <= longueur || d < 0.0001f) return;

        // Flotteur dans l'eau : la ligne tendue le fait glisser sur l'eau vers la canne au lieu de le soulever,
        // tant qu'elle est plus longue que la hauteur du bout. Sinon le bateau qui monte ou un tour de moulinet
        // le sortirait de l'eau, et les poissons qui arrivent s'enfuiraient.
        if (eau != null && flotteur.position.y <= eau.GetWaterLevel(flotteur.position) + 0.02f)
        {
            float h = boutFlex.y - flotteur.position.y;
            Vector3 plat = new Vector3(versFlotteur.x, 0f, versFlotteur.z);
            if (h >= 0f && longueur > h + 0.05f && plat.sqrMagnitude > 1e-6f)
            {
                Vector3 dirPlat = plat.normalized;
                float rayon = Mathf.Sqrt(longueur * longueur - h * h);
                flotteur.position = new Vector3(boutFlex.x, flotteur.position.y, boutFlex.z) + dirPlat * rayon;
                float sortantePlat = Vector3.Dot(flotteur.linearVelocity - vitesseBoutFlex, dirPlat);
                if (sortantePlat > 0f) flotteur.linearVelocity -= dirPlat * sortantePlat;
                return;
            }
        }

        Vector3 dir = versFlotteur / d;
        flotteur.position = boutFlex + dir * longueur;

        // Enlève la vitesse qui éloigne le flotteur du bout (en tenant compte du mouvement du bout).
        float sortante = Vector3.Dot(flotteur.linearVelocity - vitesseBoutFlex, dir);
        if (sortante > 0f) flotteur.linearVelocity -= dir * sortante;
    }

    void DessinerTige()
    {
        Vector3 p0 = baseTige.position;
        Vector3 p1 = p0 + (bout.position - p0) * ControleTige; // la base reste droite
        Vector3 p2 = boutFlex;
        for (int i = 0; i < PointsTige; i++)
        {
            float t = i / (PointsTige - 1f);
            tige.SetPosition(i, transform.InverseTransformPoint(Bezier(p0, p1, p2, t)));
        }

        // Les anneaux suivent la courbe et s'inclinent avec elle.
        if (tAnneaux == null) return;
        for (int i = 0; i < anneaux.Length; i++)
        {
            float t = tAnneaux[i];
            Vector3 tangente = 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
            if (tangente.sqrMagnitude < 1e-8f) tangente = transform.forward;
            Quaternion repere = Quaternion.LookRotation(tangente, transform.up);
            anneaux[i].SetPositionAndRotation(Bezier(p0, p1, p2, t) + repere * decalageAnneaux[i],
                repere * rotationAnneaux[i]);
        }
    }

    void DessinerLigne()
    {
        Vector3 a = boutFlex;
        Vector3 b = flotteur.transform.position;
        float d = Vector3.Distance(a, b);
        float mou = Mathf.Max(0f, longueur - d);
        float creux = Mathf.Min(Mathf.Sqrt(mou * d) * 0.5f, 3f);

        for (int i = 0; i < PointsLigne; i++)
        {
            float t = i / (PointsLigne - 1f);
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (creux * 4f * t * (1f - t));
            ligne.SetPosition(i, transform.InverseTransformPoint(p));
        }
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
