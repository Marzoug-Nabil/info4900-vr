using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Crochet à main (gaffe) : un manche avec un crochet au bout, tenu d'une main.
//  - Coup rapide sur un poisson libre près de la pointe : il est attrapé (facile pour les petits,
//    de plus en plus dur pour les gros ; les très rares et légendaires s'échappent).
//  - Poisson ÉPUISÉ au bout de la ligne : on le crochète pour le sortir de l'eau (comme les vrais pêcheurs).
//  - Le poisson pend au crochet : on l'amène au seau pour le vendre.
// À mettre sur l'objet crochet (avec XRGrabInteractable). Le prefab se crée avec Outils > Nabil > 16.
public class CrochetMain : MonoBehaviour
{
    [Header("Pointe du crochet")]
    [Tooltip("Repère au bout du crochet : c'est là qu'on attrape et que le poisson pend")]
    [SerializeField] Transform pointe;
    [Tooltip("Distance de prise autour de la pointe (m)")]
    [SerializeField] float rayonPrise = 0.15f;

    [Header("Le coup")]
    [Tooltip("Vitesse minimale de la pointe pour attraper un poisson libre (m/s)")]
    [SerializeField] float vitesseMin = 1.2f;
    [Tooltip("Temps (s) entre deux essais")]
    [SerializeField] float pause = 0.5f;

    [Header("Chance de réussir sur un poisson libre (selon sa rareté)")]
    [Range(0f, 1f)] [SerializeField] float chanceCommun = 0.9f;
    [Range(0f, 1f)] [SerializeField] float chancePeuCommun = 0.7f;
    [Range(0f, 1f)] [SerializeField] float chanceRare = 0.45f;
    [Tooltip("Très rares et légendaires : seulement épuisés au bout de la ligne")]
    [SerializeField] bool grosSeulementEpuises = true;

    [Header("Événements (sons, effets)")]
    public UnityEvent<Poisson> quandPrise = new UnityEvent<Poisson>();
    public UnityEvent<string> quandRate = new UnityEvent<string>();   // raison, pour l'interface

    XRGrabInteractable grab;
    Vector3 pointePrecedente;
    float vitessePointe;
    float prochainEssai;
    Poisson porte;
    Collider[] mesColliders;
    readonly Collider[] trouves = new Collider[16];

    public Poisson PoissonPorte => porte != null && porte.transform.IsChildOf(transform) ? porte : null;
    public float VitessePointe => vitessePointe;
    public Transform Pointe => pointe != null ? pointe : transform;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        mesColliders = GetComponentsInChildren<Collider>();
        pointePrecedente = Pointe.position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 p = Pointe.position;
        vitessePointe = Vector3.Distance(p, pointePrecedente) / dt;
        pointePrecedente = p;

        if (porte != null && !porte.transform.IsChildOf(transform)) porte = null; // le seau l'a pris
        if (PoissonPorte != null || Time.time < prochainEssai) return;
        if (!TenuParUneMain() || vitessePointe < vitesseMin) return;

