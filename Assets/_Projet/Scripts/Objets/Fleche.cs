using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Flèche à corde.
/// - Se prend à la main, s'encoche sur un Arc, vole en suivant sa trajectoire et se plante si elle va assez vite.
/// - Une fois tirée, une corde la relie à la main qui tendait l'arc (la corde se déroule pendant le vol).
/// - Dans l'eau, elle continue sur sa lancée (5 à 7 m pour un tir fort) en ralentissant,
///   et peut encore se planter dans ce qu'elle touche ; une fois lente, elle coule (assez vite pour descendre aux poissons).
/// - Poissons : elle harponne le poisson qu'elle touche (mêmes règles que le crochet, PriseCrochet) ;
///   il pend à la pointe, et revient avec elle quand on la rappelle. Sous l'eau, elle harponne encore en coulant.
/// - Plantée dans un objet qui bouge, elle le suit.
/// - Rappel : fermer cette main (grip) prend la corde (elle se tend, petite vibration). Tirer vers soi
///   (8 cm suffisent, ou un petit coup sec) : la flèche se décroche et revient, la queue en premier.
///   Le grip est lu directement sur la manette : avec le mode « StateChange » de XRI, une main vide
///   n'est « active » que pendant l'image où on appuie, ce qui rendait le rappel aléatoire.
/// - Rattraper : grip encore fermé quand elle arrive (ou fermé juste après). Ratée, elle pend
///   au bout de la corde sous la main : on peut la prendre, ou tirer encore.
/// Prendre la flèche (n'importe quelle main) enlève la corde.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class Fleche : MonoBehaviour
{
    public static readonly List<Fleche> Toutes = new List<Fleche>();

    [Tooltip("Arrière de la flèche (ce qui touche la corde).")]
    public Transform queue;
    public float vitesseMinPlanter = 4f;
    public float profondeurPlanter = 0.06f;

    [Header("Corde")]
    [Tooltip("Longueur maximale de la corde (m) : la flèche ne va pas plus loin.")]
    public float longueurMaxCorde = 30f;
    [Tooltip("Matériau de la corde. Vide = celui de la corde de l'arc.")]
    public Material materiauCorde;
    public float epaisseurCorde = 0.004f;

    [Header("Rappel")]
    [Tooltip("Vitesse de la main vers soi (m/s), grip fermé, pour rappeler la flèche.")]
    public float vitesseRappel = 0.9f;
    [Tooltip("Ou distance tirée vers soi (m) depuis la fermeture du grip.")]
    public float distanceRappel = 0.08f;
    [Tooltip("Durée du retour (s) : minimum, et secondes en plus par mètre.")]
    public float dureeRetourMin = 0.45f;
    public float dureeRetourParMetre = 0.035f;
    [Tooltip("Hauteur de l'arc du retour (fraction de la distance).")]
    public float hauteurRetour = 0.12f;
    [Tooltip("Temps (s) pendant lequel la flèche attend près de la main pour être rattrapée.")]
    public float fenetreRattrapage = 0.6f;
    [Tooltip("Longueur de corde quand la flèche ratée pend sous la main (m).")]
    public float longueurPendante = 0.45f;

    [Header("Eau")]
    [Tooltip("Part de la vitesse gardée en entrant dans l'eau.")]
    [Range(0f, 1f)] public float vitesseGardeeEau = 0.8f;
    [Tooltip("Traînée de l'eau, proportionnelle à la vitesse (1/m) : une flèche rapide perd vite sa vitesse, une lente glisse.")]
    public float traineeEau = 0.25f;
    [Tooltip("Freinage de base dans l'eau (1/s).")]
    public float freinageEau = 0.6f;
    [Tooltip("Part du poids annulée par l'eau (1 = flotte, 0 = coule comme dans l'air). 0,7 : coule à environ 2,4 m/s.")]
    [Range(0f, 1f)] public float pousseeEau = 0.7f;

    [Header("Poissons")]
    [Tooltip("Vitesse minimale sous l'eau pour harponner un poisson (m/s). Dans l'air : vitesseMinPlanter.")]
    public float vitessePriseEau = 1.2f;
    [Tooltip("Rayon autour de la pointe où un poisson est touché (m).")]
    public float rayonPrise = 0.06f;
    [Tooltip("Chance de harponner un poisson libre, selon sa rareté (comme le crochet).")]
    public PriseCrochet.Chances chances = new PriseCrochet.Chances(0.95f, 0.8f, 0.55f, true);
    [Tooltip("Vitesse à laquelle le poisson se redresse sous la pointe (balancement).")]
    public float lissagePendu = 8f;

    public XRGrabInteractable Grab { get; private set; }
    public Rigidbody Corps { get; private set; }
    public Collider[] Colliders { get; private set; }

    public bool EstTenue => Grab.isSelected;
    public bool EstEncochee => arc != null;
    public IXRSelectInteractor MainQuiTient => Grab.isSelected ? Grab.firstInteractorSelecting : null;
    /// La corde relie la flèche à une main.
    public bool ACorde => mainCorde != null;
    /// Poisson harponné qui pend à la pointe (null si aucun, ou si le seau l'a pris).
    public Poisson PoissonPique => poissonPique != null && poissonPique.transform.IsChildOf(transform) ? poissonPique : null;
    /// Bout de la flèche (créé au démarrage).
    public Transform Pointe => pointe;

    /// Distance (le long de la flèche) entre le point où la main la tient et la queue.
    public float DistancePriseQueue =>
        (Grab.attachTransform != null ? Grab.attachTransform.localPosition.z : 0f) - queue.localPosition.z;

    enum Etat { Libre, Vol, Arretee, Retour, Attente, Pendante }
    Etat etat = Etat.Libre;

    Arc arc;
    bool vitesseEnAttente;
    Vector3 vitesseATirer;
    IXRSelectInteractor derniereMain;

    // Corde
    IXRSelectInteractor mainCorde;
    CordeSimulee corde;
    LineRenderer rendu;
    float longueurCorde;
    float prochaineVibration;

    // Main de la corde : vitesse estimée sur les dernières images (pente des moindres carrés)
    const int TailleHistorique = 6;
    readonly Vector3[] histPos = new Vector3[TailleHistorique];
    readonly float[] histTemps = new float[TailleHistorique];
    int histIndex, histCompte;
    Vector3 vitesseMain;       // espace monde (pour la corde)
    Vector3 vitesseMainLocale; // dans le repère du joueur (le geste, sans la marche ni le bateau)

    // Grip de la main de la corde, lu directement sur la manette.
    InputAction gripGauche, gripDroite;
    bool gripFerme;            // avec hystérésis
    bool cordeTenue;           // grip fermé pendant que la corde est attachée
    Vector3 debutTirLocal, directionTirLocale;
    Transform rig;

    // Retour
    Vector3 departRetour;
    float debutRetour, dureeRetour, finAttente;
    Vector3 mainLissee;          // main filtrée (enlève le tremblement du suivi)
    Quaternion rotationDepart, rotationRetour;

    // Eau
    static NaughtyWaterBuoyancy.WaterVolume eau;
    static bool eauCherchee;
    bool dansEau;

    // Poissons
    Transform pointe;
    Poisson poissonPique;
    readonly HashSet<Poisson> poissonsRates = new HashSet<Poisson>(); // ratés pendant ce tir : elle les traverse
    readonly RaycastHit[] touches = new RaycastHit[8];
    Vector3 vitesseAvant; // vitesse avant le pas physique (un poisson raté ne l'arrête pas)

    void Awake()
    {
        Grab = GetComponent<XRGrabInteractable>();
        Corps = GetComponent<Rigidbody>();
        Colliders = GetComponentsInChildren<Collider>();
        Grab.selectEntered.AddListener(Prise);
        Grab.selectExited.AddListener(Lachee);

        // Pointe : à l'opposé de la queue (la flèche est centrée sur son origine).
        pointe = new GameObject("Pointe").transform;
        pointe.SetParent(transform, false);
        pointe.localPosition = new Vector3(0f, 0f, -queue.localPosition.z);

        if (!eauCherchee || eau == null)
        {
            eau = FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
            eauCherchee = true;
        }

        var origine = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origine != null) rig = origine.transform;

        // Lancer à la main : la vitesse de la main, sans l'amplifier ni la lisser trop longtemps.
        Grab.retainTransformParent = false;
        Grab.throwVelocityScale = 1f;
        Grab.throwSmoothingDuration = 0.1f;

        // La flèche qui pend ou coule près du joueur ne doit pas le pousser.
        var joueur = FindAnyObjectByType<CharacterController>();
        if (joueur != null)
            foreach (var c in Colliders) Physics.IgnoreCollision(c, joueur);
    }

    void OnEnable()
    {
        Toutes.Add(this);
        gripGauche = new InputAction("GripGauche", InputActionType.Value, "<XRController>{LeftHand}/{Grip}");
        gripDroite = new InputAction("GripDroite", InputActionType.Value, "<XRController>{RightHand}/{Grip}");
        gripGauche.Enable();
        gripDroite.Enable();
    }

    void OnDisable()
    {
        Toutes.Remove(this);
        gripGauche?.Dispose();
        gripDroite?.Dispose();
        gripGauche = gripDroite = null;
    }

    /// Valeur du grip (0 à 1) de la main de la corde.
    float LireGrip()
    {
        if (mainCorde == null || gripGauche == null) return 0f;
        bool gauche;
        if (mainCorde is XRBaseInteractor b && b.handedness != InteractorHandedness.None)
            gauche = b.handedness == InteractorHandedness.Left;
        else
            gauche = ((Component)mainCorde).name.ToLower().Contains("left");
        return (gauche ? gripGauche : gripDroite).ReadValue<float>();
    }

    Vector3 VersLocal(Vector3 p) => rig != null ? rig.InverseTransformPoint(p) : p;

    // ---------- Main ----------

    void Prise(SelectEnterEventArgs args)
    {
        etat = Etat.Libre;
        EnleverCorde();
        Grab.throwOnDetach = true;
    }

    void Lachee(SelectExitEventArgs args)
    {
        derniereMain = args.interactorObject;
        // Plus enfant du râtelier : le bateau qui bouge fausserait sa chute (voir CanneAPeche).
        transform.SetParent(null, true);
        if (arc != null)
            arc.FlecheRelachee(this); // l'arc décide : tirer ou désencocher
        else
            Corps.isKinematic = false; // si elle était plantée, elle retombe
    }

    public void Encocher(Arc nouvelArc)
    {
        arc = nouvelArc;
        Grab.trackPosition = false;  // c'est l'arc qui place la flèche
        Grab.trackRotation = false;
        Grab.throwOnDetach = false;
        if (materiauCorde == null && nouvelArc.corde != null) materiauCorde = nouvelArc.corde.sharedMaterial;
    }

    public void Desencocher()
    {
        arc = null;
        Grab.trackPosition = true;
        Grab.trackRotation = true;
        if (Grab.isSelected) Grab.throwOnDetach = true;
        else Corps.isKinematic = false;
    }

    /// Bouton de réinitialisation : plus d'encoche, de corde ni de retour en cours (un poisson piqué reste piqué).
    /// La position est remise par BoutonReinitialiser.
    public void Reinitialiser()
    {
        if (arc != null) arc.Reinitialiser(); // désencoche sans tirer
        arc = null;
        Grab.trackPosition = true;
        Grab.trackRotation = true;
        EnleverCorde();
        etat = Etat.Libre;
        vitesseEnAttente = false;
        dansEau = false;
        OublierRates();
    }

    /// Place la flèche pour que sa queue soit à « positionQueue ».
    public void Placer(Vector3 positionQueue, Quaternion rotation)
    {
        transform.SetPositionAndRotation(positionQueue - rotation * queue.localPosition, rotation);
    }

    public void Tirer(Vector3 vitesse)
    {
        arc = null;
        Grab.trackPosition = true;
        Grab.trackRotation = true;
        Corps.isKinematic = false;
        Corps.linearVelocity = vitesse;
        Corps.angularVelocity = Vector3.zero;
        vitesseATirer = vitesse;
        vitesseEnAttente = true; // réappliquée au prochain pas physique, au cas où XR la change
        etat = Etat.Vol;
        dansEau = false;
        OublierRates();
        AttacherCorde(derniereMain);
        Sons.Jouer("FlecheVol", transform.position, 0.6f);
    }

    // ---------- Corde ----------

    Vector3 Queue => queue.position;
    Vector3 PointMain => mainCorde.GetAttachTransform(Grab).position;

    void AttacherCorde(IXRSelectInteractor main)
    {
        if (main == null || !(main is Component)) return;
        mainCorde = main;
        longueurCorde = Vector3.Distance(PointMain, Queue);
        histCompte = 0;

        if (corde == null) corde = new CordeSimulee(28) { freinAir = 1.2f, freinEau = 5f };
        corde.Reinitialiser();

        if (rendu == null)
        {
            var go = new GameObject("CordeFleche");
            rendu = go.AddComponent<LineRenderer>();
            rendu.useWorldSpace = true;
            rendu.positionCount = corde.nombrePoints;
            rendu.widthMultiplier = epaisseurCorde;
            rendu.numCapVertices = 2;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rendu.receiveShadows = false;
        }
        if (materiauCorde != null) rendu.sharedMaterial = materiauCorde;
        rendu.enabled = true;
    }

    void EnleverCorde()
    {
        mainCorde = null;
        if (rendu != null) rendu.enabled = false;
    }

    void OnDestroy()
    {
        if (rendu != null) Destroy(rendu.gameObject);
    }

    // ---------- Boucle ----------

    void Update()
    {
        if (mainCorde == null) return;
        // La main a disparu (manette éteinte...) : la corde se détache.
        if ((mainCorde as Object) == null || !((Component)mainCorde).gameObject.activeInHierarchy)
        {
            EnleverCorde();
            if (etat == Etat.Retour || etat == Etat.Attente) LacherEnPendante();
            return;
        }

        MesurerMain();
        DetecterRappel();
        // Retour et attente à la cadence de l'affichage (72 Hz), pas de la physique (50 Hz).
        if (etat == Etat.Retour) Revenir();
        else if (etat == Etat.Attente) Attendre();
    }

    void LateUpdate()
    {
        PendrePoisson();
        if (mainCorde == null || rendu == null) return;
        Vector3 main = PointMain;
        float longueur = etat == Etat.Retour ? Vector3.Distance(main, Queue) * 1.04f : longueurCorde;
        float niveau = eau != null ? eau.GetWaterLevel(Queue) : float.NegativeInfinity;
        corde.Simuler(main, Queue, longueur, Time.deltaTime, niveau);
        rendu.SetPositions(corde.Points);
    }

    void FixedUpdate()
    {
        if (vitesseEnAttente)
        {
            Corps.linearVelocity = vitesseATirer;
            vitesseEnAttente = false;
        }

        switch (etat)
        {
            case Etat.Vol:
                if (Corps.linearVelocity.sqrMagnitude > 1f)
                {
                    // En vol, la flèche pointe dans le sens de sa vitesse.
                    Corps.angularVelocity = Vector3.zero;
                    Corps.MoveRotation(Quaternion.LookRotation(Corps.linearVelocity));
                }
                break;
            case Etat.Pendante:
                // Accrochée par la queue : elle pend sous la corde, la pointe vers le bas.
                Orienter((transform.position - PointMainOuQueue()).normalized, 8f);
                break;
        }

        if (!Corps.isKinematic && (etat == Etat.Vol || etat == Etat.Arretee) && !EstTenue) ChercherPoisson();
        if (!Corps.isKinematic) GererEau();
        if (mainCorde != null && etat != Etat.Retour && etat != Etat.Attente) ContraindreCorde();
        vitesseAvant = Corps.linearVelocity;
    }

    Vector3 PointMainOuQueue() => mainCorde != null ? PointMain : Queue + Vector3.up;

    // ---------- Contrainte de la corde ----------

    void ContraindreCorde()
    {
        Vector3 main = PointMain;
        float d = Vector3.Distance(main, Queue);

        // Vol et flèche arrêtée : la corde se déroule (la flèche ne traîne pas derrière le joueur).
        if ((etat == Etat.Vol || etat == Etat.Arretee) && !cordeTenue)
            longueurCorde = Mathf.Max(longueurCorde, Mathf.Min(d, longueurMaxCorde));

        if (Corps.isKinematic || d <= longueurCorde) return;

        // La queue ne peut pas aller plus loin que la longueur de la corde.
        Vector3 dir = (Queue - main) / d;
        transform.position += main + dir * longueurCorde - Queue;
        float sortante = Vector3.Dot(Corps.linearVelocity - vitesseMain, dir);
        if (sortante > 0f)
        {
            Corps.linearVelocity -= dir * sortante;
            if (sortante > 2f) Vibrer(Mathf.Clamp01(sortante / 15f), 0.06f); // la corde se tend d'un coup
        }
    }

    // ---------- Eau : freinée, puis coule doucement ----------

    void GererEau()
    {
        if (eau == null) return;
        Vector3 pointe = transform.position;
        bool sousLEau = pointe.y < eau.GetWaterLevel(pointe);

        if (sousLEau && !dansEau)
        {
            float vitesse = Corps.linearVelocity.magnitude;
            Corps.linearVelocity *= vitesseGardeeEau;
            if (vitesse > 1.5f) Sons.Jouer(vitesse > 12f ? "PloufGrand" : "PloufPetit", pointe, Mathf.Clamp(vitesse / 20f, 0.3f, 1f));
        }
        dansEau = sousLEau;
        if (!sousLEau) return;

        float dt = Time.fixedDeltaTime;
        Corps.AddForce(-Physics.gravity * pousseeEau, ForceMode.Acceleration);
        Corps.linearVelocity = FreinerDansLEau(Corps.linearVelocity, dt);
        Corps.angularVelocity *= 1f - Mathf.Clamp01(freinageEau * dt);

        // Encore rapide : elle file droit (et peut se planter). Lente : elle s'arrête et coule, la pointe en premier.
        if (etat == Etat.Vol && Corps.linearVelocity.magnitude < vitesseMinPlanter) Arreter();
        if (etat != Etat.Vol && etat != Etat.Pendante) Orienter(Vector3.Slerp(transform.forward, Vector3.down, 0.02f), 2f);
    }

    /// Freinage de l'eau pendant « dt » (traînée qui grandit avec la vitesse). Utilisé aussi par le viseur de l'arc.
    public Vector3 FreinerDansLEau(Vector3 v, float dt) =>
        v / (1f + (traineeEau * v.magnitude + freinageEau) * dt);

    void Orienter(Vector3 avant, float vitesse)
    {
        if (avant.sqrMagnitude < 1e-6f) return;
        Quaternion cible = Quaternion.LookRotation(avant, Mathf.Abs(Vector3.Dot(avant, Vector3.up)) > 0.98f ? transform.up : Vector3.up);
        Corps.angularVelocity = Vector3.zero;
        Corps.MoveRotation(Quaternion.Slerp(Corps.rotation, cible, 1f - Mathf.Exp(-vitesse * Time.fixedDeltaTime)));
    }

    void Arreter()
    {
        etat = Etat.Arretee;
        if (mainCorde != null) longueurCorde = Mathf.Min(Vector3.Distance(PointMain, Queue) + 0.3f, longueurMaxCorde);
    }

    // ---------- Impact ----------

    void OnCollisionEnter(Collision collision)
    {
        // Poisson touché de plein fouet (avant que le lancer de rayon ne le voie).
        Poisson poisson = collision.collider.GetComponentInParent<Poisson>();
        if (poisson != null && (etat == Etat.Vol || etat == Etat.Arretee) && PoissonPique == null)
        {
            if (poissonsRates.Contains(poisson) ||
                poisson.PeutEtreAttrape && collision.relativeVelocity.magnitude >= SeuilPrise && !Harponner(poisson))
            {
                Corps.linearVelocity = vitesseAvant; // raté : elle passe à côté sans s'arrêter
                return;
            }
            if (PoissonPique != null) return;
        }

        if (etat != Etat.Vol) return;
        Arreter();
        float vitesse = collision.relativeVelocity.magnitude;
        if (vitesse < vitesseMinPlanter) return;

        // Se plante, et suit ce qu'elle a touché s'il bouge (bateau qui flotte, cible...).
        Corps.isKinematic = true;
        transform.position += transform.forward * profondeurPlanter;
        if (collision.transform != null) transform.SetParent(collision.transform, true);
        Sons.Jouer("FlecheImpact", transform.position, Mathf.Clamp(vitesse / 30f, 0.4f, 1f));
        Vibrer(0.4f, 0.08f); // on sent l'impact dans la corde
    }

    // ---------- Poissons ----------

    float SeuilPrise => dansEau ? vitessePriseEau : vitesseMinPlanter;

    /// Cherche un poisson juste devant la pointe (sur le trajet du prochain pas physique).
    void ChercherPoisson()
    {
        if (PoissonPique != null) return;
        float v = Corps.linearVelocity.magnitude;
        if (v < SeuilPrise) return;

        Vector3 dir = Corps.linearVelocity / v;
        Vector3 depart = pointe.position - dir * 0.05f;
        int n = Physics.SphereCastNonAlloc(depart, rayonPrise, dir, touches, v * Time.fixedDeltaTime + 0.1f,
                                           ~0, QueryTriggerInteraction.Collide);
        Poisson meilleur = null;
        float meilleureDistance = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Poisson p = touches[i].collider.GetComponentInParent<Poisson>();
            if (p == null || !p.PeutEtreAttrape || poissonsRates.Contains(p)) continue;
            if (touches[i].distance < meilleureDistance) { meilleur = p; meilleureDistance = touches[i].distance; }
        }
        if (meilleur != null) Harponner(meilleur);
    }

    /// Essaie de harponner ce poisson (règles du crochet). Raté : la flèche le traverse pendant ce tir.
    bool Harponner(Poisson poisson)
    {
        if (PriseCrochet.Essayer(poisson, pointe, Colliders, chances, "la flèche", out _))
        {
            poissonPique = poisson;
            Arreter();                       // ne se plante plus nulle part : elle coule avec le poisson
            Corps.linearVelocity *= 0.4f;    // le poisson la freine
            Vibrer(0.7f, 0.15f);
            Sons.Jouer("FlecheImpact", pointe.position, 0.6f, 0.8f);
            return true;
        }

        poissonsRates.Add(poisson);
        foreach (Collider cp in poisson.GetComponentsInChildren<Collider>())
            foreach (Collider cc in Colliders)
                if (cc != null && cp != null) Physics.IgnoreCollision(cp, cc, true);
        Vibrer(0.2f, 0.05f);
        return false;
    }

    /// Nouveau tir : les poissons ratés au tir précédent peuvent de nouveau être touchés.
    void OublierRates()
    {
        foreach (Poisson p in poissonsRates)
        {
            if (p == null) continue;
            foreach (Collider cp in p.GetComponentsInChildren<Collider>())
                foreach (Collider cc in Colliders)
                    if (cc != null && cp != null) Physics.IgnoreCollision(cp, cc, false);
        }
        poissonsRates.Clear();
    }

    /// Le poisson pend sous la pointe et se redresse doucement quand la flèche bouge.
    void PendrePoisson()
    {
        Poisson p = PoissonPique;
        if (p == null) { poissonPique = null; return; }
        PriseCrochet.Pendre(p, pointe, 1f - Mathf.Exp(-lissagePendu * Time.deltaTime));
    }

    // ---------- Rappel ----------

    void MesurerMain()
    {
        histPos[histIndex] = VersLocal(PointMain);
        histTemps[histIndex] = Time.time;
        histIndex = (histIndex + 1) % TailleHistorique;
        histCompte = Mathf.Min(histCompte + 1, TailleHistorique);
        if (histCompte < 3) { vitesseMain = vitesseMainLocale = Vector3.zero; return; }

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
        vitesseMainLocale = stt > 1e-8f ? stp / stt : Vector3.zero;
        vitesseMain = rig != null ? rig.TransformVector(vitesseMainLocale) : vitesseMainLocale;
    }

    /// Fermer le grip prend la corde ; tirer vers soi (distance ou petit coup sec) rappelle la flèche.
    void DetecterRappel()
    {
        float grip = LireGrip();
        bool etaitFerme = gripFerme;
        gripFerme = gripFerme ? grip > 0.35f : grip > 0.6f;

        bool peutRappeler = (etat == Etat.Vol || etat == Etat.Arretee || etat == Etat.Pendante) && !mainCorde.hasSelection;
        if (!gripFerme || !peutRappeler)
        {
            cordeTenue = false;
            return;
        }

        Vector3 main = VersLocal(PointMain);
        Vector3 versMain = main - VersLocal(transform.position);
        if (versMain.sqrMagnitude < 0.09f) return; // déjà dans la main

        if (!etaitFerme || !cordeTenue)
        {
            // La main prend la corde : elle se tend, on le sent.
            cordeTenue = true;
            debutTirLocal = main;
            directionTirLocale = versMain.normalized;
            longueurCorde = Mathf.Min(longueurCorde, Vector3.Distance(PointMain, Queue) + 0.02f);
            Vibrer(0.2f, 0.03f);
            return;
        }

        float tire = Vector3.Dot(main - debutTirLocal, directionTirLocale);
        float vitesse = Vector3.Dot(vitesseMainLocale, directionTirLocale);
        if (tire > distanceRappel || vitesse > vitesseRappel) Rappeler();
    }

    void Rappeler()
    {
        // Décroche la flèche de ce qui la retenait (surface, objet qui l'a emportée...).
        transform.SetParent(null, true);
        Corps.isKinematic = true;
        Corps.interpolation = RigidbodyInterpolation.None; // déplacée par le script à chaque image

        departRetour = transform.position;
        mainLissee = PointMain;
        rotationDepart = transform.rotation;
        rotationRetour = RotationRetour();
        float d = Vector3.Distance(departRetour, PointMain);
        dureeRetour = Mathf.Max(dureeRetourMin, dureeRetourMin + d * dureeRetourParMetre);
        debutRetour = Time.time;
        etat = Etat.Retour;
        dansEau = false;
        cordeTenue = false;

        Vibrer(0.6f, 0.08f);
        Sons.Jouer("FlecheVol", departRetour, 0.7f, 0.85f);
        if (eau != null && departRetour.y < eau.GetWaterLevel(departRetour)) Sons.Jouer("PloufPetit", departRetour, 0.6f);
    }

    /// Orientation du retour : la flèche pointe vers l'endroit d'où elle vient, la queue vers la main
    /// (tirée par la corde). Ne dépend que du départ et de la main lissée : aucun tremblement.
    Quaternion RotationRetour()
    {
        Vector3 dir = departRetour - mainLissee;
        if (dir.sqrMagnitude < 1e-4f) return transform.rotation;
        return Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    void LisserMain(float vitesse)
    {
        mainLissee = Vector3.Lerp(mainLissee, PointMain, 1f - Mathf.Exp(-vitesse * Time.deltaTime));
    }

    /// Courbe vers la main (qui peut bouger) : départ rapide, arrivée douce pour qu'on puisse l'attraper.
    void Revenir()
    {
        LisserMain(25f);
        float u = Mathf.Clamp01((Time.time - debutRetour) / dureeRetour);
        float s = 1f - (1f - u) * (1f - u) * (1f - u); // rapide au début, ralentit près de la main

        // L'orientation passe doucement de celle du vol à celle du retour (souvent presque la même).
        rotationRetour = Quaternion.Slerp(rotationRetour, RotationRetour(), 1f - Mathf.Exp(-6f * Time.deltaTime));
        Quaternion rotation = Quaternion.Slerp(rotationDepart, rotationRetour, Mathf.SmoothStep(0f, 1f, u / 0.4f));

        // La queue finit dans la paume.
        Vector3 fin = mainLissee - rotation * queue.localPosition;
        float d = Vector3.Distance(departRetour, fin);
        Vector3 controle = (departRetour + fin) * 0.5f + Vector3.up * (d * hauteurRetour);
        transform.SetPositionAndRotation(Bezier(departRetour, controle, fin, s), rotation);

        // Vibration qui monte à l'approche.
        if (Time.time >= prochaineVibration)
        {
            prochaineVibration = Time.time + 0.05f;
            Vibrer(0.05f + 0.25f * s, 0.05f);
        }

        if (u >= 1f)
        {
            etat = Etat.Attente;
            finAttente = Time.time + fenetreRattrapage;
            if (!Rattraper()) Vibrer(0.3f, 0.05f);
        }
    }

    /// Près de la main pendant un court moment : fermer le grip la rattrape. Elle suit la main sans trembler.
    void Attendre()
    {
        LisserMain(30f);
        transform.SetPositionAndRotation(mainLissee - rotationRetour * queue.localPosition, rotationRetour);
        if (Rattraper()) return;
        if (Time.time >= finAttente) LacherEnPendante();
    }

    bool Rattraper()
    {
        if (mainCorde == null || mainCorde.hasSelection || LireGrip() < 0.5f) return false;
        var manager = Grab.interactionManager;
        if (manager == null || !mainCorde.CanSelect(Grab)) return false;

        var main = mainCorde;
        Corps.interpolation = RigidbodyInterpolation.Interpolate;
        Corps.isKinematic = false;
        Corps.linearVelocity = Vector3.zero;
        Corps.angularVelocity = Vector3.zero;
        manager.SelectEnter(main, (IXRSelectInteractable)Grab);
        if (!Grab.isSelected) { Corps.isKinematic = true; return false; }

        Haptique.Vibrer(main, 0.8f, 0.1f);
        Sons.Jouer("ObjetPrise", transform.position);
        return true;
    }

    /// Ratée : la flèche tombe et pend au bout de la corde, sous la main.
    void LacherEnPendante()
    {
        etat = mainCorde != null ? Etat.Pendante : Etat.Libre;
        Corps.interpolation = RigidbodyInterpolation.Interpolate;
        Corps.isKinematic = false;
        Corps.linearVelocity = Vector3.zero;
        longueurCorde = longueurPendante;
        Sons.Jouer("ObjetLache", transform.position, 0.6f);
    }

    void Vibrer(float force, float duree)
    {
        if (mainCorde != null) Haptique.Vibrer(mainCorde, force, duree);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
