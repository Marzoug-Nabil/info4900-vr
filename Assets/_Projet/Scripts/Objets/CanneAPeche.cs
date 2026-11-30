using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Canne à pêche.
/// - Grip sur le manche : prendre la canne.
/// - Lancer : ramener la canne vers l'arrière puis la fouetter vers l'avant (un coup franc vers l'avant, sans élan
///   arrière, marche aussi). La ligne part toute seule
///   au moment le plus rapide du mouvement vers l'avant (pas de bouton), avec la vitesse du bout de la canne
///   (moyenne des dernières images), comme pour un objet lancé en VR.
/// - Relancer sans tout mouliner : un élan vers l'arrière soulève la ligne de l'eau et ramène le flotteur,
///   puis le fouet vers l'avant relance (comme un vrai « back cast »).
/// - En vol, la ligne qui se déroule freine un peu le flotteur (la trajectoire n'est pas une parabole parfaite).
/// - Autre main : grip sur la manivelle du moulinet et faire des cercles pour ramener la ligne.
/// - Le flotteur qui touche l'eau est freiné (pas de rebond) et la bobine se ferme.
/// - Poisson épuisé : un élan vers l'arrière le sort de l'eau d'un coup (SortirFlotteur, appelé par LiaisonCannePoissons).
/// - La ligne est une vraie corde simulée (Verlet) : elle fait un ventre en vol, transmet les coups de poignet
///   et repose sur l'eau. La tige plie sous la tension de la ligne et du poisson.
/// - Lâchée, la canne tombe avec une tige solide (colliders ajoutés au démarrage) et flotte si elle tombe à l'eau.
/// - Position neutre (début du jeu, ligne ramenée sans poisson) : flotteur remonté au bout de la canne, ligne rentrée.
///   Ramassée avec la ligne hors de l'eau, la canne se remet au neutre : le premier coup vers l'avant lance.
/// - Seule une main compte comme « tenir » : le support du râtelier (socket) ne déclenche ni lancer ni manivelle.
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
    public float amortissement = 10f; // ~0,4 de l'amortissement critique : la tige fouette un peu, sans rebondir
    public float flexionMax = 0.5f;

    [Header("Lancer")]
    [Tooltip("Multiplie la vitesse du bout de la canne au moment où la ligne part.")]
    public float multiplicateurLancer = 1f;
    [Tooltip("Vitesse maximale du flotteur au lancer (m/s). Limite douce : un lancer fort s'en approche sans la dépasser.")]
    public float vitesseLancerMax = 9f;
    [Tooltip("Angle minimal et maximal du lancer au-dessus de l'horizon (degrés).")]
    public Vector2 angleLancer = new Vector2(10f, 40f);
    [Tooltip("Freinage de la ligne qui se déroule pendant le vol (1/s).")]
    public float freinageLigneVol = 0.35f;
    [Tooltip("Vitesse du bout vers l'arrière (m/s) pour armer le lancer.")]
    public float vitesseArmer = 2f;
    [Tooltip("Vitesse du bout vers l'avant (m/s) pour lancer.")]
    public float vitesseLancer = 3f;
    [Tooltip("Temps maximal (s) entre l'élan arrière et le mouvement vers l'avant.")]
    public float delaiLancer = 1.2f;
    [Tooltip("Vitesse du bout vers l'avant (m/s) pour lancer sans élan arrière (coup franc vers l'avant).")]
    public float vitesseLancerDirect = 4.5f;
    public float longueurRepos = 0.5f;
    [Tooltip("Position neutre (début du jeu, ligne ramenée sans poisson) : le flotteur est remonté au bout de la canne\n" +
             "(ligne rentrée au maximum) et ne pend pas : il ne traîne pas par terre ni sous le bateau. Il devient libre au lancer.")]
    public float longueurRentree = 0.04f;
    [Tooltip("Vitesse à laquelle la ligne remonte toute seule jusqu'à la position neutre (m/s).")]
    public float vitesseRentree = 2f;
    public float longueurMax = 12f;

    [Header("Eau")]
    [Tooltip("Part de la vitesse gardée quand le flotteur touche l'eau (0 = s'arrête net).")]
    [Range(0f, 1f)] public float freinAmerrissage = 0.2f;
    [Tooltip("Mou ajouté à la ligne quand le flotteur se pose sur l'eau (m).")]
    public float mouApresAmerrissage = 0.3f;

    [Header("Sortir un poisson")]
    [Tooltip("Durée maximale (s) du vol du flotteur quand on sort un poisson d'un élan.")]
    public float dureeSortie = 0.7f;

    // Réglés chaque image par LiaisonCannePoissons.
    /// Un poisson s'occupe de l'appât ou pend à l'hameçon : pas de relance.
    [HideInInspector] public bool ligneOccupee;
    /// Poisson accroché et pas encore épuisé : il reste dans l'eau et tire du fil au lieu d'être soulevé.
    [HideInInspector] public bool retenirDansLEau;
    /// 0 à 1 : force du poisson sur la ligne (combat, poisson qui pend) : la tige plie vers lui.
    [HideInInspector] public float tensionPoisson;

    [Header("Moulinet")]
    public float metresParTour = 0.8f;

    [Header("Ligne (corde simulée)")]
    [Tooltip("Mou ajouté pendant le vol (fraction de la distance) : la ligne fait un ventre derrière le flotteur.")]
    public float mouEnVol = 0.08f;
    [Tooltip("Freinage de l'air sur la ligne (1/s).")]
    public float freinAirLigne = 1.5f;
    [Tooltip("Freinage de la ligne posée sur l'eau (1/s).")]
    public float freinEauLigne = 8f;

    [Header("Canne lâchée")]
    [Tooltip("Rayon des colliders de la tige quand la canne est lâchée (m).")]
    public float rayonTige = 0.012f;
    [Tooltip("Flottaison de la canne dans l'eau (1 = juste assez pour flotter).")]
    public float flottaisonCanne = 1.4f;

    enum Etat { Repos, Lance, Recuperation, Sortie }
    Etat etat = Etat.Repos;
    float longueur;

    XRGrabInteractable grab;
    NaughtyWaterBuoyancy.WaterVolume eau; // eau d'Issa (optionnelle) : la ligne tendue traîne le flotteur sur l'eau
    float tempsArme = -10f, picAvant;
    Vector3 vitessePic;
    float finSortie, bloqueLancerJusqua;
    float immobileDepuis = -1f; // flotteur lancé mais arrêté hors de l'eau (pont, coque)
    bool flotteurDansEau, relanceEnCours;
    bool ligneRentree = true; // position neutre : flotteur collé sous le bout de la canne (cinématique)
    bool tenueMain;           // tenue par une main (pas seulement posée dans le support du râtelier)
    Collider colliderFlotteur; // reste actif : désactiver un collider annulerait ses Physics.IgnoreCollision

    // Historique du vrai bout de la canne (sans flexion) pour estimer sa vitesse.
    const int TailleHistorique = 6;
    const float SautMax = 1f; // m en une image (≈ 70 m/s à 72 Hz)
    readonly Vector3[] histPos = new Vector3[TailleHistorique];
    readonly float[] histTemps = new float[TailleHistorique];
    int histIndex, histCompte;
    Vector3 vitesseBout;
    Transform rig; // XR Origin : la vitesse du bout est mesurée par rapport au joueur (marche, rotation, bateau ignorés)
    Vector3 boutFlex, vitesseFlex, boutFlexPrecedent, vitesseBoutFlex;

    IXRSelectInteractor mainManivelle;
    float angleManivelle, angleMainPrecedent, degresDepuisVibration;
    float degresPendantLancer; // tours de manivelle pendant le vol : un vrai tour referme la bobine, pas un tremblement
    const float DegresFermeture = 60f;

    /// Filtre de la manivelle : refuse les supports (XRSocketInteractor), accepte les mains.
    sealed class FiltreSansSupport : UnityEngine.XR.Interaction.Toolkit.Filtering.IXRSelectFilter,
                                     UnityEngine.XR.Interaction.Toolkit.Filtering.IXRHoverFilter
    {
        public bool canProcess => true;
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => !(interactor is XRSocketInteractor);
        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => !(interactor is XRSocketInteractor);
    }
    static readonly FiltreSansSupport SansSupport = new FiltreSansSupport();

    // Anneaux : position sur la courbe (t), décalage et rotation au repos par rapport à la tige.
    float[] tAnneaux;
    Vector3[] decalageAnneaux;
    Quaternion[] rotationAnneaux;

    const int PointsLigne = 24;

    // Corde simulée : noeuds en espace monde (0 = bout de la canne, dernier = flotteur).
    readonly Vector3[] noeuds = new Vector3[PointsLigne];
    readonly Vector3[] vitessesNoeuds = new Vector3[PointsLigne];
    readonly Vector3[] anciensNoeuds = new Vector3[PointsLigne];
    Vector3 boutLignePrecedent, flotteurLignePrecedent;
    bool ligneInitialisee;
    float tensionLigne;   // 0 à 1 : la ligne tendue tire sur le bout (calculée par ContraindreLigne)
    Vector3 hameconLocal; // point de l'hameçon dans le repère du flotteur

    Rigidbody corps;
    Collider[] collidersTige;
    const int PointsTige = 12;
    const float ControleTige = 0.6f; // la base de la tige reste droite jusqu'à 60 %

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.selectEntered.AddListener(CannePrise);
        grab.selectExited.AddListener(CanneLachee);

        // Seule une main tourne la manivelle : sans ce filtre, le support vide du râtelier (socket) attrapait
        // la manivelle quand on prenait la canne ; elle « tournait » avec la canne et coupait chaque lancer.
        zoneManivelle.selectFilters.Add(SansSupport);
        zoneManivelle.hoverFilters.Add(SansSupport);
        zoneManivelle.selectEntered.AddListener(ManivellePrise);
        zoneManivelle.selectExited.AddListener(ManivelleLachee);
        zoneManivelle.enabled = false; // la manivelle marche seulement quand la canne est tenue

        // Le flotteur vit indépendamment de la canne pendant le jeu.
        flotteur.transform.SetParent(null, true);
        // La canne peut être rangée penchée (râtelier) : le flotteur se redresse, l'hameçon vers le bas.
        flotteur.transform.rotation = Quaternion.identity;
        colliderFlotteur = flotteur.GetComponent<Collider>();
        foreach (var c in GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(c, colliderFlotteur);

        eau = FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        var origine = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origine != null) rig = origine.transform;
        ligne.useWorldSpace = false;
        ligne.positionCount = PointsLigne;
        tige.useWorldSpace = false;
        tige.positionCount = PointsTige;

        boutFlex = boutFlexPrecedent = bout.position;
        // Ligne rentrée au maximum : le flotteur suit le bout de la canne jusqu'au premier lancer.
        longueur = longueurRentree;
        flotteur.isKinematic = true;
        flotteur.interpolation = RigidbodyInterpolation.None; // placé à la main chaque image
        flotteur.position = PointRentre();

        PreparerAnneaux();
        PreparerHamecon();
        PreparerPhysiqueCanne(colliderFlotteur);
    }

    /// Le point le plus bas du modèle du flotteur (flotteur droit) : c'est l'hameçon.
    void PreparerHamecon()
    {
        var rendus = flotteur.GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0) { hameconLocal = Vector3.down * 0.15f; return; }
        Bounds b = rendus[0].bounds;
        foreach (var r in rendus) b.Encapsulate(r.bounds);
        hameconLocal = flotteur.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
    }

    /// Une vraie canne lâchée : la tige entière touche le sol (pas seulement le manche),
    /// le centre de masse est près du moulinet, et on ne l'envoie pas plus loin que le geste de la main.
    void PreparerPhysiqueCanne(Collider colliderFlotteur)
    {
        corps = GetComponent<Rigidbody>();
        corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        corps.angularDamping = 0.3f;
        corps.centerOfMass = transform.InverseTransformPoint(Vector3.Lerp(axeManivelle.position, baseTige.position, 0.35f));
        grab.throwVelocityScale = 1f;
        grab.throwSmoothingDuration = 0.1f;
        // Lâchée, la canne n'est plus enfant du râtelier : le bateau de la démo est déplacé par son transform
        // à chaque image (+ Physics.SyncTransforms), ce qui ramenait le corps sur sa position interpolée
        // (en retard) à chaque image : la chute paraissait lente et saccadée.
        grab.retainTransformParent = false;
        grab.throwAngularVelocityScale = 0.8f;

        // Trois capsules le long de la tige, actives seulement quand la canne n'est pas tenue.
        const int n = 3;
        collidersTige = new Collider[n];
        var racine = new GameObject("CollisionTige").transform;
        racine.SetParent(transform, false);
        Vector3 a = transform.InverseTransformPoint(baseTige.position);
        Vector3 b = transform.InverseTransformPoint(bout.position);
        for (int i = 0; i < n; i++)
        {
            Vector3 debut = Vector3.Lerp(a, b, i / (float)n), fin = Vector3.Lerp(a, b, (i + 1) / (float)n);
            var go = new GameObject("Tige" + i);
            go.transform.SetParent(racine, false);
            go.transform.localPosition = (debut + fin) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, fin - debut);
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = rayonTige * Mathf.Lerp(1.3f, 0.7f, i / (n - 1f)); // plus fine vers le bout
            c.height = (fin - debut).magnitude + c.radius * 2f;
            Physics.IgnoreCollision(c, colliderFlotteur);
            collidersTige[i] = c;
        }
        ActiverCollidersTige(!grab.isSelected);
        tenueMain = TenueParUneMain();
        zoneManivelle.enabled = tenueMain;
    }

    void ActiverCollidersTige(bool actif)
    {
        if (collidersTige == null) return;
        foreach (var c in collidersTige) c.enabled = actif;
    }

    // ---------- Ligne rentrée (début du jeu) ----------

    Vector3 PointRentre() => boutFlex + Vector3.down * longueurRentree;

    void SuivreBout()
    {
        flotteur.transform.SetPositionAndRotation(PointRentre(), Quaternion.identity);
        flotteur.position = flotteur.transform.position;
    }

    /// Position neutre : la ligne est rentrée au maximum, le flotteur suit le bout de la canne (cinématique).
    /// Appelé quand la ligne a fini de remonter sans poisson, quand on ramasse la canne avec la ligne restée
    /// hors de l'eau (lancer retombé sur le pont) et par le bouton de réinitialisation.
    void RentrerLigne()
    {
        etat = Etat.Repos;
        relanceEnCours = false;
        immobileDepuis = -1f;
        flotteurDansEau = false;
        longueur = longueurRentree;
        if (!flotteur.isKinematic)
        {
            flotteur.linearVelocity = Vector3.zero;
            flotteur.angularVelocity = Vector3.zero;
        }
        ligneRentree = true;
        flotteur.isKinematic = true;
        flotteur.interpolation = RigidbodyInterpolation.None; // placé à la main chaque image
        SuivreBout();
        ligneInitialisee = false; // la corde repart droite
    }

    /// Lancer : le flotteur devient libre (physique normale) jusqu'à ce que la ligne revienne au neutre.
    void LibererLigne()
    {
        if (!ligneRentree) return;
        ligneRentree = false;
        flotteur.isKinematic = false;
        flotteur.interpolation = RigidbodyInterpolation.Interpolate;
    }

    /// Point de l'hameçon (sous le flotteur), en espace monde : la bouche du poisson s'y accroche.
    public Vector3 PointHamecon => flotteur.transform.TransformPoint(hameconLocal);
    public Transform Flotteur => flotteur.transform;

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

    // ---------- Pour les autres scripts (LiaisonCannePoissons) ----------

    /// Vitesse du bout de la canne (avec la flexion), en m/s.
    public Vector3 VitesseBout => vitesseBoutFlex;
    /// Tenue par une main (le support du râtelier ne compte pas).
    public bool EstTenue => tenueMain;

    /// Bouton de réinitialisation : ligne rentrée, plus de lancer ni de manivelle en cours.
    public void Reinitialiser()
    {
        mainManivelle = null;
        tensionLigne = 0f;
        vitesseFlex = Vector3.zero;
        boutFlex = boutFlexPrecedent = bout.position;
        OublierGeste();
        RentrerLigne();
    }
    /// Vrai quand la ligne est à l'eau (lancée ou en train d'être ramenée).
    public bool LigneALEau => etat == Etat.Lance || etat == Etat.Recuperation;

    /// Sort le flotteur de l'eau d'un coup : il vole jusque sous le bout de la canne (avec le poisson accroché).
    public void SortirFlotteur()
    {
        if (!LigneALEau) return;
        RamenerFlotteur();
        relanceEnCours = false;
        bloqueLancerJusqua = finSortie + 0.7f; // la fin du geste ne doit pas relancer la ligne
        Sons.Jouer("PloufGrand", flotteur.position);
        Haptique.Vibrer(grab.firstInteractorSelecting, 0.7f, 0.15f);
    }

    /// Le flotteur vole jusque sous le bout de la canne (tir balistique).
    void RamenerFlotteur()
    {
        Vector3 depart = flotteur.position + Vector3.up * 0.1f; // hors de l'eau tout de suite
        Vector3 cible = bout.position + Vector3.down * longueurRepos;
        Vector3 delta = cible - depart;
        float duree = Mathf.Clamp(delta.magnitude / 10f, 0.35f, dureeSortie);

        // Tir balistique : p(T) = p0 + v·T + ½·g·T²
        flotteur.position = depart;
        flotteur.linearVelocity = delta / duree - 0.5f * duree * Physics.gravity;
        flotteurDansEau = false;

        etat = Etat.Sortie;
        finSortie = Time.time + duree + 0.3f;
    }

    // ---------- Événements XR ----------

    // Le support du râtelier (XRSocketInteractor) « sélectionne » aussi la canne : grab.isSelected est vrai
    // dès le début du jeu. Seule une main compte pour le lancer et la manivelle. Avant, la canne posée dans
    // le support pouvait se lancer toute seule (le bateau ou le XR Origin qui bouge au démarrage = « geste »
    // mesuré par rapport au joueur) : le flotteur finissait sur le pont, la ligne déroulée, et la canne
    // restait en « récupération » (un coup vers l'avant ne faisait rien tant qu'on n'avait pas mouliné).
    bool TenueParUneMain()
    {
        foreach (var i in grab.interactorsSelecting)
            if (!(i is XRSocketInteractor)) return true;
        return false;
    }

    void CannePrise(SelectEnterEventArgs args) => MettreAJourPrise();

    void CanneLachee(SelectExitEventArgs args)
    {
        MettreAJourPrise();
        if (!grab.isSelected) transform.SetParent(null, true);
    }

    void MettreAJourPrise()
    {
        bool main = TenueParUneMain();
        if (main && !tenueMain)
        {
            // La canne saute du râtelier (ou du sol) à la main : ce saut ne doit pas compter comme un geste de lancer.
            OublierGeste();
            bloqueLancerJusqua = Mathf.Max(bloqueLancerJusqua, Time.time + 0.35f);
            // Ligne restée hors de l'eau (lancer retombé sur le pont, canne ramassée par terre) : elle se rentre,
            // pour que le premier coup vers l'avant lance tout de suite.
            if (!ligneOccupee && !flotteurDansEau && etat != Etat.Sortie) RentrerLigne();
        }
        if (!main)
        {
            tempsArme = -10f;
            picAvant = 0f;
        }
        tenueMain = main;
        zoneManivelle.enabled = main; // la manivelle marche seulement quand la canne est en main
        ActiverCollidersTige(!grab.isSelected); // la tige tenue ne doit pas cogner le joueur ni le bateau
    }

    void OublierGeste()
    {
        histCompte = 0;
        picAvant = 0f;
        tempsArme = -10f;
    }

    void ManivellePrise(SelectEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return; // sécurité (le filtre les refuse déjà)
        mainManivelle = args.interactorObject;
        angleMainPrecedent = AngleMain();
    }

    void ManivelleLachee(SelectExitEventArgs args)
    {
        if (args.interactorObject == mainManivelle) mainManivelle = null;
    }

    // ---------- Boucle ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Flexion : le bout simulé suit le vrai bout avec un ressort amorti (en petits pas pour rester stable).
        int pas = Mathf.CeilToInt(dt / 0.005f);
        float h = dt / pas;
        // La ligne tendue (lancer, poisson) tire le bout vers le flotteur : la tige plie.
        tensionLigne = Mathf.MoveTowards(tensionLigne, 0f, dt * 3f);
        float tension = Mathf.Clamp01(Mathf.Max(tensionLigne, tensionPoisson));
        Vector3 versFlotteur = flotteur.position - bout.position;
        Vector3 cible = bout.position;
        if (versFlotteur.sqrMagnitude > 1e-4f) cible += versFlotteur.normalized * (flexionMax * 0.75f * tension);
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
        MesurerVitesseBout();

        DetecterLancer();
        TournerManivelle();

        // La main qui tourne suit la poignée, mais garde son orientation (le poignet ne fait pas des tours).
        if (repereMainsManivelle != null && poigneeManivelle != null)
            repereMainsManivelle.position = poigneeManivelle.position;
    }

    // ---------- Lancer par le geste ----------

    /// Vitesse du vrai bout de la canne : pente (moindres carrés) sur les ~6 dernières images.
    /// Plus stable qu'une seule image, et moins lente qu'une moyenne qui mélangerait l'élan et le fouet.
    /// Positions prises dans le repère du XR Origin : une rotation par crans, la marche ou le bateau qui bouge
    /// ne comptent pas comme un geste (seul le mouvement du bras compte).
    void MesurerVitesseBout()
    {
        Vector3 p = rig != null ? rig.InverseTransformPoint(bout.position) : bout.position;
        // Saut impossible pour un bras, même au bout d'une canne fouettée (téléportation, XR Origin replacé
        // au démarrage, canne qui rattrape la main) : on repart de zéro au lieu d'y voir un lancer.
        if (histCompte > 0)
        {
            int dernier = (histIndex + TailleHistorique - 1) % TailleHistorique;
            if ((p - histPos[dernier]).sqrMagnitude > SautMax * SautMax) { histCompte = 0; picAvant = 0f; }
        }
        histPos[histIndex] = p;
        histTemps[histIndex] = Time.time;
        histIndex = (histIndex + 1) % TailleHistorique;
        histCompte = Mathf.Min(histCompte + 1, TailleHistorique);
        if (histCompte < 2) { vitesseBout = Vector3.zero; return; }

        float tMoy = 0f; Vector3 pMoy = Vector3.zero;
        for (int i = 0; i < histCompte; i++) { tMoy += histTemps[i]; pMoy += histPos[i]; }
        tMoy /= histCompte; pMoy /= histCompte;

        float stt = 0f; Vector3 stp = Vector3.zero;
        for (int i = 0; i < histCompte; i++)
        {
            float dt = histTemps[i] - tMoy;
            stt += dt * dt;
            stp += dt * (histPos[i] - pMoy);
        }
        vitesseBout = stt > 1e-8f ? stp / stt : Vector3.zero;
        if (rig != null) vitesseBout = rig.TransformVector(vitesseBout); // retour dans le monde
    }

    /// Élan vers l'arrière, puis fouet vers l'avant : la ligne part au pic de vitesse.
    /// La direction « avant » est celle du regard (à plat), pour ne pas dépendre de l'angle de la canne.
    void DetecterLancer()
    {
        // Lancer retombé hors de l'eau (pont, coque) : un coup vers l'avant relance directement.
        bool horsDeLEau = etat == Etat.Recuperation && !flotteurDansEau && !retenirDansLEau;
        bool lignePrete = etat == Etat.Repos || (etat == Etat.Sortie && relanceEnCours) || horsDeLEau;
        bool peutRelancer = etat == Etat.Recuperation && !ligneOccupee && !horsDeLEau;
        if (!tenueMain || ligneOccupee || (!lignePrete && !peutRelancer)
            || Time.time < bloqueLancerJusqua || Camera.main == null)
        {
            picAvant = 0f;
            return;
        }

        Vector3 avant = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
        float v = Vector3.Dot(vitesseBout, avant);

        // Ligne à l'eau : l'élan arrière la soulève et ramène le flotteur, puis on peut relancer.
        if (peutRelancer)
        {
            if (v < -vitesseArmer * 1.25f)
            {
                RamenerFlotteur();
                relanceEnCours = true;
                tempsArme = Time.time;
                picAvant = 0f;
                Sons.Jouer("PloufPetit", flotteur.position, 0.6f);
                Haptique.Vibrer(grab.firstInteractorSelecting, 0.3f, 0.05f);
            }
            return;
        }

        if (picAvant > 0f && v < picAvant * 0.85f)
        {
            Lancer();
        }
        else if (v < -vitesseArmer)
        {
            tempsArme = Time.time; // élan arrière
            picAvant = 0f;
        }
        else if (v > (picAvant > 0f || Time.time - tempsArme < delaiLancer ? vitesseLancer : vitesseLancerDirect))
        {
            // Après un élan arrière, un fouet à vitesseLancer suffit ; sans élan, il faut un coup plus franc.
            if (v > picAvant) { picAvant = v; vitessePic = vitesseBout; } // fouet vers l'avant
        }
    }

    /// La ligne part : le flotteur prend la vitesse du bout au pic du fouet.
    void Lancer()
    {
        Vector3 v = vitessePic * multiplicateurLancer;
        float norme = v.magnitude;
        if (norme < 0.01f) return;

        // Limite douce : la vitesse s'approche de vitesseLancerMax sans la dépasser (pas de « mur »).
        norme = vitesseLancerMax * (float)System.Math.Tanh(norme / vitesseLancerMax);

        // Angle au-dessus de l'horizon gardé dans une plage raisonnable.
        Vector3 plat = new Vector3(v.x, 0f, v.z);
        if (plat.sqrMagnitude < 1e-6f) plat = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
        float angle = Mathf.Clamp(Mathf.Atan2(v.y, plat.magnitude) * Mathf.Rad2Deg, angleLancer.x, angleLancer.y);
        float rad = angle * Mathf.Deg2Rad;
        Vector3 dir = plat.normalized * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad);

        // Flotteur loin du bout (resté sur le pont) : la ligne le ramène sous le bout avant de partir.
        if (!ligneRentree && Vector3.Distance(flotteur.position, boutFlex) > longueurRepos + 0.3f)
        {
            flotteur.position = flotteur.transform.position = PointRentre();
            longueur = longueurRentree;
            ligneInitialisee = false;
        }
        LibererLigne();
        degresPendantLancer = 0f;
        etat = Etat.Lance;
        relanceEnCours = false;
        longueur = Mathf.Max(longueur, Vector3.Distance(flotteur.position, boutFlex));
        flotteur.linearVelocity = dir * norme;
        Haptique.Vibrer(grab.firstInteractorSelecting, 0.3f, 0.05f);
        Sons.Jouer("CanneLancer", bout.position);
        tempsArme = -10f;
        picAvant = 0f;
    }

    void FixedUpdate()
    {
        // Ligne rentrée : rien à simuler, le flotteur suit le bout (libéré si la ligne sort autrement, ex. tests).
        if (ligneRentree)
        {
            if (etat == Etat.Repos) { SuivreBout(); FlotterCanne(); return; }
            LibererLigne();
        }

        // Bobine libre : la ligne sort tant que le flotteur s'éloigne.
        float d = Vector3.Distance(flotteur.position, boutFlex);
        if (etat == Etat.Lance)
        {
            longueur = Mathf.Min(Mathf.Max(longueur, d), longueurMax);
            if (!flotteurDansEau) // la ligne qui se déroule freine le flotteur
                flotteur.AddForce(-flotteur.linearVelocity * freinageLigneVol, ForceMode.Acceleration);

            // Lancer retombé hors de l'eau (sur le pont, contre la coque) : la ligne passe en récupération,
            // sinon la canne resterait bloquée « lancée » jusqu'à ce qu'on tourne la manivelle.
            if (!flotteurDansEau && flotteur.linearVelocity.sqrMagnitude < 0.25f)
            {
                if (immobileDepuis < 0f) immobileDepuis = Time.time;
                else if (Time.time - immobileDepuis > 0.6f) { etat = Etat.Recuperation; immobileDepuis = -1f; }
            }
            else immobileDepuis = -1f;
        }
        else if (etat == Etat.Sortie)
        {
            // Pendant le vol, la ligne se raccourcit avec le flotteur (elle ne le retient pas en arrière).
            longueur = Mathf.Max(longueurRepos, Mathf.Min(longueur, d));
            if (Time.time >= finSortie) { etat = Etat.Repos; relanceEnCours = false; }
        }
        else if (etat == Etat.Repos)
        {
            // Position neutre : sans poisson, la ligne remonte toute seule jusqu'au bout (hameçon rentré).
            // Un poisson qui pend garde 50 cm de ligne pour qu'on puisse le déposer.
            bool garderLigne = ligneOccupee || flotteurDansEau;
            float cibleLongueur = garderLigne ? longueurRepos : longueurRentree;
            if (longueur > cibleLongueur)
                longueur = Mathf.MoveTowards(longueur, cibleLongueur, vitesseRentree * Time.fixedDeltaTime);
            if (!garderLigne && longueur <= longueurRentree + 1e-3f && d <= longueurRentree + 0.08f)
            {
                RentrerLigne();
                FlotterCanne();
                return;
            }
        }

        VerifierEau();
        ContraindreLigne();
        OrienterFlotteur();
        FlotterCanne();
    }

    /// En vol, l'hameçon (plombé) passe devant ; suspendu, le flotteur pend dans l'axe de la ligne ;
    /// sur l'eau, il se tient droit et penche un peu vers la canne quand la ligne tire.
    void OrienterFlotteur()
    {
        Vector3 versBout = boutFlex - flotteur.position;
        float d = versBout.magnitude;
        Vector3 axeLigne = d > 1e-3f ? versBout / d : Vector3.up;
        Vector3 v = flotteur.linearVelocity;
        Vector3 haut;

        if (!flotteurDansEau && (etat == Etat.Lance || etat == Etat.Sortie) && v.sqrMagnitude > 4f)
            haut = -v.normalized;
        else if (flotteurDansEau)
            haut = Vector3.Slerp(Vector3.up, axeLigne, 0.35f * Mathf.Max(tensionLigne, tensionPoisson));
        else
            haut = Vector3.Slerp(Vector3.up, axeLigne, d >= longueur * 0.97f ? 1f : 0.3f); // ligne tendue : pend

        Quaternion cible = Quaternion.FromToRotation(Vector3.up, haut);
        float k = 1f - Mathf.Exp(-10f * Time.fixedDeltaTime);
        flotteur.MoveRotation(Quaternion.Slerp(flotteur.rotation, cible, k));
    }

    /// Canne tombée à l'eau : elle flotte (deux points, manche et bout) et dérive doucement.
    bool Pousser(Vector3 p)
    {
        float profondeur = eau.GetWaterLevel(p) - p.y;
        if (profondeur <= 0f) return false;
        float poussee = -Physics.gravity.y * corps.mass * 0.5f * flottaisonCanne * Mathf.Clamp01(profondeur / 0.03f);
        corps.AddForceAtPosition(Vector3.up * poussee, p, ForceMode.Force);
        return true;
    }

    void FlotterCanne()
    {
        if (eau == null || corps == null || corps.isKinematic || grab.isSelected) return;
        bool mouillee = Pousser(transform.TransformPoint(corps.centerOfMass)) | Pousser(bout.position);
        if (!mouillee) return;
        float frein = 1f - Mathf.Clamp01(2f * Time.fixedDeltaTime);
        corps.linearVelocity *= frein;
        corps.angularVelocity *= frein;
    }

    // ---------- Eau ----------

    void VerifierEau()
    {
        if (eau == null) return;
        bool dansEau = flotteur.position.y <= eau.GetWaterLevel(flotteur.position);
        if (dansEau && !flotteurDansEau) Amerrir();
        flotteurDansEau = dansEau;
    }

    /// Le flotteur touche l'eau : l'eau absorbe la chute (pas de plongée ni de rebond) et la bobine se ferme.
    void Amerrir()
    {
        Vector3 v = flotteur.linearVelocity;
        float vitesse = v.magnitude;
        if (v.y < 0f) v.y *= freinAmerrissage * 0.5f;
        v.x *= freinAmerrissage;
        v.z *= freinAmerrissage;
        flotteur.linearVelocity = v;

        if (vitesse > 1f)
            Sons.Jouer(vitesse > 6f ? "PloufGrand" : "PloufPetit", flotteur.position, Mathf.Clamp(vitesse / 8f, 0.3f, 1f));

        if (etat == Etat.Lance)
        {
            etat = Etat.Recuperation; // la ligne ne sort plus, on peut mouliner
            longueur = Mathf.Min(longueur + mouApresAmerrissage, longueurMax);
        }
    }

    void LateUpdate()
    {
        if (ligneRentree) SuivreBout(); // position exacte de cette image (la main a bougé depuis la physique)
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

        // Tourner referme la bobine, mais seulement un vrai tour : juste après le lancer, la ligne est encore
        // courte, et un tremblement de la main sur la manivelle ramenait tout de suite le flotteur.
        if (etat == Etat.Lance)
        {
            degresPendantLancer += Mathf.Abs(delta);
            if (degresPendantLancer < DegresFermeture) return;
            etat = Etat.Recuperation;
        }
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
        // Poisson pas encore épuisé : il ne sort pas de l'eau, il tire du fil (le moulinet ne gagne plus).
        if (retenirDansLEau && eau != null)
        {
            float niveau = eau.GetWaterLevel(flotteur.position);
            float hauteur = boutFlex.y - flotteur.position.y;
            if (flotteur.position.y <= niveau + 0.15f && longueur < hauteur + 0.2f)
                longueur = Mathf.Min(hauteur + 0.2f, longueurMax);
        }

        Vector3 versFlotteur = flotteur.position - boutFlex;
        float d = versFlotteur.magnitude;
        if (d <= longueur || d < 0.0001f) return;

        // Flotteur dans l'eau : la ligne tendue le fait glisser sur l'eau vers la canne au lieu de le soulever,
        // tant qu'elle est plus longue que la hauteur du bout. Sinon le bateau qui monte ou un tour de moulinet
        // le sortirait de l'eau, et les poissons qui arrivent s'enfuiraient.
        // (marge : le flotteur suit la surface moyenne, les vagues peuvent passer un peu sous lui)
        if (eau != null && flotteur.position.y <= eau.GetWaterLevel(flotteur.position) + 0.15f)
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
                tensionLigne = Mathf.Max(tensionLigne, Mathf.Clamp01(sortantePlat * 0.15f + 0.1f));
                return;
            }
        }

        Vector3 dir = versFlotteur / d;
        flotteur.position = boutFlex + dir * longueur;

        // Enlève la vitesse qui éloigne le flotteur du bout (en tenant compte du mouvement du bout).
        float sortante = Vector3.Dot(flotteur.linearVelocity - vitesseBoutFlex, dir);
        if (sortante > 0f) flotteur.linearVelocity -= dir * sortante;
        tensionLigne = Mathf.Max(tensionLigne, Mathf.Clamp01(sortante * 0.15f + 0.1f));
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

    /// Corde simulée (dynamique par positions) : gravité, freinage de l'air, noeuds qui ne s'éloignent pas
    /// plus que la longueur d'un segment, et ligne posée sur l'eau. Les deux bouts sont fixés au bout de la
    /// canne et au flotteur ; leur mouvement est réparti sur les sous-pas, ce qui transmet le fouet de la tige.
    void SimulerLigne(float dt)
    {
        Vector3 a = boutFlex, b = flotteur.transform.position;
        int n = PointsLigne;
        if (!ligneInitialisee || dt > 0.25f)
        {
            for (int i = 0; i < n; i++) { noeuds[i] = Vector3.Lerp(a, b, i / (n - 1f)); vitessesNoeuds[i] = Vector3.zero; }
            boutLignePrecedent = a; flotteurLignePrecedent = b;
            ligneInitialisee = true;
        }

        float d = Vector3.Distance(a, b);
        float longueurVisible = Mathf.Max(longueur, d);
        if (etat == Etat.Lance && !flotteurDansEau) longueurVisible = Mathf.Max(longueurVisible, d * (1f + mouEnVol));
        float segment = longueurVisible / (n - 1);
        bool tendue = d >= longueurVisible * 0.995f;
        float niveau = eau != null ? eau.GetWaterLevel(b) : float.NegativeInfinity;

        int sousPas = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 4);
        float h = dt / sousPas;
        Vector3 g = Physics.gravity;
        for (int s = 1; s <= sousPas; s++)
        {
            float f = s / (float)sousPas;
            for (int i = 1; i < n - 1; i++)
            {
                anciensNoeuds[i] = noeuds[i];
                vitessesNoeuds[i] = (vitessesNoeuds[i] + g * h) * (1f - Mathf.Clamp01(freinAirLigne * h));
                noeuds[i] += vitessesNoeuds[i] * h;
            }
            noeuds[0] = Vector3.Lerp(boutLignePrecedent, a, f);
            noeuds[n - 1] = Vector3.Lerp(flotteurLignePrecedent, b, f);

            // Contraintes de longueur (une corde peut se plier, pas s'étirer), dans les deux sens.
            for (int it = 0; it < 10; it++)
            {
                bool versAvant = (it & 1) == 0;
                for (int k = 0; k < n - 1; k++)
                {
                    int i = versAvant ? k : n - 2 - k;
                    Vector3 delta = noeuds[i + 1] - noeuds[i];
                    float l = delta.magnitude;
                    if (l <= segment || l < 1e-6f) continue;
                    Vector3 corr = delta * ((l - segment) / l);
                    bool fixeA = i == 0, fixeB = i + 1 == n - 1;
                    if (fixeA && fixeB) continue;
                    if (fixeA) noeuds[i + 1] -= corr;
                    else if (fixeB) noeuds[i] += corr;
                    else { noeuds[i] += corr * 0.5f; noeuds[i + 1] -= corr * 0.5f; }
                }
            }

            for (int i = 1; i < n - 1; i++)
            {
                // Ligne tendue : droite (les itérations ne suffisent pas toujours à l'étirer complètement).
                if (tendue) noeuds[i] = Vector3.Lerp(noeuds[i], Vector3.Lerp(noeuds[0], noeuds[n - 1], i / (n - 1f)), 0.5f);

                bool surLEau = noeuds[i].y < niveau;
                if (surLEau) noeuds[i].y = niveau;
                vitessesNoeuds[i] = (noeuds[i] - anciensNoeuds[i]) / h;
                if (surLEau) vitessesNoeuds[i] *= 1f - Mathf.Clamp01(freinEauLigne * h);
            }
        }
        boutLignePrecedent = a;
        flotteurLignePrecedent = b;
    }

    void DessinerLigne()
    {
        SimulerLigne(Time.deltaTime);
        for (int i = 0; i < PointsLigne; i++)
            ligne.SetPosition(i, transform.InverseTransformPoint(noeuds[i]));
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
