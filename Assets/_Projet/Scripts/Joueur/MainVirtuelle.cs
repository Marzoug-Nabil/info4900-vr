using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Main virtuelle qui remplace la manette. Placée sur un enfant de « Left/Right Controller » du XR Origin.
/// - Les objets attrapés viennent dans la paume : l'interactor de la manette suit le repère « PriseMain »,
///   placé dans la paume du modèle.
/// - Main libre : les doigts suivent les boutons (grip → majeur/annulaire/auriculaire, gâchette → index,
///   pouce posé sur un bouton → pouce).
/// - Objet tenu avec un <see cref="PoseMain"/> : les doigts prennent la pose de l'objet.
/// Le pliage est fait par le code (rotation des os du modèle XR Hands), sans animation.
/// </summary>
public class MainVirtuelle : MonoBehaviour
{
    public enum Cote { Gauche, Droite }

    public Cote cote = Cote.Droite;
    [Tooltip("Modèle 3D de la main (os nommés comme XR Hands : R_Wrist, R_Palm, R_IndexProximal, ...).")]
    public Transform modele;

    [Header("Position du poignet par rapport à la manette (modifiable en direct en mode Play)")]
    public Vector3 decalagePosition;
    public Vector3 decalageRotation;

    [Header("Pliage maximal (degrés) : 1er, 2e, 3e os")]
    public Vector3 pliageDoigts = new Vector3(70f, 90f, 60f);
    public Vector3 pliagePouce = new Vector3(20f, 35f, 45f);

    [Header("Main libre")]
    [Range(0f, 1f)] public float indexToucheGachette = 0.25f;
    [Range(0f, 1f)] public float poucePendantGrip = 0.6f;
    public float vitesse = 15f;

    /// Centre de la prise, dans le repère de l'os de la paume (vers la paume et un peu vers les doigts).
    public static readonly Vector3 CentrePrise = new Vector3(0f, -0.035f, 0.015f);

    /// Doigts dans l'ordre utilisé partout : pouce, index, majeur, annulaire, auriculaire.
    static readonly string[] Doigts = { "Thumb", "Index", "Middle", "Ring", "Little" };
    static readonly string[] OsPouce = { "Metacarpal", "Proximal", "Distal" };
    static readonly string[] OsDoigt = { "Proximal", "Intermediate", "Distal" };

    Transform poignet, priseMain;
    readonly Transform[,] os = new Transform[5, 3];
    readonly Quaternion[,] repos = new Quaternion[5, 3];
    readonly float[] pliage = new float[5];
    readonly float[] cible = new float[5];

    IXRSelectInteractor interacteur;
    Transform dernierRepere;
    float poidsRepere;
    InputAction grip, gachette, toucheGachette, touchePouce;

    /// Grip de la manette (0 = main ouverte, 1 = poing fermé). Sert aussi à la nage : un poing pousse moins l'eau.
    public float Grip => grip != null && grip.enabled ? grip.ReadValue<float>() : 0f;
    /// Interactor de cette main (pour la faire vibrer).
    public IXRSelectInteractor Interacteur => interacteur;

    /// Position du poignet par défaut, dans le repère de la manette (paume vers l'intérieur).
    public static void PoseParDefaut(Cote cote, out Vector3 position, out Quaternion rotation)
    {
        float s = cote == Cote.Gauche ? -1f : 1f;
        position = new Vector3(0.03f * s, 0.06f, -0.035f);
        rotation = Quaternion.LookRotation(new Vector3(0f, -0.85f, 0.5f), Vector3.right * s);
    }

    /// Rotation du repère de prise dans l'os de la paume : Z = côté du pouce (axe de la poignée), Y = dos de la main.
    /// Avec « inverser », tourne de 180° autour de la poignée (main gauche pour l'arc et la flèche).
    public static Quaternion RotationPrise(Cote cote, bool inverser)
    {
        // XR Hands : Z de la paume = vers les doigts, Y = dos de la main ; le pouce est à -X (droite) ou +X (gauche).
        var rotation = Quaternion.LookRotation(cote == Cote.Droite ? Vector3.left : Vector3.right, Vector3.up);
        return inverser ? rotation * Quaternion.AngleAxis(180f, Vector3.forward) : rotation;
    }

    void Awake()
    {
        poignet = TrouverOs(modele, cote, "Wrist");
        for (int d = 0; d < 5; d++)
            for (int i = 0; i < 3; i++)
            {
                os[d, i] = TrouverOs(modele, cote, Doigts[d] + (d == 0 ? OsPouce[i] : OsDoigt[i]));
                repos[d, i] = os[d, i] != null ? os[d, i].localRotation : Quaternion.identity;
            }

        // Repère de prise dans la paume : c'est là que les objets attrapés se placent.
        var paume = TrouverOs(modele, cote, "Palm");
        priseMain = new GameObject("PriseMain").transform;
        priseMain.SetParent(paume != null ? paume : modele, false);
        priseMain.localPosition = CentrePrise;
        priseMain.localRotation = RotationPrise(cote, false);

        if (transform.parent != null)
        {
            interacteur = transform.parent.GetComponentInChildren<NearFarInteractor>(true);
            if (interacteur == null) interacteur = transform.parent.GetComponentInChildren<XRDirectInteractor>(true);
        }

        string main = cote == Cote.Gauche ? "LeftHand" : "RightHand";
        grip = Action(main, InputActionType.Value, "Grip");
        gachette = Action(main, InputActionType.Value, "Trigger");
        toucheGachette = Action(main, InputActionType.Button, "TriggerTouch");
        touchePouce = Action(main, InputActionType.Button, "PrimaryTouch", "SecondaryTouch", "Primary2DAxisTouch", "ThumbrestTouch");
    }

