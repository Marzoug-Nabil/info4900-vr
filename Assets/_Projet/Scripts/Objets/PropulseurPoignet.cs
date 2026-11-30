using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Propulseur de poignet (main gauche) : dans l'eau, garder le bouton X de la manette gauche (bouton du bas,
/// l'équivalent du A de la manette droite) propulse le joueur dans la direction où pointe la manette gauche,
/// comme un petit jet. Ne marche que dans l'eau (NageFluide). Touche F au clavier (tests sur PC).
/// Vitesse : 2,7 m/s, puis 50 % de plus (4,05 m/s) une fois la bouteille d'oxygène achetée.
///  - On dirige le jet en pointant la main ailleurs (vers le bas pour plonger). Relâcher le bouton coupe le jet ; on garde l'élan.
///  - Petites bulles qui partent vers l'arrière et vers le bas (loin des yeux), son simple généré par le code,
///    légère vibration de la manette.
/// Le prefab se crée avec Outils → Noah → Créer propulseur de poignet. À mettre dans le XR Origin : au lancement,
/// son visuel (modèle, bulles, son) se fixe tout seul sur le poignet de la main gauche (MainVirtuelle). La logique reste
/// sur cet objet, toujours actif, même quand XRI cache la manette.
/// </summary>
public class PropulseurPoignet : MonoBehaviour
{
    [Header("Poussée")]
    [Tooltip("Vitesse atteinte sans la bouteille d'oxygène (m/s). La marche est à 2,5 m/s.")]
    public float vitesseMax = 2.7f;
    [Tooltip("Multiplicateur de vitesse une fois la bouteille d'oxygène achetée (BouteilleOxygene.Equipee).")]
    public float bonusBouteille = 1.5f;
    [Tooltip("Accélération (m/s²).")]
    public float acceleration = 7f;
    [Tooltip("Temps pour démarrer, puis pour s'arrêter (s).")]
    public Vector2 tempsMonteeDescente = new Vector2(0.35f, 0.2f);
    [Tooltip("Lissage de la direction (s) : évite les à-coups quand la main tremble.")]
    public float lissageDirection = 0.1f;

    [Header("Place sur le poignet (repère du poignet : Z = vers les doigts, Y = dos de la main)")]
    public Vector3 decalage = new Vector3(0f, 0.03f, -0.045f);

    [Header("Effets")]
    [Tooltip("Modèle, bulles et son : déplacé sur le poignet gauche au lancement.")]
    public Transform visuel;
    public ParticleSystem bulles;
    public float bullesParSeconde = 40f;
    public Renderer lumiere;
    [ColorUsage(false, true)] public Color couleurLumiere = new Color(0.2f, 0.9f, 1.4f);
    public AudioSource son;
    [Range(0f, 1f)] public float volume = 0.45f;
    [Range(0f, 1f)] public float vibration = 0.12f;

    /// Vitesse atteinte en ce moment (m/s) : plus rapide avec la bouteille d'oxygène.
    public float VitesseActuelle => vitesseMax * (BouteilleOxygene.Equipee ? bonusBouteille : 1f);
    /// Puissance actuelle (0 = éteint, 1 = pleine poussée).
    public float Puissance { get; private set; }
    /// Tests automatiques : bouton considéré comme appuyé, main pointée dans cette direction (monde), quand elle n'est pas nulle.
    [System.NonSerialized] public Vector3 directionSimulee;

    XROrigin origine;
    Transform cam;
    MainVirtuelle mainGauche;
    Transform manette;
    InputAction bouton;
    Vector3 direction;
    float prochaineVibration;
    MaterialPropertyBlock bloc;
    static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

    void Start()
    {
        origine = FindAnyObjectByType<XROrigin>();
        if (origine == null) { enabled = false; return; }
        cam = origine.Camera.transform;
        foreach (var m in origine.GetComponentsInChildren<MainVirtuelle>(true))
            if (m.cote == MainVirtuelle.Cote.Gauche) mainGauche = m;
        if (mainGauche == null) { enabled = false; return; }
        // La main virtuelle est un enfant de « Left Controller » : son parent suit la manette (direction pointée).
        manette = mainGauche.transform.parent != null ? mainGauche.transform.parent : mainGauche.transform;
        FixerAuPoignet();

        // Les bulles bougent avec le joueur : il ne les traverse pas en avançant.
        if (bulles != null)
        {
            var principal = bulles.main;
            principal.simulationSpace = ParticleSystemSimulationSpace.Custom;
            principal.customSimulationSpace = origine.transform;
            var emission = bulles.emission;
            emission.rateOverTime = 0f;
            bulles.Play();
        }
        if (son != null)
        {
            son.clip = CreerSon();
            son.loop = true;
            son.volume = 0f;
        }
        bloc = new MaterialPropertyBlock();
        direction = cam.forward;
        AppliquerEffets();
    }

    void OnEnable()
    {
        if (bouton == null)
        {
            bouton = new InputAction("Propulseur", InputActionType.Button);
            bouton.AddBinding("<XRController>{LeftHand}/{PrimaryButton}"); // X (manette gauche)
            bouton.AddBinding("<Keyboard>/f");
        }
        bouton.Enable();
    }

