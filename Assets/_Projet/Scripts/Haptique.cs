using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Vibration de la manette qui tient un objet.</summary>
public static class Haptique
{
    public static void Vibrer(object interactor, float force, float duree)
    {
        if (interactor is XRBaseInputInteractor manette)
            manette.SendHapticImpulse(force, duree);
    }
}
