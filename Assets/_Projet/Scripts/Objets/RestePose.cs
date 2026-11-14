using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// L'objet reste exactement où il est placé (appuyé contre un mur, par exemple) jusqu'à ce qu'on le prenne.
/// Une fois lâché, il retombe normalement avec la physique.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class RestePose : MonoBehaviour
{
    Rigidbody corps;
    XRGrabInteractable grab;

    void Awake()
    {
        corps = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        corps.isKinematic = true;
        grab.selectExited.AddListener(Lache);
    }

    void OnDestroy()
    {
        if (grab != null) grab.selectExited.RemoveListener(Lache);
    }

    // XRI remet l'état « cinématique » d'avant la prise : on le désactive après pour que l'objet tombe.
    void Lache(SelectExitEventArgs args) => corps.isKinematic = false;
}