    void OnDisable() => bouton?.Disable();
    void OnDestroy() => bouton?.Dispose();

    // Visuel sur le dos du poignet de la main gauche (os L_Wrist du modèle XR Hands), sinon sur la manette.
    void FixerAuPoignet()
    {
        if (visuel == null) return;
        Transform poignet = null;
        if (mainGauche.modele != null)
            foreach (var t in mainGauche.modele.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("Wrist")) { poignet = t; break; }
        if (poignet == null) poignet = mainGauche.transform;
        visuel.SetPositionAndRotation(
            poignet.position + poignet.right * decalage.x + poignet.up * decalage.y + poignet.forward * decalage.z,
            Quaternion.LookRotation(poignet.forward, poignet.up));
        visuel.SetParent(poignet, true);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // menu pause
        var nage = NageFluide.Actif;
        bool dansLEau = nage != null && nage.EnTrainDeNager && !MenuPause.EstOuvert;

        bool simule = directionSimulee != Vector3.zero;
        bool actif = dansLEau && (simule || (bouton != null && bouton.IsPressed()));
        if (actif)
        {
            Vector3 visee = simule ? directionSimulee.normalized : manette.forward;
            // Au démarrage, part directement dans la direction pointée ; ensuite, suit la main en douceur.
            direction = Puissance <= 0f ? visee
                : Vector3.Slerp(direction, visee, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lissageDirection))).normalized;
        }
        float temps = actif ? tempsMonteeDescente.x : tempsMonteeDescente.y;
        Puissance = Mathf.MoveTowards(Puissance, actif ? 1f : 0f, dt / Mathf.Max(0.01f, temps));
        if (!dansLEau) Puissance = 0f;

        if (Puissance > 0f)
            nage.Propulser(direction * VitesseActuelle * Puissance, acceleration * Puissance, Puissance);
        AppliquerEffets();
    }

    void AppliquerEffets()
    {
        float p = Puissance;
        if (bulles != null)
        {
            var emission = bulles.emission;
            emission.rateOverTime = p * bullesParSeconde;
        }
        if (lumiere != null && bloc != null)
        {
            lumiere.GetPropertyBlock(bloc);
            bloc.SetColor(IdEmission, couleurLumiere * Mathf.Lerp(0.15f, 1.6f, p));
            lumiere.SetPropertyBlock(bloc);
        }
        if (son != null && son.isActiveAndEnabled)
        {
            son.volume = volume * p;
            son.pitch = 0.85f + 0.35f * p;
            if (p > 0.01f && !son.isPlaying) son.Play();
            else if (p <= 0.01f && son.isPlaying) son.Stop();
        }
        if (p > 0.05f && Time.time >= prochaineVibration)
        {
            Haptique.Vibrer(mainGauche.Interacteur, vibration * p, 0.1f);
            prochaineVibration = Time.time + 0.1f;
        }
    }

    // Son du jet, généré par le code (aucun fichier) : souffle grave, ronronnement et petites bulles.
    // Deux secondes qui bouclent sans coupure (fondu entre la fin et le début).
    static AudioClip CreerSon()
    {
        const int frequence = 44100, longueur = frequence * 2, fondu = frequence / 5;
        var echantillons = new float[longueur + fondu];
        var hasard = new System.Random(7);
        float bruit1 = 0f, bruit2 = 0f, bulle = 0f, phaseBulle = 0f, freqBulle = 0f;
        for (int i = 0; i < echantillons.Length; i++)
        {
            float t = i / (float)frequence;
            float blanc = (float)(hasard.NextDouble() * 2.0 - 1.0);
            bruit1 += (blanc - bruit1) * 0.08f;   // souffle filtré
            bruit2 += (bruit1 - bruit2) * 0.2f;
            float ronron = Mathf.Sin(2f * Mathf.PI * 72f * t) * 0.18f + Mathf.Sin(2f * Mathf.PI * 144f * t) * 0.06f;
            // Petite bulle de temps en temps : un « bloup » qui monte en fréquence et s'éteint vite.
            if (bulle < 0.01f && hasard.NextDouble() < 0.0006) { bulle = 1f; freqBulle = 350f + (float)hasard.NextDouble() * 500f; }
            phaseBulle += 2f * Mathf.PI * freqBulle / frequence;
            freqBulle *= 1.00012f;
            bulle *= 0.9993f;
            echantillons[i] = bruit2 * 2.2f + ronron + Mathf.Sin(phaseBulle) * bulle * 0.12f;
        }
        var donnees = new float[longueur];
        float max = 1e-4f;
        for (int i = 0; i < longueur; i++)
        {
            float x = echantillons[i];
            if (i < fondu) { float a = i / (float)fondu; x = x * a + echantillons[longueur + i] * (1f - a); }
            donnees[i] = x;
            max = Mathf.Max(max, Mathf.Abs(x));
        }
        for (int i = 0; i < longueur; i++) donnees[i] *= 0.8f / max;
        var clip = AudioClip.Create("Propulseur", longueur, 1, frequence, false);
        clip.SetData(donnees, 0);
        return clip;
    }
}
