using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
public sealed class RepereTeleportation : MonoBehaviour
{
    [SerializeField] private XRBaseInteractable cible;
    [SerializeField] private MeshRenderer repere;
    [SerializeField] private Material fond;
    [SerializeField] private Material normal;
    [SerializeField] private Material vise;

    private Material[] materiauxNormaux;
    private Material[] materiauxVises;

    private void OnEnable()
    {
        materiauxNormaux = fond != null ? new[] { fond, normal } : new[] { normal };
        materiauxVises = fond != null ? new[] { fond, vise } : new[] { vise };
        cible.firstHoverEntered.AddListener(AfficherVisee);
        cible.lastHoverExited.AddListener(AfficherRepos);
        repere.sharedMaterials = cible.isHovered ? materiauxVises : materiauxNormaux;
    }

    private void OnDisable()
    {
        cible.firstHoverEntered.RemoveListener(AfficherVisee);
        cible.lastHoverExited.RemoveListener(AfficherRepos);
        repere.sharedMaterials = materiauxNormaux;
    }

    private void AfficherVisee(HoverEnterEventArgs _) => repere.sharedMaterials = materiauxVises;
    private void AfficherRepos(HoverExitEventArgs _) => repere.sharedMaterials = materiauxNormaux;
}
