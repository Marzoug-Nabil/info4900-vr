using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Petit son quand on prend ou lâche n'importe quel objet XRI de la scène.
/// Écoute l'XR Interaction Manager : rien à ajouter sur les objets eux-mêmes.
/// </summary>
public class SonsInteractions : MonoBehaviour
{
    public string sonPrise = "ObjetPrise";
    public string sonLache = "ObjetLache";

    XRInteractionManager manager;
    readonly HashSet<IXRSelectInteractable> suivis = new HashSet<IXRSelectInteractable>();
    readonly List<IXRInteractable> tampon = new List<IXRInteractable>();

    void OnEnable()
    {
        manager = FindAnyObjectByType<XRInteractionManager>();
        if (manager == null) return;

        manager.interactableRegistered += Enregistre;
        manager.interactableUnregistered += Desenregistre;
        manager.GetRegisteredInteractables(tampon);
        foreach (var i in tampon) Suivre(i);
    }

    void OnDisable()
    {
        if (manager != null)
        {
            manager.interactableRegistered -= Enregistre;
            manager.interactableUnregistered -= Desenregistre;
        }
        foreach (var i in suivis)
        {
            if (i == null || (i as Object) == null) continue;
            i.selectEntered.RemoveListener(Prise);
            i.selectExited.RemoveListener(Lache);
        }
        suivis.Clear();
    }

    void Enregistre(InteractableRegisteredEventArgs args) => Suivre(args.interactableObject);

    void Desenregistre(InteractableUnregisteredEventArgs args)
    {
        if (args.interactableObject is IXRSelectInteractable s && suivis.Remove(s))
        {
            s.selectEntered.RemoveListener(Prise);
            s.selectExited.RemoveListener(Lache);
        }
    }

    void Suivre(IXRInteractable interactable)
    {
        if (interactable is IXRSelectInteractable s && suivis.Add(s))
        {
            s.selectEntered.AddListener(Prise);
            s.selectExited.AddListener(Lache);
        }
    }

    void Prise(SelectEnterEventArgs args) => Sons.Jouer(sonPrise, args.interactableObject.transform.position);

    void Lache(SelectExitEventArgs args)
    {
        if (args.isCanceled) return; // objet détruit ou désactivé : pas un vrai lâcher
        Sons.Jouer(sonLache, args.interactableObject.transform.position);
    }
}