        Poisson cible = PoissonLePlusProche(p);
        if (cible != null) EssayerAttraper(cible);
    }

    bool TenuParUneMain()
    {
        if (grab == null) return true; // sans XR (test au clavier)
        if (!grab.isSelected) return false;
        foreach (IXRSelectInteractor i in grab.interactorsSelecting)
            if (!(i is XRSocketInteractor)) return true;
        return false;
    }

    Poisson PoissonLePlusProche(Vector3 p)
    {
        int n = Physics.OverlapSphereNonAlloc(p, rayonPrise, trouves, ~0, QueryTriggerInteraction.Collide);
        Poisson meilleur = null;
        float meilleureDistance = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Poisson poisson = trouves[i].GetComponentInParent<Poisson>();
            if (poisson == null || !poisson.PeutEtreAttrape) continue;
            float d = Vector3.Distance(p, trouves[i].ClosestPoint(p));
            if (d < meilleureDistance) { meilleur = poisson; meilleureDistance = d; }
        }
        return meilleur;
    }

    // Essaie d'attraper ce poisson (appelé par le coup, ou par le test au clavier).
    public bool EssayerAttraper(Poisson poisson)
    {
        if (poisson == null || PoissonPorte != null || !poisson.PeutEtreAttrape) return false;
        prochainEssai = Time.time + pause;

        PoissonMordeur mordeur = poisson.GetComponent<PoissonMordeur>();
        if (mordeur != null && mordeur.EtatActuel == PoissonMordeur.Etat.Epuise)
        {
            // Poisson épuisé au bout de la ligne : on le sort de l'eau avec le crochet.
            mordeur.EtreRamene(Pointe);
            return Accrocher(poisson);
        }
        if (mordeur != null && mordeur.EtatActuel == PoissonMordeur.Etat.Accroche)
        {
            Rater("Il se bat encore : fatigue-le avec la canne d'abord !");
            return false;
        }

        // Poisson libre : la chance dépend de sa rareté.
        EspecePoisson e = poisson.Espece;
        int niveau = e != null ? Niveau(e.rarete) : 0;
        if (niveau >= 3 && grosSeulementEpuises)
        {
            if (mordeur != null) mordeur.Fuir(true);
            Rater("Trop gros pour le crochet ! Prends-le à la canne.");
            return false;
        }
        float chance = niveau == 0 ? chanceCommun : niveau == 1 ? chancePeuCommun : chanceRare;
        if (Random.value > chance)
        {
            if (mordeur != null) mordeur.Fuir(true);
            Rater("Raté, il s'est échappé !");
            return false;
        }

        if (mordeur != null && mordeur.EtatActuel != PoissonMordeur.Etat.Libre) mordeur.Fuir(false); // le libère d'un appât
        if (!poisson.Attraper(Pointe)) return false;
        return Accrocher(poisson);
    }

    // Le poisson pend au crochet, tête vers le haut (accroché par la bouche).
    bool Accrocher(Poisson poisson)
    {
        porte = poisson;
        Transform t = poisson.transform;
        if (!t.IsChildOf(Pointe)) t.SetParent(Pointe, true);

        // Axe de la longueur du poisson (celui de sa hitbox) tourné vers le haut, bouche sur la pointe.
        CapsuleCollider cap = poisson.GetComponent<CapsuleCollider>();
        if (cap != null)
        {
            Vector3 axe = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
            t.rotation = Quaternion.FromToRotation(t.TransformDirection(axe), Vector3.up) * t.rotation;
            Vector3 bouche = cap.center + axe * (cap.height * 0.5f - cap.radius * 0.5f);
            t.position += Pointe.position - t.TransformPoint(bouche);
        }
        else
        {
            t.rotation = Quaternion.LookRotation(Vector3.up, -Pointe.forward);
            t.position = Pointe.position - Vector3.up * DemiLongueur(poisson);
        }

        foreach (Collider cp in poisson.GetComponentsInChildren<Collider>())
            foreach (Collider cc in mesColliders)
                if (cc != null) Physics.IgnoreCollision(cp, cc);

        Vibrer(0.7f, 0.15f);
        quandPrise?.Invoke(poisson);
        return true;
    }

    void Rater(string raison)
    {
        Vibrer(0.2f, 0.05f);
        quandRate?.Invoke(raison);
    }

    // Lâche le poisson (il tombe et peut être ramassé).
    public void Lacher()
    {
        Poisson p = PoissonPorte;
        porte = null;
        if (p != null) p.LibererPhysique();
    }

    void Vibrer(float force, float duree)
    {
        if (grab == null) return;
        foreach (IXRSelectInteractor i in grab.interactorsSelecting)
            if (!(i is XRSocketInteractor)) Haptique.Vibrer(i, force, duree);
    }

    static float DemiLongueur(Poisson poisson)
    {
        Bounds b = new Bounds(poisson.transform.position, Vector3.zero);
        bool trouve = false;
        foreach (Renderer r in poisson.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
        }
        return trouve ? Mathf.Max(b.extents.x, b.extents.y, b.extents.z) : 0.1f;
    }

    // Ordre de rareté : 0 commun … 4 légendaire.
    static int Niveau(EspecePoisson.Rarete r) => r switch
    {
        EspecePoisson.Rarete.Commun => 0,
        EspecePoisson.Rarete.PeuCommun => 1,
        EspecePoisson.Rarete.Rare => 2,
        EspecePoisson.Rarete.TresRare => 3,
        EspecePoisson.Rarete.Legendaire => 4,
        _ => 0
    };

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.7f);
        Gizmos.DrawWireSphere(Pointe.position, rayonPrise);
    }
}
