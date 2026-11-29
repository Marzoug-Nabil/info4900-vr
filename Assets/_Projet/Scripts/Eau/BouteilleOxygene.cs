using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bouteille d'oxygène à vendre (posée sur sa caisse). Le prix est affiché au-dessus, en rouge tant que
/// le joueur n'a pas assez d'argent : la bouteille ne peut alors pas être prise. Dès qu'on la prend, elle est
/// payée, se met sur le dos (invisible) et la montre apparaît : l'apnée passe à 2 min 30 (ApneeJoueur).
/// Equipee est statique : la bouteille reste avec le joueur d'une scène à l'autre, comme l'argent,
/// et est perdue quand on recharge la scène (ReinitialiserScene).
/// Le prefab se crée avec Outils > Issa > Créer la bouteille d'oxygène et la montre.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class BouteilleOxygene : MonoBehaviour
{
    [SerializeField] int prix = 200;
    [Tooltip("Prix affiché au-dessus (même style que le montant de la caisse).")]
    [SerializeField] TextMeshPro texte;
    [SerializeField] Color couleurAchetable = Color.white;
    [SerializeField] Color couleurTropCher = new Color(1f, 0.25f, 0.2f);

    public static bool Equipee { get; private set; }
    public static event Action Change;

    XRGrabInteractable grab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { Equipee = false; Change = null; }

    /// Le joueur perd sa bouteille (rechargement de la scène).
    public static void Retirer()
    {
        if (!Equipee) return;
        Equipee = false;
        Change?.Invoke();
    }

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.selectEntered.AddListener(Acheter);
    }

    void OnEnable() => Argent.Change += QuandArgentChange;
    void OnDisable() => Argent.Change -= QuandArgentChange;

    void Start()
    {
        if (Equipee) { gameObject.SetActive(false); return; } // déjà achetée (scène précédente)
        if (texte != null) texte.text = $"{prix} $";
        MettreAJour();
    }

    void QuandArgentChange(int solde, int variation) => MettreAJour();

    // Rouge et impossible à prendre tant qu'on n'a pas assez d'argent.
    void MettreAJour()
    {
        bool achetable = Argent.Solde >= prix;
        if (texte != null) texte.color = achetable ? couleurAchetable : couleurTropCher;
        if (!grab.isSelected) grab.enabled = achetable;
    }

    void LateUpdate()
    {
        // Le prix tourne vers le joueur (autour de l'axe vertical), comme le montant de la caisse.
        var cam = Camera.main;
        if (texte == null || cam == null) return;
        Vector3 versJoueur = cam.transform.position - texte.transform.position;
        versJoueur.y = 0f;
        if (versJoueur.sqrMagnitude > 1e-4f) texte.transform.rotation = Quaternion.LookRotation(-versJoueur);
    }

    void Acheter(SelectEnterEventArgs args)
    {
        if (Equipee || !Argent.Depenser(prix)) return;

        Equipee = true;
        TexteFlottant.Afficher($"-{prix} $", (texte != null ? texte.transform.position : transform.position) + Vector3.up * 0.1f, couleurTropCher);
        Sons.Jouer("Vente", transform.position);
        Haptique.Vibrer(args.interactorObject, 0.6f, 0.15f);
        Change?.Invoke();

        // La bouteille passe sur le dos : on la lâche et elle disparaît.
        if (grab.interactionManager != null) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
        gameObject.SetActive(false);
    }
}
