using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Aura autour de l'objet quand une main le vise (rayon ou main proche) et qu'il n'est pas encore tenu.
/// À mettre sur le même GameObject que l'interactable. Le matériau doit utiliser le shader « Projet/Aura ».
/// </summary>
[RequireComponent(typeof(XRBaseInteractable))]
public class Surbrillance : MonoBehaviour
{
    public Material materiauAura;

    XRBaseInteractable interactable;
    Renderer[] renderers;
    Material[][] originaux;
    bool actif;

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        // Seulement les vrais modèles (pas les LineRenderer de la ligne ou de la corde).
        renderers = GetComponentsInChildren<Renderer>(true)
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        originaux = renderers.Select(r => r.sharedMaterials).ToArray();
    }

    void Update()
    {
        bool viser = !interactable.isSelected && EstViseParUneMain();
        if (viser != actif) Afficher(viser);
    }

    /// Le regard (Gaze Interactor) ne compte pas : seulement les mains.
    bool EstViseParUneMain()
    {
        foreach (var interactor in interactable.interactorsHovering)
            if (!(interactor is XRGazeInteractor)) return true;
        return false;
    }

    void Afficher(bool visible)
    {
        actif = visible;
        if (materiauAura == null) return;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null)
                renderers[i].sharedMaterials = visible ? originaux[i].Append(materiauAura).ToArray() : originaux[i];
    }

    void OnDisable()
    {
        if (actif) Afficher(false);
    }
}