    void Start()
    {
        // L'interactor suit la paume : les objets attrapés (même de loin) viennent dans la main.
        if (interacteur is NearFarInteractor nearFar && nearFar.interactionAttachController != null)
            nearFar.interactionAttachController.transformToFollow = priseMain;
        else if (interacteur is XRBaseInteractor autre)
            autre.attachTransform = priseMain;
    }

    void OnEnable() { grip?.Enable(); gachette?.Enable(); toucheGachette?.Enable(); touchePouce?.Enable(); }
    void OnDisable() { grip?.Disable(); gachette?.Disable(); toucheGachette?.Disable(); touchePouce?.Disable(); }
    void OnDestroy() { grip?.Dispose(); gachette?.Dispose(); toucheGachette?.Dispose(); touchePouce?.Dispose(); }

    void LateUpdate()
    {
        Recaler();
        float k = 1f - Mathf.Exp(-vitesse * Time.deltaTime);

        var pose = ObjetTenu();
        var repere = pose != null ? pose.Repere(cote) : null;

        // Main collée à un repère (ex. poignée de la manivelle), avec un fondu à l'entrée et à la sortie.
        if (repere != null) dernierRepere = repere;
        poidsRepere = Mathf.Lerp(poidsRepere, repere != null ? 1f : 0f, k);
        priseMain.localRotation = RotationPrise(cote, false);
        if (dernierRepere != null && poidsRepere > 0.001f)
        {
            Vector3 position = modele.position;
            Quaternion rotation = modele.rotation;
            Caler(modele, priseMain, dernierRepere.position, dernierRepere.rotation);
            modele.SetPositionAndRotation(Vector3.Lerp(position, modele.position, poidsRepere),
                Quaternion.Slerp(rotation, modele.rotation, poidsRepere));
        }

        // Objets tenus dans la paume : pour la main gauche, certains sont tournés de 180° (arc, flèche, canne).
        if (repere == null)
            priseMain.localRotation = RotationPrise(cote, pose != null && pose.inverserMainGauche && cote == Cote.Gauche);

        float t = gachette.ReadValue<float>();
        if (pose != null)
        {
            pose.Pliages(t, cible);
        }
        else
        {
            float g = grip.ReadValue<float>();
            cible[0] = touchePouce.IsPressed() ? 1f : g * poucePendantGrip;
            cible[1] = Mathf.Max(t, toucheGachette.IsPressed() ? indexToucheGachette : 0f);
            cible[2] = cible[3] = cible[4] = g;
        }

        for (int d = 0; d < 5; d++)
        {
            pliage[d] = Mathf.Lerp(pliage[d], cible[d], k);
            Vector3 angles = d == 0 ? pliagePouce : pliageDoigts;
            for (int i = 0; i < 3; i++)
                if (os[d, i] != null)
                    os[d, i].localRotation = repos[d, i] * Quaternion.AngleAxis(angles[i] * pliage[d], Vector3.right);
        }
    }

    PoseMain ObjetTenu()
    {
        if (interacteur == null || !interacteur.hasSelection) return null;
        var objet = interacteur.interactablesSelected[0] as Component;
        return objet != null ? objet.GetComponent<PoseMain>() : null;
    }

    /// Place la main sur la manette.
    public void Recaler()
    {
        if (poignet == null) poignet = TrouverOs(modele, cote, "Wrist");
        Caler(modele, poignet, transform.TransformPoint(decalagePosition), transform.rotation * Quaternion.Euler(decalageRotation));
    }

    // ---------- Outils partagés avec l'aperçu de l'éditeur ----------

    /// Déplace le modèle pour qu'un de ses os (ou repère enfant) arrive à la position et la rotation voulues.
    public static void Caler(Transform modele, Transform repere, Vector3 position, Quaternion rotation)
    {
        if (modele == null || repere == null) return;
        Quaternion repereDansModele = Quaternion.Inverse(modele.rotation) * repere.rotation;
        modele.rotation = rotation * Quaternion.Inverse(repereDansModele);
        modele.position += position - repere.position;
    }

    /// Plie les doigts d'un modèle encore au repos (aperçu dans l'éditeur).
    /// Dans XR Hands, l'axe X local de chaque os est l'axe de flexion : tourner en +X plie vers la paume.
    public static void PlierModele(Transform modele, Cote cote, float[] pliages, Vector3 anglesDoigts, Vector3 anglesPouce)
    {
        for (int d = 0; d < 5; d++)
            for (int i = 0; i < 3; i++)
            {
                var o = TrouverOs(modele, cote, Doigts[d] + (d == 0 ? OsPouce[i] : OsDoigt[i]));
                if (o != null)
                    o.localRotation *= Quaternion.AngleAxis((d == 0 ? anglesPouce : anglesDoigts)[i] * pliages[d], Vector3.right);
            }
    }

    public static Transform TrouverOs(Transform modele, Cote cote, string nom)
    {
        if (modele == null) return null;
        string complet = (cote == Cote.Gauche ? "L_" : "R_") + nom;
        foreach (var t in modele.GetComponentsInChildren<Transform>(true))
            if (t.name == complet) return t;
        return null;
    }

    static InputAction Action(string main, InputActionType type, params string[] usages)
    {
        var action = new InputAction(type: type, expectedControlType: type == InputActionType.Value ? "Axis" : "Button");
        foreach (var usage in usages)
            action.AddBinding($"<XRController>{{{main}}}/{{{usage}}}");
        return action;
    }
}
