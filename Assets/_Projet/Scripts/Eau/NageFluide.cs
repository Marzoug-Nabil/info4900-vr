using System.Collections.Generic;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using InputDevice = UnityEngine.InputSystem.InputDevice;

/// <summary>
/// Nage avec élan (remplace NageJoueur + BrasseJoueur là où elle est activée).
/// Le joueur est un corps qui a une masse et une vitesse : il garde son élan, l'eau le freine.
///  - Flottaison : on flotte les yeux hors de l'eau en surface ; plus on descend, plus le corps devient
///    neutre (de 1 m à 6 m sous la surface) : on peut aller au fond sans lutter.
///  - Mains : on avance à l'opposé du geste (comme en poussant l'eau). La force croît avec la vitesse de la main ;
///    le retour des bras (main qui revient dans le sens où l'on avance) pousse très peu. Marche aussi avec un objet
///    dans la main (crochet, harpon). Main libre fermée (grip) : prend l'eau dans tous les sens (pour freiner).
///  - Vitesse des mains lue sur la manette (OpenXR) : lisse, sans bruit. Sans casque : calculée depuis les positions.
///  - Freinage de l'eau régulier (surtout linéaire) : la glisse ralentit doucement, quel que soit le regard.
///  - Joysticks coupés par défaut (demande d'Issa) : on nage seulement avec les mains (et le propulseur).
///    Si réactivés : joystick gauche = battements de jambes vers le regard ; joystick droit = haut/bas tourne
///    tout le corps, gauche/droite tourne par crans. On se redresse en sortant de l'eau.
///  - Propulser() : poussée extérieure (ex. propulseur de poignet).
///  - Le corps traverse les poissons (seules les mains les touchent) et se pose sur le fond ou la coque.
/// À mettre sur le XR Origin.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class NageFluide : MonoBehaviour
{
    const float RhoEau = 1000f, G = 9.81f;

    public static NageFluide Actif { get; private set; }

    public WaterVolume eau;

    [Header("Corps")]
    [Tooltip("Masse du joueur (kg).")]
    public float masse = 75f;
    [Tooltip("Eau entraînée avec le corps quand il accélère (fraction de la masse).")]
    public float masseAjoutee = 0.3f;
    [Tooltip("Hauteur du corps sous les yeux (m), pour la part immergée.")]
    public float hauteurCorps = 1.7f;
    [Tooltip("En surface, le corps est plus léger que l'eau de cette fraction (poumons pleins) : les yeux restent hors de l'eau.")]
    public float flottabiliteNette = 0.06f;
    [Tooltip("En profondeur, le corps est presque neutre : il remonte à peine (0 = reste sur place).")]
    public float flottabiliteProfonde = 0.01f;
    [Tooltip("Profondeur de la tête (m) où la flottaison commence à diminuer, puis où elle atteint la valeur profonde.")]
    public Vector2 profondeurFondu = new Vector2(1f, 6f);
    [Tooltip("Freinage de l'eau proportionnel à la vitesse (N par m/s) : la glisse ralentit régulièrement.")]
    public float freinageLineaire = 55f;
    [Tooltip("Freinage aux grandes vitesses (Cd × surface, m²).")]
    public float traineeCorps = 0.025f;
    [Tooltip("Part de la vitesse verticale gardée en tombant dans l'eau (le choc avec la surface freine).")]
    [Range(0f, 1f)] public float conservationImpact = 0.5f;
    [Tooltip("Stabilité en surface (0 = rebondit longtemps, 1 = aucun rebond).")]
    [Range(0f, 1.5f)] public float amortissementSurface = 0.7f;
    [Tooltip("Lissage de la surface (s) : le corps suit la houle sans que la caméra monte et descende avec chaque vague.")]
    public float lissageSurface = 0.6f;
    [Tooltip("Lissage de la hauteur de la tête pour la flottaison (s) : baisser la tête ne fait pas remonter le corps.")]
    public float lissageTete = 0.8f;

    [Header("Mains")]
    [Tooltip("Force d'une main (N) pour une vitesse de 1 m/s.")]
    public float gainMain = 130f;
    [Tooltip("La force croît comme la vitesse de la main à cette puissance (1 = proportionnelle).")]
    public float exposantMain = 1.3f;
    [Tooltip("Vitesse de main (m/s) sous laquelle rien ne se passe, puis où la poussée est complète.")]
    public Vector2 seuilMain = new Vector2(0.2f, 0.4f);
    [Tooltip("Retour des bras (la main revient dans le sens où l'on avance) : part de la poussée gardée.")]
    [Range(0f, 1f)] public float facteurRetour = 0.15f;
    [Tooltip("Main qui tient un objet (crochet, harpon...) : part de la poussée gardée.")]
    [Range(0f, 1f)] public float facteurObjetTenu = 0.85f;
    [Tooltip("Main libre ouverte : effet de l'angle de la paume (0 = aucun, 1 = main de profil ne pousse pas).")]
    [Range(0f, 1f)] public float influencePaume = 0.35f;
    [Tooltip("Au-delà (m/s), le suivi de la manette a sauté : on ignore cette image.")]
    public float vitesseMainMax = 7f;
    [Tooltip("Lissage de la marche dans la pièce (s), retirée du geste des mains.")]
    public float lissageMarche = 0.3f;

    [Header("Joystick gauche (battements de jambes)")]
    [Tooltip("Coupé par défaut : on nage seulement avec les mains.")]
    public bool joystickJambes = false;
    public float forceJambes = 85f;

    [Header("Joystick droit (orientation du corps)")]
    [Tooltip("Coupé par défaut : on ne tourne pas au joystick dans l'eau.")]
    public bool joystickOrientation = false;
    [Tooltip("Vitesse de rotation vers le haut ou le bas (degrés par seconde, joystick à fond).")]
    public float vitesseTangage = 70f;
    [Tooltip("Inclinaison maximale du corps (degrés).")]
    public float tangageMax = 85f;
    public float angleCran = 45f;

    [Header("Collisions")]
    public float rayonCorps = 0.22f;
    [Tooltip("Longueur du torse sous la tête (m).")]
    public float longueurTorse = 0.6f;

    [Header("Ressenti")]
    [Tooltip("Force d'une main (N) qui donne la vibration maximale.")]
    public float forcePourVibrationMax = 250f;
    [Range(0f, 1f)] public float vibrationMax = 0.3f;
    public float puissanceRemous = 0.25f;

    class Main
    {
        public MainVirtuelle virtuelle;
        public Transform suivi;   // manette (position du poignet)
        public Transform paume;   // repère PriseMain : -Y = paume
        public InputAction vitesseManette;
        public Vector3 localPrecedente;
        public Vector3 vitesseCalculee;
        public bool pret;
        public float prochaineVibration;
    }

    readonly List<Main> mains = new List<Main>();
    readonly Dictionary<Collider, bool> ignores = new Dictionary<Collider, bool>();
    readonly HashSet<Collider> poissonsIgnores = new HashSet<Collider>();
    readonly HashSet<Poisson> poissonsTraites = new HashSet<Poisson>();
    readonly RaycastHit[] touches = new RaycastHit[16];
    readonly Collider[] chevauchements = new Collider[16];

    XROrigin origine;
    Transform cam, repere;
    CharacterController corps;
    GravityProvider gravite;
    CapsuleCollider capsule;
    Collider zone;
    InputAction jambes, orientation;
    GenerateurPoissons[] generateurs;

    Vector3 vitesse;
    bool nage, graviteInitiale, cranArme = true;
    float vitesseTangageActuelle, prochainTriPoissons;
    Vector3 tetePrecedente;

    // Tête dans le repère du suivi (Camera Offset) : vitesse lissée (marche dans la pièce) et position lissée.
    Vector3 teteLocalePrecedente, vitesseTeteLissee, teteLocaleLissee;
    bool teteSuivie;
    float surfaceLissee;

    // Poussée extérieure demandée pour cette image (Propulser).
    Vector3 jetCible;
    float jetAcceleration, jetPuissance;

    /// Tests automatiques : remplace le joystick droit quand il n'est pas nul.
    [System.NonSerialized] public Vector2 joystickDroitSimule;

    public bool EnTrainDeNager => nage;
    public Vector3 Vitesse => vitesse;
    /// Inclinaison du corps par rapport à la verticale (degrés, 0 = debout).
    public float Inclinaison => origine == null ? 0f : Vector3.Angle(origine.transform.up, Vector3.up);
    /// Force totale des mains à la dernière image (N).
    public Vector3 ForceMains { get; private set; }

    /// Sortir de l'eau tout de suite (ex. l'échelle) : le corps se redresse avant d'être déplacé.
    public void SortirDeLEau()
    {
        if (nage) Changer(false);
    }

    /// Poussée extérieure pour la prochaine image (à rappeler à chaque image) : le corps va vers vitesseCible
    /// avec cette accélération (m/s²). puissance (0 à 1) : part du freinage de l'eau compensée par la poussée.
    public void Propulser(Vector3 vitesseCible, float acceleration, float puissance)
    {
        jetCible = vitesseCible;
        jetAcceleration = acceleration;
        jetPuissance = Mathf.Clamp01(puissance);
    }

    void OnEnable() => Actif = this;
    void OnDisable()
    {
        if (Actif == this) Actif = null;
        if (nage) Changer(false);
        jambes?.Disable(); orientation?.Disable();
        foreach (var m in mains) m.vitesseManette?.Disable();
    }
    void OnDestroy()
    {
        jambes?.Dispose(); orientation?.Dispose();
        foreach (var m in mains) m.vitesseManette?.Dispose();
    }

    void Start()
    {
        origine = GetComponentInParent<XROrigin>();
        if (origine == null) { enabled = false; return; }
        cam = origine.Camera.transform;
        repere = origine.CameraFloorOffsetObject != null ? origine.CameraFloorOffsetObject.transform : origine.transform;
        if (eau == null) eau = FindAnyObjectByType<WaterVolume>();
        zone = eau != null ? eau.GetComponent<Collider>() : null;
        corps = origine.GetComponent<CharacterController>();
        gravite = origine.GetComponentInChildren<GravityProvider>(true);
        generateurs = FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None); // bateau et point de pêche

        // Les joysticks sont lus directement : les fournisseurs de déplacement XR sont coupés dans l'eau.
        jambes = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
        jambes.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        jambes.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        orientation = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
        orientation.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        orientation.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        jambes.Enable(); orientation.Enable();

        foreach (var v in origine.GetComponentsInChildren<MainVirtuelle>(true))
        {
            // Vitesse de la manette donnée par le casque (repère du suivi, comme sa position).
            var action = new InputAction(type: InputActionType.Value, expectedControlType: "Vector3");
            action.AddBinding(v.cote == MainVirtuelle.Cote.Gauche ? "<XRController>{LeftHand}/deviceVelocity" : "<XRController>{RightHand}/deviceVelocity");
            action.Enable();
            mains.Add(new Main
            {
                virtuelle = v, suivi = v.transform, vitesseManette = action,
                paume = TrouverEnfant(v.modele, "PriseMain")
            });
        }

        // Capsule du corps (déclencheur, sur Ignore Raycast) : sert seulement à se dégager d'un obstacle.
        var objet = new GameObject("CorpsNageur") { layer = 2 };
        objet.transform.SetParent(origine.transform, false);
        capsule = objet.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.radius = rayonCorps;
        tetePrecedente = cam.position;
    }

    void Update()
    {
        if (origine == null || eau == null) return;
        IgnorerPoissons();
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // menu pause
        SuivreTete(dt);

        Vector3 tete = cam.position;
        float surface = eau.GetWaterLevel(tete);
        bool auDessus = zone == null || (tete.x >= zone.bounds.min.x && tete.x <= zone.bounds.max.x &&
                                         tete.z >= zone.bounds.min.z && tete.z <= zone.bounds.max.z);
        // On nage quand l'eau arrive à la poitrine ; on sort quand la tête est bien hors de l'eau (échelle, rivage).
        bool dedans = auDessus && tete.y < surface + (nage ? 0.9f : 0.6f);
        if (dedans != nage) Changer(dedans);

        // Grand saut de la tête (téléportation, réveil après l'apnée) : on repart sans élan.
        if ((tete - tetePrecedente).sqrMagnitude > 1f) { vitesse = Vector3.zero; foreach (var m in mains) m.pret = false; }

        if (nage)
        {
            if (corps != null && corps.enabled) corps.enabled = false; // un autre script a pu le rallumer
            Orienter(dt);
            Simuler(dt);
        }
        else foreach (var m in mains) m.pret = false;
        jetPuissance = 0f; jetAcceleration = 0f; // une poussée ne dure qu'une image
        tetePrecedente = cam.position;
    }

    // Mouvements de la tête dans la pièce : vitesse lissée (pour retirer la marche du geste des mains)
    // et position lissée (pour que baisser la tête ne change pas la flottaison).
    void SuivreTete(float dt)
    {
        Vector3 locale = repere.InverseTransformPoint(cam.position);
        if (!teteSuivie)
        {
            teteSuivie = true;
            teteLocalePrecedente = teteLocaleLissee = locale;
            vitesseTeteLissee = Vector3.zero;
            return;
        }
        Vector3 v = (locale - teteLocalePrecedente) / dt;
        teteLocalePrecedente = locale;
        if (v.sqrMagnitude < 25f) vitesseTeteLissee = Vector3.Lerp(vitesseTeteLissee, v, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lissageMarche)));
        teteLocaleLissee = Vector3.Lerp(teteLocaleLissee, locale, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lissageTete)));
    }

    // ---------- Physique ----------

    void Simuler(float dt)
    {
        float masseEffective = masse * (1f + masseAjoutee);
        Vector3 force = Vector3.zero;

        // Flottaison, calculée sur la tête lissée et la surface lissée (pas de secousse quand on bouge la tête).
        Vector3 teteFlottaison = repere.TransformPoint(teteLocaleLissee);
        float niveau = eau.GetWaterLevel(teteFlottaison);
        surfaceLissee = Mathf.Lerp(surfaceLissee, niveau, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lissageSurface)));
        float y = teteFlottaison.y;
        float profondeur = surfaceLissee - y;
        float fondu = Mathf.InverseLerp(profondeurFondu.x, profondeurFondu.y, profondeur);
        float nette = Mathf.Lerp(flottabiliteNette, flottabiliteProfonde, fondu);
        float poids = masse * G;
        float immersion = Mathf.Clamp01((surfaceLissee - (y - hauteurCorps)) / hauteurCorps);
        force.y += poids * (1f + nette) * immersion - poids;

        // Stabilité près de l'équilibre (le corps se cale en surface) : amortisseur limité, qui ne freine pas un plongeon.
        float yEquilibre = surfaceLissee - hauteurCorps + hauteurCorps / (1f + flottabiliteNette);
        float raideur = poids * (1f + flottabiliteNette) / hauteurCorps;
        float proche = Mathf.Clamp01(1f - Mathf.Abs(y - yEquilibre) / 0.6f);
        float amortisseur = 2f * amortissementSurface * Mathf.Sqrt(raideur * masseEffective);
        force.y -= amortisseur * proche * Mathf.Clamp(vitesse.y, -0.5f, 0.5f);

        // Mains.
        ForceMains = Vector3.zero;
        foreach (var main in mains) ForceMains += ForceMain(main, dt);
        force += ForceMains;

        // Battements de jambes.
        Vector2 j = MenuPause.EstOuvert || !joystickJambes ? Vector2.zero : jambes.ReadValue<Vector2>();
        if (j.sqrMagnitude > 0.01f)
            force += (cam.forward * j.y + cam.right * j.x) * forceJambes;

        vitesse += force / masseEffective * dt;

        // Freinage de l'eau (implicite, toujours stable), le même dans toutes les directions.
        // Une poussée extérieure (propulseur) compense le freinage selon sa puissance.
        float v = vitesse.magnitude;
        float k = (freinageLineaire + 0.5f * RhoEau * traineeCorps * v) / masseEffective;
        vitesse /= 1f + k * dt * (1f - jetPuissance);
        if (jetAcceleration > 0f)
            vitesse = Vector3.MoveTowards(vitesse, jetCible, jetAcceleration * dt);

        Deplacer(vitesse * dt);
    }

    // Force de l'eau sur une main (N), appliquée au corps.
    Vector3 ForceMain(Main main, float dt)
    {
        Vector3 point = main.paume != null ? main.paume.position : main.suivi.position;
        Vector3 locale = repere.InverseTransformPoint(main.suivi.position);
        bool pret = main.pret;
        Vector3 vitesseCalculee = pret ? (locale - main.localPrecedente) / dt : Vector3.zero;
        main.localPrecedente = locale;
        main.pret = true;
        if (!pret) { main.vitesseCalculee = Vector3.zero; return Vector3.zero; }
        // Sans manette réelle (éditeur, tests) : vitesse calculée depuis les positions, légèrement lissée.
        // Un saut de la main (suivi perdu puis retrouvé) est ignoré avant le lissage, sinon il passerait en partie.
        if (vitesseCalculee.magnitude > vitesseMainMax) return Vector3.zero;
        main.vitesseCalculee = Vector3.Lerp(main.vitesseCalculee, vitesseCalculee, 1f - Mathf.Exp(-dt / 0.03f));

        // Geste de la main par rapport au corps, sans la marche dans la pièce (repère du suivi → monde).
        Vector3 vLocale = VitesseManetteDisponible(main) ? main.vitesseManette.ReadValue<Vector3>() : main.vitesseCalculee;
        Vector3 h = repere.TransformVector(vLocale - vitesseTeteLissee);
        float s = h.magnitude;
        if (s > vitesseMainMax || s < 1e-3f) return Vector3.zero;

        float niveau = eau.GetWaterLevel(point);
        float dansLEau = Mathf.Clamp01((niveau - point.y) / 0.08f + 0.5f);
        Remous(point, h * dt, niveau, dt);
        if (dansLEau <= 0f) return Vector3.zero;

        Vector3 dirMain = h / s;
        var interacteur = main.virtuelle != null ? main.virtuelle.Interacteur : null;
        bool tient = interacteur != null && interacteur.hasSelection;
        bool prendre = !tient && main.virtuelle != null && main.virtuelle.Grip > 0.5f; // main libre fermée

        float facteur = tient ? facteurObjetTenu : 1f;
        // Retour des bras : la main revient dans le sens où l'on avance déjà.
        float vCorps = vitesse.magnitude;
        if (!prendre && vCorps > 0.25f && Vector3.Dot(dirMain, vitesse / vCorps) > 0.3f) facteur *= facteurRetour;
        // Main libre ouverte : une main de profil pousse un peu moins (sans que l'angle décide de tout).
        if (!tient && !prendre)
        {
            Vector3 n = main.paume != null ? -main.paume.up : -main.suivi.up;
            facteur *= 1f - influencePaume * (1f - Mathf.Abs(Vector3.Dot(dirMain, n)));
        }

        float rampe = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(seuilMain.x, seuilMain.y, s));
        Vector3 f = -gainMain * facteur * rampe * dansLEau * Mathf.Pow(s, exposantMain) * dirMain;

        // On sent l'eau résister dans la manette.
        float intensite = Mathf.Clamp01(f.magnitude / forcePourVibrationMax) * vibrationMax;
        if (intensite > 0.03f && Time.time >= main.prochaineVibration && main.virtuelle != null)
        {
            Haptique.Vibrer(interacteur, intensite, 0.06f);
            main.prochaineVibration = Time.time + 0.05f;
        }
        return f;
    }

    // Vitesse fournie par le casque : seulement avec un vrai casque (pas dans l'éditeur sans casque ni dans les tests).
    static bool VitesseManetteDisponible(Main main)
    {
        InputDevice appareil = main.vitesseManette?.activeControl?.device;
        return appareil != null && XRSettings.isDeviceActive && !appareil.name.Contains("Simulated");
    }

    // Une main qui traverse la surface soulève l'eau devant elle (vaguelettes de RemousEau).
    void Remous(Vector3 position, Vector3 deplacement, float niveau, float dt)
    {
        deplacement.y = 0f;
        float distance = deplacement.magnitude;
        float ecart = Mathf.Abs(position.y - niveau);
        if (distance < 0.1f * dt || distance > 1f || ecart > 0.35f) return;
        Vector3 direction = deplacement / distance;
        float hauteur = distance * puissanceRemous * (1f - ecart / 0.35f);
        RemousEau.Ajouter(position + direction * 0.05f, hauteur, 0.05f);
        RemousEau.Ajouter(position - direction * 0.05f, -hauteur, 0.05f);
    }

    // ---------- Orientation (joystick droit) ----------

    void Orienter(float dt)
    {
        Vector2 d = MenuPause.EstOuvert || !joystickOrientation ? Vector2.zero : orientation.ReadValue<Vector2>();
        if (joystickDroitSimule != Vector2.zero) d = joystickDroitSimule;

        // Haut/bas : tout le corps tourne autour des yeux, avec une montée en vitesse douce (confort).
        float cible = Mathf.Abs(d.y) > 0.15f ? d.y * vitesseTangage : 0f;
        vitesseTangageActuelle = Mathf.MoveTowards(vitesseTangageActuelle, cible, vitesseTangage * 4f * dt);
        if (Mathf.Abs(vitesseTangageActuelle) > 0.01f)
        {
            float angle = vitesseTangageActuelle * dt; // > 0 : vers le haut
            Vector3 axe = Vector3.Cross(Vector3.up, cam.forward);
            if (axe.sqrMagnitude < 1e-4f) axe = cam.right;
            axe.Normalize();
            // Ne pas dépasser l'inclinaison maximale du corps.
            Quaternion essai = Quaternion.AngleAxis(-angle, axe) * origine.transform.rotation;
            if (Vector3.Angle(essai * Vector3.up, Vector3.up) <= tangageMax)
                origine.transform.RotateAround(cam.position, axe, -angle);
            else vitesseTangageActuelle = 0f;
        }

        // Gauche/droite : demi-tours par crans autour de la verticale.
        if (Mathf.Abs(d.x) < 0.4f) cranArme = true;
        else if (cranArme && Mathf.Abs(d.x) > 0.75f)
        {
            cranArme = false;
            origine.transform.RotateAround(cam.position, Vector3.up, Mathf.Sign(d.x) * angleCran);
            foreach (var m in mains) m.pret = false;
        }
    }

    void Redresser()
    {
        Quaternion r = Quaternion.FromToRotation(origine.transform.up, Vector3.up);
        r.ToAngleAxis(out float angle, out Vector3 axe);
        if (angle > 0.01f && !float.IsInfinity(axe.x)) origine.transform.RotateAround(cam.position, axe, angle);
        vitesseTangageActuelle = 0f;
    }

    // ---------- Entrée et sortie de l'eau ----------

    void Changer(bool entrer)
    {
        nage = entrer;
        if (entrer)
        {
            // On garde l'élan du saut, freiné par le choc avec la surface.
            vitesse = corps != null && corps.enabled ? corps.velocity : Vector3.zero;
            if (vitesse.y < 0f) vitesse.y *= conservationImpact;
            if (corps != null) corps.enabled = false;
            if (gravite != null) { graviteInitiale = gravite.useGravity; gravite.useGravity = false; gravite.enabled = false; }
            teteLocaleLissee = repere.InverseTransformPoint(cam.position);
            surfaceLissee = eau.GetWaterLevel(cam.position);
        }
        else
        {
            Redresser();
            if (corps != null) corps.enabled = true;
            if (gravite != null) { gravite.enabled = true; gravite.useGravity = graviteInitiale; gravite.ResetFallForce(); }
            vitesse = Vector3.zero;
        }
        foreach (var m in mains) m.pret = false;
    }

    // ---------- Déplacement avec collisions ----------

    void Deplacer(Vector3 mouvement)
    {
        for (int essai = 0; essai < 3 && mouvement.sqrMagnitude > 1e-10f; essai++)
        {
            Vector3 haut = cam.position, bas = haut - origine.transform.up * longueurTorse;
            float distance = mouvement.magnitude;
            Vector3 dir = mouvement / distance;
            int n = Physics.CapsuleCastNonAlloc(haut, bas, rayonCorps, dir, touches, distance + 0.02f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float plusPres = float.PositiveInfinity;
            Vector3 normale = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var t = touches[i];
                if (t.distance <= 0f || Ignore(t.collider)) continue; // 0 : déjà en contact, réglé par Degager
                if (t.distance < plusPres) { plusPres = t.distance; normale = t.normal; }
            }
            if (float.IsPositiveInfinity(plusPres))
            {
                origine.transform.position += mouvement;
                break;
            }
            float avance = Mathf.Max(0f, plusPres - 0.02f);
            origine.transform.position += dir * avance;
            // On glisse le long de l'obstacle et on perd la vitesse qui allait dedans.
            if (Vector3.Dot(vitesse, normale) < 0f) vitesse -= Vector3.Dot(vitesse, normale) * normale;
            mouvement = Vector3.ProjectOnPlane(mouvement - dir * avance, normale);
        }
        Degager();
    }

    // Sort le corps d'un obstacle qu'il chevauche (coque qui bouge avec la houle, fond).
    void Degager()
    {
        Vector3 haut = cam.position, bas = haut - origine.transform.up * longueurTorse;
        capsule.transform.position = (haut + bas) * 0.5f;
        capsule.transform.up = (haut - bas).normalized;
        capsule.height = longueurTorse + 2f * rayonCorps;
        capsule.radius = rayonCorps;
        int n = Physics.OverlapCapsuleNonAlloc(haut, bas, rayonCorps, chevauchements, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = chevauchements[i];
            if (Ignore(c)) continue;
            if (Physics.ComputePenetration(capsule, capsule.transform.position, capsule.transform.rotation,
                    c, c.transform.position, c.transform.rotation, out Vector3 direction, out float profondeur))
            {
                origine.transform.position += direction * profondeur;
                if (Vector3.Dot(vitesse, direction) < 0f) vitesse -= Vector3.Dot(vitesse, direction) * direction;
            }
        }
    }

    // Le corps ne heurte pas les poissons, les objets à ramasser, ni le joueur lui-même.
    bool Ignore(Collider c)
    {
        if (ignores.TryGetValue(c, out bool ignore)) return ignore;
        ignore = c.isTrigger || c.transform.IsChildOf(origine.transform) ||
                 c.GetComponentInParent<Poisson>() != null || c.GetComponentInParent<XRGrabInteractable>() != null;
        ignores[c] = ignore;
        return ignore;
    }

    // Sur le pont aussi, le CharacterController passe à travers les poissons (seules les mains les touchent).
    void IgnorerPoissons()
    {
        if (corps == null || generateurs == null || Time.time < prochainTriPoissons) return;
        prochainTriPoissons = Time.time + 0.5f;
        foreach (var generateur in generateurs)
        foreach (var p in generateur.PoissonsActifs)
        {
            if (p == null || !poissonsTraites.Add(p)) continue; // chaque poisson une seule fois (centaines de poissons)
            foreach (var c in p.GetComponentsInChildren<Collider>(true))
                if (poissonsIgnores.Add(c)) Physics.IgnoreCollision(corps, c, true);
        }
    }

    static Transform TrouverEnfant(Transform parent, string nom)
    {
        if (parent == null) return null;
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == nom) return t;
        return null;
    }
}
