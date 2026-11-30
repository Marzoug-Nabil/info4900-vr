using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lampe de plongée au poignet (le même que la montre : droit pour un droitier, gauche pour un gaucher), donnée avec
/// la bouteille d'oxygène (BouteilleOxygene.Equipee). Elle éclaire là où pointe la main.
/// - S'allume toute seule à plus de 5 m de profondeur, s'éteint en remontant à la surface.
/// - Bouton B (main droite) ou Y (main gauche) : allumer ou éteindre à la main.
/// - Éclaire les poissons et le bateau (vraie lumière URP) et le fond marin (shaders du fond : variables globales _Lampe*).
/// Ajoutée toute seule au XR Origin par la montre (Installer).
/// </summary>
public class LampePoche : MonoBehaviour
{
    public float portee = 18f;
    [Range(10f, 90f)] public float angle = 55f;
    public float intensite = 4f;
    public Color couleur = new Color(1f, 0.95f, 0.85f);
    [Tooltip("Profondeur (m) où elle s'allume toute seule.")]
    public float profondeurAuto = 5f;
    [Tooltip("Place sur le poignet (repère de l'os : Z = vers les doigts, Y = dos de la main, X = côté du pouce pour la main gauche).")]
    public Vector3 decalage = new Vector3(0.02f, 0.03f, 0.05f);

    static readonly int IdPosition = Shader.PropertyToID("_LampePosition");
    static readonly int IdDirection = Shader.PropertyToID("_LampeDirection");
    static readonly int IdParams = Shader.PropertyToID("_LampeParams");
    static readonly int IdCouleur = Shader.PropertyToID("_LampeCouleur");

    Transform corps;       // boîtier visible + lumière, fixé au poignet
    Light lumiere;
    Transform poignet;
    MainVirtuelle main;
    WaterVolume eau;
    Transform cam;
    InputAction boutonGauche, boutonDroit;
    bool manuel, allumeeManuel, allumee;

    public bool Allumee => allumee;

    public static void Installer()
    {
        if (FindAnyObjectByType<LampePoche>() != null) return;
        var origine = FindAnyObjectByType<XROrigin>();
        if (origine == null) return;
        var go = new GameObject("LampePoche");
        go.transform.SetParent(origine.transform, false);
        go.AddComponent<LampePoche>();
    }

    void Start()
    {
        eau = FindAnyObjectByType<WaterVolume>();
        var origine = FindAnyObjectByType<XROrigin>();
        cam = origine != null ? origine.Camera.transform : Camera.main != null ? Camera.main.transform : null;
        CreerCorps();
        Lateralite.Installer();
        Lateralite.Change += ChoisirPoignet;
        ChoisirPoignet();
    }

