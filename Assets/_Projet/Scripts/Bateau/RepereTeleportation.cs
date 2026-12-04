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
    [SerializeField] private MeshRenderer cercleRepos;

    private Material[] materiauxNormaux;
    private Material[] materiauxVises;

    private void OnEnable()
    {
        materiauxNormaux = fond != null ? new[] { fond, normal } : new[] { normal };
        materiauxVises = fond != null ? new[] { fond, vise } : new[] { vise };
        cible.firstHoverEntered.AddListener(AfficherVisee);
        cible.lastHoverExited.AddListener(AfficherRepos);
        Afficher(cible.isHovered);
    }

    private void OnDisable()
    {
        cible.firstHoverEntered.RemoveListener(AfficherVisee);
        cible.lastHoverExited.RemoveListener(AfficherRepos);
        Afficher(false);
    }

    private void AfficherVisee(HoverEnterEventArgs _) => Afficher(true);
    private void AfficherRepos(HoverExitEventArgs _) => Afficher(false);

    private void Afficher(bool enVisee)
    {
        repere.sharedMaterials = enVisee ? materiauxVises : materiauxNormaux;
        if (cercleRepos == null)
            return;

        cercleRepos.enabled = !enVisee;
        repere.enabled = enVisee;
    }
}
