using System;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Clé du trésor, à vendre sur sa caisse comme la bouteille d'oxygène (2000 $). Le prix est affiché au-dessus,
/// en rouge tant que le joueur n'a pas assez d'argent : la clé ne peut alors pas être prise.
/// - On la prend : elle est payée et s'attache toute seule sur la hanche droite (comme le filet à gauche).
///   On la reprend quand on veut ; lâchée, elle y revient.
/// - Achetée, la montre change : le temps devient plus petit, en haut, et une flèche pointe vers le trésor (BoussoleTresor).
/// - Entrée dans la serrure du coffre (Tresor) : le trésor s'ouvre.
/// Achetee est statique, comme la bouteille ; elle est perdue quand on recharge la scène (ReinitialiserScene).
/// Le prefab se crée avec Outils → Noah → Trésor caché.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class CleTresor : MonoBehaviour
{
    [SerializeField] int prix = 2000;
    [Tooltip("Prix affiché au-dessus.")]
    [SerializeField] TextMeshPro texte;
    [SerializeField] Color couleurAchetable = Color.white;
    [SerializeField] Color couleurTropCher = new Color(1f, 0.25f, 0.2f);
    [Tooltip("Sur la hanche une fois achetée : position par rapport aux yeux, dans le sens du corps (m). x > 0 = à droite.")]
    [SerializeField] Vector3 decalage = new Vector3(0.25f, -0.6f, 0.05f);
    [Tooltip("Vitesse à laquelle la hanche suit la rotation de la tête (comme le filet).")]
    [SerializeField] float suiviRotation = 3f;
    [Tooltip("Rotation de la clé sur la hanche (pend, l'anneau en haut).")]
    [SerializeField] Vector3 rotationHanche = new Vector3(0f, 90f, 90f);
    [Tooltip("Bout de la clé (panneton) : c'est lui qui entre dans la serrure.")]
    [SerializeField] Transform bout;

    public static bool Achetee { get; private set; }
    public static event Action Change;
    public static CleTresor Instance { get; private set; }

    public int Prix => prix;
    public bool EstTenue => grab != null && grab.isSelected;
    public Vector3 Bout => bout != null ? bout.position : transform.position;

    XRGrabInteractable grab;
    Transform tete, rig;
    float cap;
    bool aAttacher; // vient d'être achetée : quitte la main pour la hanche

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { Achetee = false; Change = null; Instance = null; }

    /// Le joueur perd la clé (rechargement de la scène).
    public static void Retirer()
    {
        if (!Achetee) return;
        Achetee = false;
        Change?.Invoke();
    }

    void Awake()
    {
        Instance = this;
        grab = GetComponent<XRGrabInteractable>();
        grab.selectEntered.AddListener(Prise);
        grab.retainTransformParent = false; // lâchée, elle ne retourne pas sur la caisse du bateau
        grab.throwOnDetach = false;
    }

    void OnEnable() => Argent.Change += QuandArgentChange;
    void OnDisable() => Argent.Change -= QuandArgentChange;

    void Start()
    {
        var origine = FindFirstObjectByType<XROrigin>();
        tete = origine != null ? origine.Camera.transform : Camera.main != null ? Camera.main.transform : null;
        rig = origine != null ? origine.transform : null;
        if (tete != null) cap = CapTete();
        // La clé à la hanche ne doit ni bloquer ni pousser le joueur.
        if (origine != null)
            foreach (Collider joueur in origine.GetComponentsInChildren<Collider>(true))
                foreach (Collider moi in GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(joueur, moi);
        if (texte != null) texte.text = $"{prix} $";
        if (Achetee) SurLaHanche(); // déjà achetée (scène précédente)
        MettreAJour();
    }

    void QuandArgentChange(int solde, int variation) => MettreAJour();

    // En vente : rouge et impossible à prendre tant qu'on n'a pas assez d'argent.
    void MettreAJour()
    {
        if (Achetee) { grab.enabled = true; return; }
        bool achetable = Argent.Solde >= prix;
        if (texte != null) texte.color = achetable ? couleurAchetable : couleurTropCher;
        if (!grab.isSelected) grab.enabled = achetable;
    }

    void Prise(SelectEnterEventArgs args)
    {
        if (Achetee) return;
        if (!Argent.Depenser(prix))
        {
            if (grab.interactionManager != null) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            return;
        }
        Achetee = true;
        TexteFlottant.Afficher($"-{prix} $", (texte != null ? texte.transform.position : transform.position) + Vector3.up * 0.1f, couleurTropCher);
        Sons.Jouer("Vente", transform.position);
        Sons.Jouer2D("ObjectifAtteint", 0.6f);
        Haptique.Vibrer(args.interactorObject, 0.6f, 0.15f);
        aAttacher = true;
        Change?.Invoke();
    }

    void SurLaHanche()
    {
        if (texte != null) texte.gameObject.SetActive(false);
        transform.SetParent(null, true);
        var rb = GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

        // Zone de prise plus grande que la clé (fine, et on ne la voit pas sur la hanche). Elle ne touche rien d'autre.
        grab.enabled = false; // la main la lâche
        var zone = gameObject.AddComponent<SphereCollider>();
        zone.radius = RayonPrise / Mathf.Max(0.01f, transform.lossyScale.x);
        zone.excludeLayers = ~0;
        grab.colliders.Add(zone);
        grab.enabled = true;
    }

    const float RayonPrise = 0.13f;

    // Dans le repère du joueur : quand la nage incline le corps, la clé reste sur la hanche.
    Quaternion Repere => rig != null ? rig.rotation : Quaternion.identity;
    float CapTete() => (Quaternion.Inverse(Repere) * tete.rotation).eulerAngles.y;

    void LateUpdate()
    {
        if (!Achetee)
        {
            // Le prix tourne vers le joueur (autour de l'axe vertical), comme celui de la bouteille.
            var cam = Camera.main;
            if (texte == null || cam == null) return;
            Vector3 versJoueur = cam.transform.position - texte.transform.position;
            versJoueur.y = 0f;
            if (versJoueur.sqrMagnitude > 1e-4f) texte.transform.rotation = Quaternion.LookRotation(-versJoueur);
            return;
        }
        if (aAttacher) { aAttacher = false; SurLaHanche(); }
        if (grab.isSelected || tete == null) return;
        // Lâchée : revient tout de suite sur la hanche droite. La taille suit le regard avec retard (comme le filet).
        cap = Mathf.LerpAngle(cap, CapTete(), 1f - Mathf.Exp(-suiviRotation * Time.deltaTime));
        Quaternion corps = Repere * Quaternion.Euler(0f, cap, 0f);
        transform.SetPositionAndRotation(tete.position + corps * decalage, corps * Quaternion.Euler(rotationHanche));
    }
}