    void OnEnable()
    {
        if (boutonGauche == null)
        {
            boutonGauche = new InputAction("LampeGauche", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
            boutonDroit = new InputAction("LampeDroite", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");
            boutonDroit.AddBinding("<Keyboard>/l");
        }
        boutonGauche.Enable();
        boutonDroit.Enable();
    }

    void OnDisable()
    {
        boutonGauche?.Disable();
        boutonDroit?.Disable();
        Shader.SetGlobalVector(IdPosition, Vector4.zero);
    }

    void OnDestroy()
    {
        Lateralite.Change -= ChoisirPoignet;
        boutonGauche?.Dispose();
        boutonDroit?.Dispose();
    }

    // Petit boîtier noir avec une lentille qui brille, et la lumière (spot) devant.
    void CreerCorps()
    {
        corps = new GameObject("Lampe").transform;
        var boitier = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(boitier.GetComponent<Collider>());
        boitier.transform.SetParent(corps, false);
        boitier.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // axe du cylindre le long de Z
        boitier.transform.localScale = new Vector3(0.026f, 0.025f, 0.026f);
        var urp = Shader.Find("Universal Render Pipeline/Lit");
        var noir = new Material(urp) { color = new Color(0.08f, 0.08f, 0.09f) };
        boitier.GetComponent<Renderer>().sharedMaterial = noir;
        var lentille = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(lentille.GetComponent<Collider>());
        lentille.transform.SetParent(corps, false);
        lentille.transform.localPosition = new Vector3(0f, 0f, 0.026f);
        lentille.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        lentille.transform.localScale = new Vector3(0.022f, 0.002f, 0.022f);
        var verre = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.95f, 0.8f) };
        lentille.GetComponent<Renderer>().sharedMaterial = verre;
        foreach (var r in corps.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        lumiere = new GameObject("Faisceau").AddComponent<Light>();
        lumiere.transform.SetParent(corps, false);
        lumiere.transform.localPosition = new Vector3(0f, 0f, 0.03f);
        lumiere.type = LightType.Spot;
        lumiere.shadows = LightShadows.None;
        lumiere.renderMode = LightRenderMode.ForcePixel;
        lumiere.enabled = false;
        corps.gameObject.SetActive(false);
    }

    void ChoisirPoignet()
    {
        main = null;
        poignet = null;
        foreach (var m in FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (m.cote == Lateralite.CoteMontre) main = m;
        if (main != null) poignet = MainVirtuelle.TrouverOs(main.modele, main.cote, "Wrist");
        if (poignet == null) return;
        // Côté du pouce : +X pour la main gauche, -X pour la droite (XR Hands).
        float pouce = main.cote == MainVirtuelle.Cote.Gauche ? 1f : -1f;
        corps.SetParent(poignet, false);
        corps.localPosition = new Vector3(decalage.x * pouce, decalage.y, decalage.z);
        corps.localRotation = Quaternion.identity; // vers les doigts
    }

    void LateUpdate()
    {
        bool equipee = BouteilleOxygene.Equipee && poignet != null && main != null && main.gameObject.activeInHierarchy;
        if (corps.gameObject.activeSelf != equipee) corps.gameObject.SetActive(equipee);
        if (!equipee) { Eteindre(); return; }

        float profondeur = (eau != null && cam != null) ? eau.GetWaterLevel(cam.position) - cam.position.y : 0f;
        var bouton = main.cote == MainVirtuelle.Cote.Gauche ? boutonGauche : boutonDroit;
        if (bouton != null && bouton.WasPressedThisFrame())
        {
            manuel = true;
            allumeeManuel = !allumee;
            Haptique.Vibrer(main.Interacteur, 0.3f, 0.05f);
        }
        if (profondeur < 0.5f) manuel = false; // à la surface, la lampe repasse en automatique
        allumee = manuel ? allumeeManuel : profondeur > profondeurAuto;

        lumiere.enabled = allumee;
        lumiere.range = portee;
        lumiere.spotAngle = angle;
        lumiere.innerSpotAngle = angle * 0.6f;
        lumiere.intensity = intensite;
        lumiere.color = couleur;

        // Pour les shaders du fond marin (décor dessiné en instancing, sans lumières URP par objet).
        Transform l = lumiere.transform;
        float cosExt = Mathf.Cos(angle * 0.5f * Mathf.Deg2Rad), cosInt = Mathf.Cos(angle * 0.3f * Mathf.Deg2Rad);
        Shader.SetGlobalVector(IdPosition, new Vector4(l.position.x, l.position.y, l.position.z, allumee ? 1f : 0f));
        Shader.SetGlobalVector(IdDirection, l.forward);
        Shader.SetGlobalVector(IdParams, new Vector4(1f / (portee * portee), cosExt, 1f / Mathf.Max(0.001f, cosInt - cosExt), intensite * 1.6f));
        Shader.SetGlobalColor(IdCouleur, couleur.linear);
    }

    void Eteindre()
    {
        allumee = false;
        if (lumiere != null) lumiere.enabled = false;
        Shader.SetGlobalVector(IdPosition, Vector4.zero);
    }
}
