using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bouton à côté du râtelier : remet les objets du joueur (canne, arc, flèches, crochet) à leur place de départ.
/// - On l'appuie avec la main (contact, grip) ou avec le rayon (gâchette).
/// - Un objet tenu est lâché, un objet qui était dans un support (socket) y revient.
/// - La canne rentre sa ligne, la flèche perd sa corde et son encoche.
/// - Places de départ mémorisées au début du jeu, par rapport à leur parent (le râtelier bouge avec le bateau).
/// Placé dans 01_Bateau par Outils → Noah → Bouton de réinitialisation des objets (01_Bateau).
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoutonReinitialiser : MonoBehaviour
{
    [Tooltip("Objets remis à leur place. Vide = canne, arcs, flèches et crochets à moins de « rayon » du bouton au début du jeu.")]
    public List<XRGrabInteractable> objets = new List<XRGrabInteractable>();
    [Tooltip("Rayon de recherche des objets quand la liste est vide (m).")]
    public float rayon = 4f;

    [Header("Bouton")]
    [Tooltip("Partie qui s'enfonce quand on appuie (axe Y local vers le bas).")]
    public Transform capuchon;
    public float course = 0.012f;
    [Tooltip("Temps minimal entre deux appuis (s).")]
    public float pause = 0.8f;

    class Depart
    {
        public XRGrabInteractable grab;
        public Rigidbody corps;
        public Transform parent;
        public Vector3 position;
        public Quaternion rotation;
        public bool cinematique;
        public XRSocketInteractor support;
    }

    readonly List<Depart> departs = new List<Depart>();
    XRSimpleInteractable bouton;
    Vector3 capuchonRepos;
    float enfoncement, dernierAppui = -10f;
    bool enCours;

    void Awake()
    {
        bouton = GetComponent<XRSimpleInteractable>();
        bouton.selectEntered.AddListener(Appuye);
        bouton.activated.AddListener(_ => Appuyer(null));
        if (capuchon != null) capuchonRepos = capuchon.localPosition;
    }

    IEnumerator Start()
    {
        // Les supports prennent leurs objets de départ dans leur Start : on attend qu'ils l'aient fait.
        yield return null;
        yield return new WaitForFixedUpdate();
        if (objets.Count == 0) Chercher();
        foreach (var g in objets) Memoriser(g);
    }

    void Chercher()
    {
        foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
        {
            bool utile = g.GetComponent<CanneAPeche>() || g.GetComponent<Arc>() || g.GetComponent<Fleche>() || g.GetComponent<CrochetMain>();
            if (utile && Vector3.Distance(g.transform.position, transform.position) <= rayon) objets.Add(g);
        }
    }

    void Memoriser(XRGrabInteractable g)
    {
        if (g == null) return;
        var d = new Depart
        {
            grab = g,
            corps = g.GetComponent<Rigidbody>(),
            parent = g.transform.parent,
            position = g.transform.localPosition,
            rotation = g.transform.localRotation,
        };
        d.cinematique = d.corps != null && d.corps.isKinematic;
        foreach (var i in g.interactorsSelecting)
            if (i is XRSocketInteractor s) d.support = s;
        // Dans un support, XRI rend le corps cinématique : l'état à remettre est celui d'avant la prise.
        if (d.support != null && d.corps != null) d.cinematique = g.GetComponent<RestePose>() != null;
        departs.Add(d);
    }

    void Appuye(SelectEnterEventArgs args) => Appuyer(args.interactorObject);

    void Appuyer(IXRSelectInteractor main)
    {
        enfoncement = 1f;
        if (enCours || Time.time - dernierAppui < pause) return;
        dernierAppui = Time.time;
        Sons.Jouer("UIConfirmer", transform.position);
        if (main != null) Haptique.Vibrer(main, 0.4f, 0.08f);
        StartCoroutine(Reinitialiser());
    }

    void Update()
    {
        // Le capuchon s'enfonce pendant l'appui puis remonte.
        if (capuchon == null) return;
        bool appuye = bouton.isSelected;
        enfoncement = Mathf.MoveTowards(enfoncement, appuye ? 1f : 0f, Time.deltaTime * (appuye ? 20f : 6f));
        capuchon.localPosition = capuchonRepos + Vector3.down * (course * enfoncement);
    }

    IEnumerator Reinitialiser()
    {
        enCours = true;
        var manager = bouton.interactionManager;

        // 1. Arcs, puis flèches : une flèche encochée et tendue ne doit pas partir quand on la lâche.
        foreach (var d in departs) if (d.grab != null && d.grab.TryGetComponent(out Arc arc)) arc.Reinitialiser();
        foreach (var d in departs) if (d.grab != null && d.grab.TryGetComponent(out Fleche f)) f.Reinitialiser();

        // 2. Lâcher les objets tenus (main ou support), sans les lancer.
        var lancer = new Dictionary<XRGrabInteractable, bool>();
        foreach (var d in departs)
        {
            if (d.grab == null || !d.grab.isSelected || manager == null) continue;
            lancer[d.grab] = d.grab.throwOnDetach;
            d.grab.throwOnDetach = false;
            manager.CancelInteractableSelection((IXRSelectInteractable)d.grab);
        }
        yield return null; // XRI finit de lâcher à la fin de l'image (LateUpdate)

        // 3. Remettre chaque objet à sa place, immobile, et dans son support s'il en avait un.
        foreach (var d in departs)
        {
            if (d.grab == null) continue;
            if (lancer.TryGetValue(d.grab, out bool t)) d.grab.throwOnDetach = t;
            Transform tr = d.grab.transform;
            tr.SetParent(d.parent, false);
            tr.SetLocalPositionAndRotation(d.position, d.rotation);
            if (d.corps != null)
            {
                if (!d.corps.isKinematic)
                {
                    d.corps.linearVelocity = Vector3.zero;
                    d.corps.angularVelocity = Vector3.zero;
                }
                d.corps.isKinematic = d.cinematique;
                d.corps.position = tr.position;
                d.corps.rotation = tr.rotation;
            }
            if (d.grab.TryGetComponent(out CanneAPeche canne)) canne.Reinitialiser();
            if (d.support != null && manager != null && !d.support.hasSelection)
                manager.SelectEnter((IXRSelectInteractor)d.support, (IXRSelectInteractable)d.grab);
        }
        Physics.SyncTransforms();
        enCours = false;
    }
}
