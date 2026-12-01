using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Objet à acheter (arc et flèche, crochet), comme la bouteille d'oxygène : le prix est affiché au-dessus,
/// en rouge tant que le joueur n'a pas assez d'argent, et les mains ne peuvent alors ni viser ni prendre l'objet
/// (le support du râtelier, lui, le garde). Le premier objet pris est payé ; ensuite tous les objets du lot
/// (ex. l'arc et sa flèche) deviennent des objets normaux. L'achat est perdu au rechargement de la scène
/// (ReinitialiserScene), comme l'argent.
/// Mis en place par Outils > Issa > Mettre en vente l'arc et le crochet.
/// </summary>
public class ObjetAVendre : MonoBehaviour
{
    [Tooltip("Nom de l'achat : le même dans les deux scènes (ex. « Arc »).")]
    [SerializeField] string nom = "Arc";
    [SerializeField] int prix = 35;
    [Tooltip("Objets vendus ensemble (ex. l'arc et la flèche).")]
    [SerializeField] XRGrabInteractable[] objets;
    [SerializeField] TextMeshPro texte;
    [SerializeField] Color couleurAchetable = Color.white;
    [SerializeField] Color couleurTropCher = new Color(1f, 0.25f, 0.2f);

    static readonly HashSet<string> achats = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() => achats.Clear();

    /// Le joueur perd tous ses achats (rechargement de la scène).
    public static void ToutRetirer() => achats.Clear();

    public bool Achete => achats.Contains(nom);
    bool Achetable => Achete || Argent.Solde >= prix;

    void Awake()
    {
        // Filtres XRI : une main ne vise ni ne prend l'objet tant qu'il est trop cher ; un support (socket) oui.
        var filtreSelection = new XRSelectFilterDelegate((main, objet) => Achetable || main is XRSocketInteractor);
        var filtreSurvol = new XRHoverFilterDelegate((main, objet) => Achetable || main is XRSocketInteractor);
        foreach (var g in objets)
        {
            if (g == null) continue;
            g.selectFilters.Add(filtreSelection);
            g.hoverFilters.Add(filtreSurvol);
            g.selectEntered.AddListener(Prise);
        }
    }

    void OnEnable() => Argent.Change += QuandArgentChange;
    void OnDisable() => Argent.Change -= QuandArgentChange;

    void Start()
    {
        if (texte != null) texte.text = $"{prix} $";
        MettreAJour();
    }

    void QuandArgentChange(int solde, int variation) => MettreAJour();

    // Prix rouge tant qu'on n'a pas assez d'argent ; caché une fois acheté.
    void MettreAJour()
    {
        if (texte == null) return;
        texte.gameObject.SetActive(!Achete);
        texte.color = Achetable ? couleurAchetable : couleurTropCher;
    }

    void LateUpdate()
    {
        // Le prix tourne vers le joueur (autour de l'axe vertical), comme celui de la bouteille.
        var cam = Camera.main;
        if (texte == null || Achete || cam == null) return;
        Vector3 versJoueur = cam.transform.position - texte.transform.position;
        versJoueur.y = 0f;
        if (versJoueur.sqrMagnitude > 1e-4f) texte.transform.rotation = Quaternion.LookRotation(-versJoueur);
    }

    void Prise(SelectEnterEventArgs args)
    {
        if (Achete || args.interactorObject is XRSocketInteractor) return; // le râtelier ne paie pas
        var grab = (XRGrabInteractable)args.interactableObject;
        if (!Argent.Depenser(prix))
        {
            if (grab.interactionManager != null) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            return;
        }
        achats.Add(nom);
        TexteFlottant.Afficher($"-{prix} $", (texte != null ? texte.transform.position : grab.transform.position) + Vector3.up * 0.1f, couleurTropCher);
        Sons.Jouer("Vente", grab.transform.position);
        Haptique.Vibrer(args.interactorObject, 0.6f, 0.15f);
        MettreAJour();
    }
}
