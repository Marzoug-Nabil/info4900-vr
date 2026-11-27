using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

[DisallowMultipleComponent]
public sealed class RetourParEchelle : XRSimpleInteractable
{
    [SerializeField] private XROrigin joueur;
    [SerializeField] private TeleportationProvider teleportation;
    [SerializeField] private Transform arrivee;

    public override bool IsHoverableBy(IXRHoverInteractor interacteur)
    {
        return PeutRemonter(interacteur) && base.IsHoverableBy(interacteur);
    }

    public override bool IsSelectableBy(IXRSelectInteractor interacteur)
    {
        return PeutRemonter(interacteur) && base.IsSelectableBy(interacteur);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (!PeutRemonter(args.interactorObject))
            return;

        // Nage fluide (scène démo) : le corps incliné dans l'eau se redresse avant de remonter.
        NageFluide.Actif?.SortirDeLEau();

        // Mode Marche (téléportation désactivée) : on place directement le joueur sur le pont.
        if (teleportation == null || !teleportation.isActiveAndEnabled)
        {
            PlacerSurLePont();
            return;
        }

        // Le déplacement XR place les pieds sur le pont en conservant le regard.
        teleportation.QueueTeleportRequest(new TeleportRequest
        {
            destinationPosition = arrivee.position,
            destinationRotation = arrivee.rotation,
            matchOrientation = MatchOrientation.None,
            requestTime = Time.time
        });
    }

    // Pieds sur le point d'arrivée, la tête au-dessus (le casque peut être décalé du centre du XR Origin).
    private void PlacerSurLePont()
    {
        Vector3 decalageTete = joueur.Camera.transform.position - joueur.transform.position;
        decalageTete.y = 0f;
        var corps = joueur.GetComponent<CharacterController>();
        if (corps != null) corps.enabled = false;
        joueur.transform.position = arrivee.position - decalageTete;
        if (corps != null) corps.enabled = true;
    }

    private bool PeutRemonter(IXRInteractor interacteur)
    {
        if (joueur == null || joueur.Camera == null || arrivee == null || !(interacteur is NearFarInteractor main) ||
            !main.transform.IsChildOf(joueur.transform))
            return false;

        Vector3 ecart = joueur.Camera.transform.position - transform.position;
        const float portee = 1.8f;
        return ecart.y >= -1.4f && ecart.y <= 0.85f &&
               ecart.x * ecart.x + ecart.z * ecart.z <= portee * portee;
    }
}
