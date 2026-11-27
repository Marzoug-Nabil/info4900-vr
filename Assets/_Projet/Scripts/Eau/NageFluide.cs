using System.Collections.Generic;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;

/// <summary>
/// Nage par la physique des fluides (remplace NageJoueur + BrasseJoueur là où elle est activée).
/// Le joueur est un corps qui a une masse et une vitesse : il garde son élan, l'eau le freine.
///  - Flottaison d'Archimède : la poussée dépend de la part du corps sous l'eau. Le joueur flotte les yeux
///    juste hors de l'eau, oscille doucement et suit la houle avec un peu de retard, comme un vrai corps.
///  - Freinage de l'eau sur le corps : faible tête la première (on glisse), fort de côté ou à plat.
///  - Mains = pagaies : chaque main est une plaque qui pousse l'eau. La force dépend de la vitesse au carré
///    et de l'angle de la paume (plaque plane de Rayleigh) : une paume face au mouvement pousse fort, une main
///    de profil glisse, et une main inclinée « porte » comme une aile (godille). Un poing fermé pousse peu.
///    Bouger lentement ne fait presque rien : l'eau n'est pas un objet solide.
///  - Joystick gauche : battements de jambes (une force, pas une vitesse) dans la direction du regard.
///  - Joystick droit : haut/bas tourne tout le corps (on regarde vers le fond sans baisser la tête),
///    gauche/droite tourne par crans. On se redresse en sortant de l'eau.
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
    [Tooltip("Le corps est plus léger que l'eau de cette fraction (poumons pleins) : il remonte doucement.")]
    public float flottabiliteNette = 0.06f;
    [Tooltip("Freinage tête la première (Cd × surface, m²) : petit = longue glisse.")]
    public float traineeAxiale = 0.04f;
    [Tooltip("Freinage de côté ou à plat (Cd × surface, m²).")]
    public float traineeTravers = 0.45f;
    [Tooltip("Freinage en montant ou descendant tout droit, pieds ou tête les premiers (Cd × surface, m²).")]
    public float traineeVerticale = 0.1f;
    [Tooltip("Freinage aux petites vitesses (N par m/s) : on finit par s'arrêter.")]
    public float freinageLent = 15f;
    [Tooltip("Stabilité en surface (0 = rebondit longtemps, 1 = aucun rebond).")]
    [Range(0f, 1.5f)] public float amortissementSurface = 0.7f;

    [Header("Mains")]
    [Tooltip("Surface d'une main avec l'avant-bras (m²).")]
    public float surfaceMain = 0.05f;
    [Tooltip("Coefficient de poussée d'une paume face au mouvement.")]
    public float coefficientMain = 1.3f;
    [Tooltip("Surface d'un poing fermé par rapport à une main ouverte.")]
    [Range(0f, 1f)] public float surfacePoing = 0.35f;
    [Tooltip("Frottement de l'eau le long de la main.")]
    public float frottementMain = 0.05f;
    [Tooltip("Au-delà (m/s), le suivi de la manette a sauté : on ignore cette image.")]
    public float vitesseMainMax = 7f;

    [Header("Joystick gauche (battements de jambes)")]
    public float forceJambes = 85f;

    [Header("Joystick droit (orientation du corps)")]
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
    public float forcePourVibrationMax = 160f;
    [Range(0f, 1f)] public float vibrationMax = 0.3f;
    public float puissanceRemous = 0.25f;

    class Main
    {
        public MainVirtuelle virtuelle;
        public Transform suivi;   // manette (position du poignet)
        public Transform paume;   // repère PriseMain : -Y = paume
        public float signe;
        public Vector3 localPrecedente;
        public Vector3 mondePrecedente;
        public bool pret;
        public float prochaineVibration;
        public Vector3 derniereForce;
    }

    readonly List<Main> mains = new List<Main>();
    readonly Dictionary<Collider, bool> ignores = new Dictionary<Collider, bool>();
    readonly HashSet<Collider> poissonsIgnores = new HashSet<Collider>();
    readonly RaycastHit[] touches = new RaycastHit[16];
    readonly Collider[] chevauchements = new Collider[16];

    XROrigin origine;
    Transform cam;
    CharacterController corps;
    GravityProvider gravite;
    CapsuleCollider capsule;
    Collider zone;
    InputAction jambes, orientation;
    GenerateurPoissons generateur;

    Vector3 vitesse;
    bool nage, graviteInitiale, cranArme = true;
    float vitesseTangageActuelle, prochainTriPoissons;
    Vector3 tetePrecedente;

    /// Tests automatiques : remplace le joystick droit quand il n'est pas nul.
    [System.NonSerialized] public Vector2 joystickDroitSimule;

    public bool EnTrainDeNager => nage;
    public Vector3 Vitesse => vitesse;
    /// Inclinaison du corps par rapport à la verticale (degrés, 0 = debout).
    public float Inclinaison => origine == null ? 0f : Vector3.Angle(origine.transform.up, Vector3.up);

    /// Sortir de l'eau tout de suite (ex. l'échelle) : le corps se redresse avant d'être déplacé.
    public void SortirDeLEau()
    {
        if (nage) Changer(false);
    }
    /// Force totale des mains à la dernière image (N).
    public Vector3 ForceMains { get; private set; }

    void OnEnable() => Actif = this;
    void OnDisable()
    {
        if (Actif == this) Actif = null;
        if (nage) Changer(false);
        jambes?.Disable(); orientation?.Disable();
    }
    void OnDestroy() { jambes?.Dispose(); orientation?.Dispose(); }

    void Start()
    {
        origine = GetComponentInParent<XROrigin>();
        if (origine == null) { enabled = false; return; }
        cam = origine.Camera.transform;
        if (eau == null) eau = FindAnyObjectByType<WaterVolume>();
        zone = eau != null ? eau.GetComponent<Collider>() : null;
        corps = origine.GetComponent<CharacterController>();
        gravite = origine.GetComponentInChildren<GravityProvider>(true);
        generateur = FindAnyObjectByType<GenerateurPoissons>();

        // Les joysticks sont lus directement : les fournisseurs de déplacement XR sont coupés dans l'eau.
        jambes = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
        jambes.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        jambes.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        orientation = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
        orientation.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        orientation.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        jambes.Enable(); orientation.Enable();

        foreach (var v in origine.GetComponentsInChildren<MainVirtuelle>(true))
            mains.Add(new Main
            {
                virtuelle = v, suivi = v.transform,
                paume = TrouverEnfant(v.modele, "PriseMain"),
                signe = v.cote == MainVirtuelle.Cote.Gauche ? -1f : 1f
            });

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
            Simuler(dt, surface);
        }
        else foreach (var m in mains) m.pret = false;
        tetePrecedente = cam.position;
    }

    // ---------- Physique ----------

    void Simuler(float dt, float surface)
    {
        Vector3 tete = cam.position;
        float masseEffective = masse * (1f + masseAjoutee);
        Vector3 force = Vector3.zero;

        // Archimède : part du corps (colonne sous les yeux) qui est sous l'eau.
        float poids = masse * G;
        float immersion = Mathf.Clamp01((surface - (tete.y - hauteurCorps)) / hauteurCorps);
        force.y += poids * (1f + flottabiliteNette) * immersion - poids;

        // Stabilité près de l'équilibre (le corps se cale en surface) : amortisseur limité, qui ne freine pas un plongeon.
        float yEquilibre = surface - hauteurCorps + hauteurCorps / (1f + flottabiliteNette);
        float raideur = poids * (1f + flottabiliteNette) / hauteurCorps;
        float proche = Mathf.Clamp01(1f - Mathf.Abs(tete.y - yEquilibre) / 0.6f);
        float amortisseur = 2f * amortissementSurface * Mathf.Sqrt(raideur * masseEffective);
        force.y -= amortisseur * proche * Mathf.Clamp(vitesse.y, -0.5f, 0.5f);

        // Mains : pagaies dans l'eau.
        ForceMains = Vector3.zero;
        foreach (var main in mains) ForceMains += ForceMain(main, dt);
        force += ForceMains;

        // Battements de jambes.
        Vector2 j = MenuPause.EstOuvert ? Vector2.zero : jambes.ReadValue<Vector2>();
        if (j.sqrMagnitude > 0.01f)
            force += (cam.forward * j.y + cam.right * j.x) * forceJambes;

        vitesse += force / masseEffective * dt;

        // Freinage du corps (implicite, toujours stable) : quadratique selon la forme vue dans le sens du mouvement.
        float v = vitesse.magnitude;
        if (v > 1e-4f)
        {
            Vector3 dir = vitesse / v;
            // Monter ou descendre tout droit (plongeon) : forme verticale. Sinon, tête la première
            // (vers le regard ou le long du corps couché) on glisse ; de côté on freine fort.
            float vertical = dir.y * dir.y;
            float lelong = Mathf.Max(Mathf.Pow(Vector3.Dot(dir, cam.forward), 2f), Mathf.Pow(Vector3.Dot(dir, origine.transform.up), 2f));
            float axial = lelong * (1f - vertical);
            float cda = traineeVerticale * vertical + traineeAxiale * axial + traineeTravers * Mathf.Max(0f, 1f - vertical - axial);
            float k = (0.5f * RhoEau * cda * v + freinageLent) / masseEffective;
            vitesse /= 1f + k * dt;
        }

        Deplacer(vitesse * dt);
    }

    // Force de l'eau sur une main (N), appliquée au corps.
    Vector3 ForceMain(Main main, float dt)
    {
        Vector3 point = main.paume != null ? main.paume.position : main.suivi.position;
        // Mouvement de la main par rapport au corps (sans les rotations du joystick ni la marche dans la pièce),
        // plus le mouvement du corps dans l'eau : une main immobile freine un nageur qui glisse.
        Vector3 locale = origine.transform.InverseTransformPoint(point) - origine.transform.InverseTransformPoint(cam.position);
        Vector3 relative = origine.transform.TransformVector(locale - main.localPrecedente) / dt;
        bool pret = main.pret;
        main.localPrecedente = locale;
        main.pret = true;
        Vector3 deplacementMonde = point - main.mondePrecedente;
        main.mondePrecedente = point;
        main.derniereForce = Vector3.zero;
        if (!pret || relative.magnitude > vitesseMainMax) return Vector3.zero;

        float niveau = eau.GetWaterLevel(point);
        float dansLEau = Mathf.Clamp01((niveau - point.y) / 0.08f + 0.5f);
        Remous(point, deplacementMonde, niveau, dt);
        if (dansLEau <= 0f) return Vector3.zero;

        Vector3 u = relative + vitesse; // vitesse de la main dans l'eau
        float s = u.magnitude;
        if (s < 0.02f) return Vector3.zero;

        Vector3 n = main.paume != null ? -main.paume.up : -main.suivi.up;
        float un = Vector3.Dot(u, n);
        float sinA = Mathf.Abs(un) / s;
        // Plaque plane (Rayleigh) : Cn = 2π sinα / (4 + π sinα), ramené à coefficientMain à 90°.
        float cn = coefficientMain * (2f * Mathf.PI * sinA / (4f + Mathf.PI * sinA)) / 0.88f;
        float aire = surfaceMain * Mathf.Lerp(1f, surfacePoing, main.virtuelle != null ? main.virtuelle.Grip : 0f) * dansLEau;
        Vector3 normale = -Mathf.Sign(un) * 0.5f * RhoEau * aire * cn * s * s * n;
        Vector3 tangente = -0.5f * RhoEau * aire * frottementMain * s * (u - un * n);
        Vector3 f = normale + tangente;
        main.derniereForce = f;

        // On sent l'eau résister dans la manette.
        float intensite = Mathf.Clamp01(f.magnitude / forcePourVibrationMax) * vibrationMax;
        if (intensite > 0.03f && Time.time >= main.prochaineVibration && main.virtuelle != null)
        {
            Haptique.Vibrer(main.virtuelle.Interacteur, intensite, 0.06f);
            main.prochaineVibration = Time.time + 0.05f;
        }
        return f;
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
        Vector2 d = MenuPause.EstOuvert ? Vector2.zero : orientation.ReadValue<Vector2>();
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
            // On garde l'élan du saut.
            vitesse = corps != null && corps.enabled ? corps.velocity : Vector3.zero;
            if (corps != null) corps.enabled = false;
            if (gravite != null) { graviteInitiale = gravite.useGravity; gravite.useGravity = false; gravite.enabled = false; }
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
        if (corps == null || generateur == null || Time.time < prochainTriPoissons) return;
        prochainTriPoissons = Time.time + 0.5f;
        foreach (var p in generateur.PoissonsActifs)
        {
            if (p == null) continue;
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
