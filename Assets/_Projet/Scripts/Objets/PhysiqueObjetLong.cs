using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Physique d'un objet long tenu d'une main (crochet, gaffe…), la même que la canne à pêche :
/// - tenu : seuls les colliders de la poignée restent actifs, le reste ne cogne ni le joueur ni le bateau ;
/// - lâché : il tombe de tout son long (colliders en boîtes, qui ne roulent pas), avec un centre de masse réaliste,
///   et n'est pas lancé plus loin que le geste de la main ;
/// - lâché, il n'est plus enfant du bateau : sinon le bateau de la démo, déplacé par son transform,
///   le ramènerait en arrière à chaque image (chute lente et saccadée).
/// À mettre avec le XRGrabInteractable.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class PhysiqueObjetLong : MonoBehaviour
{
    [Tooltip("Colliders actifs seulement quand l'objet n'est pas tenu (tige, crochet).")]
    public Collider[] collidersHorsMain;
    [Tooltip("Centre de masse (optionnel).")]
    public Transform centreDeMasse;

    Rigidbody corps;
    XRGrabInteractable grab;

    void Awake()
    {
        corps = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();

        corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        corps.angularDamping = 0.3f;
        if (centreDeMasse != null) corps.centerOfMass = transform.InverseTransformPoint(centreDeMasse.position);

        grab.throwVelocityScale = 1f;
        grab.throwSmoothingDuration = 0.1f;
        grab.throwAngularVelocityScale = 0.8f;
        grab.retainTransformParent = false;

        grab.selectEntered.AddListener(Pris);
        grab.selectExited.AddListener(Lache);
        Activer(!grab.isSelected);
    }

    void OnDestroy()
    {
        if (grab == null) return;
        grab.selectEntered.RemoveListener(Pris);
        grab.selectExited.RemoveListener(Lache);
    }

    void Pris(SelectEnterEventArgs args) => Activer(false);

    void Lache(SelectExitEventArgs args)
    {
        Activer(true);
        transform.SetParent(null, true);
    }

    void Activer(bool actif)
    {
        if (collidersHorsMain == null) return;
        foreach (var c in collidersHorsMain) if (c != null) c.enabled = actif;
    }
}
