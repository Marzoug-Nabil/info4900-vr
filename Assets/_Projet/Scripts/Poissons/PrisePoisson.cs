using NaughtyWaterBuoyancy;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Poisson attrapé (canne, flèche, crochet) qu'on peut décrocher avec la main : on ferme le grip dessus, il quitte
/// l'hameçon ou la pointe et suit la main. Amené (ou lâché) dans le filet, il y est rangé ; lâché ailleurs, il tombe
/// et on peut le reprendre.
/// Ajouté tout seul au poisson quand il est attrapé : rien à mettre sur les prefabs.
/// </summary>
public class PrisePoisson : XRGrabInteractable
{
    const float Portee = 0.25f;        // main à moins de 25 cm du poisson : pas de prise à distance
    const float DelaiFilet = 1.5f;     // lâché au-dessus du filet : encore accepté pendant ce temps (s)
    const float DureeSousLEau = 30f;   // perdu au fond de l'eau : retiré après ce temps (s)

    static WaterVolume eau;

    Poisson poisson;
    Collider hitbox;
    Rigidbody corps;
    float momentLache = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Poisson.PoissonAttrape -= Activer;
        Poisson.PoissonAttrape += Activer;
    }

    /// Le poisson peut être pris à la main.
    public static void Activer(Poisson p)
    {
        if (!p.TryGetComponent(out PrisePoisson prise)) prise = p.gameObject.AddComponent<PrisePoisson>();
        prise.enabled = true;
    }

    /// La main lâche le poisson et ne peut plus le prendre (rangé dans le filet, vendu, retiré).
    public static void Desactiver(Poisson p)
    {
        if (!p.TryGetComponent(out PrisePoisson prise)) return;
        prise.enabled = false;
        prise.momentLache = float.NegativeInfinity;
    }

    public static bool EstTenu(Poisson p) => p.TryGetComponent(out PrisePoisson prise) && prise.isSelected;

    /// Tenu par une main, ou lâché à l'instant (il tombe dans le filet).
    public static bool VientDUneMain(Poisson p) =>
        p.TryGetComponent(out PrisePoisson prise) && (prise.isSelected || Time.time - prise.momentLache < DelaiFilet);

    protected override void Awake()
    {
        base.Awake();
        poisson = GetComponent<Poisson>();
        hitbox = GetComponent<CapsuleCollider>();
        corps = GetComponent<Rigidbody>();
        movementType = MovementType.Instantaneous;
        useDynamicAttach = true;        // pris là où on le touche
        retainTransformParent = false;  // lâché, il ne retourne pas à l'hameçon
        throwOnDetach = false;
        trackScale = false;
    }

    public override bool IsHoverableBy(IXRHoverInteractor interacteur) =>
        PeutPrendre(interacteur) && base.IsHoverableBy(interacteur);

    public override bool IsSelectableBy(IXRSelectInteractor interacteur) =>
        (interactorsSelecting.Contains(interacteur) || PeutPrendre(interacteur)) && base.IsSelectableBy(interacteur);

    bool PeutPrendre(IXRInteractor interacteur)
    {
        if (poisson.EtatActuel == Poisson.Etat.Nage || !(interacteur is NearFarInteractor main)) return false;
        Vector3 p = main.transform.position;
        return (hitbox.ClosestPoint(p) - p).sqrMagnitude < Portee * Portee;
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        Haptique.Vibrer(args.interactorObject, 0.5f, 0.08f);
        Sons.Jouer("ObjetPrise", transform.position);
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        momentLache = Time.time;
        if (gameObject.activeInHierarchy) poisson.LibererPhysique();
    }

    void Update()
    {
        if (isSelected || poisson.EtatActuel != Poisson.Etat.Libre) return;
        if (eau == null) eau = FindAnyObjectByType<WaterVolume>();
        bool sousLEau = eau != null && transform.position.y < eau.GetWaterLevel(transform.position);
        corps.linearDamping = sousLEau ? 4f : 0f; // coule doucement : on a le temps de le rattraper
        if (sousLEau && Time.time - momentLache > DureeSousLEau) poisson.Retirer();
    }
}
