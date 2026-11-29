using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

public sealed class AncreNageAaron : TeleportationAnchor
{
    [SerializeField] private XROrigin joueur;
    [SerializeField] private WaterVolume eau;
    private NageJoueur nage;
    private ContinuousMoveProvider joystick;
    private ControllerInputActionManager mainGauche;
    private ChoixDeplacement choix;
    private bool enNage;
    private bool joystickAvant;
    private bool mainAvant;

    protected override void Awake()
    {
        base.Awake();
        nage = eau != null ? eau.GetComponent<NageJoueur>() : null;
        if (joueur == null)
            return;
        choix = joueur.GetComponentInChildren<ChoixDeplacement>(true);
        joystick = joueur.GetComponentInChildren<ContinuousMoveProvider>(true);
        foreach (var manette in joueur.GetComponentsInChildren<ControllerInputActionManager>(true))
        {
            if (manette.name.Contains("Left"))
            {
                mainGauche = manette;
                break;
            }
        }
    }

    private void LateUpdate()
    {
        if (nage == null || joystick == null || (choix != null && choix.isActiveAndEnabled))
            return;
        if (nage.EnTrainDeNager == enNage)
            return;
        if (!nage.EnTrainDeNager)
        {
            RétablirDéplacement();
            return;
        }

        enNage = true;
        joystickAvant = joystick.enabled;
        mainAvant = mainGauche != null && mainGauche.smoothMotionEnabled;
        joystick.enabled = true;
        if (mainGauche != null)
            mainGauche.smoothMotionEnabled = true;
    }

    protected override void OnDisable()
    {
        RétablirDéplacement();
        base.OnDisable();
    }

    private void RétablirDéplacement()
    {
        if (!enNage)
            return;
        enNage = false;
        if (joystick != null)
            joystick.enabled = joystickAvant;
        if (mainGauche != null)
            mainGauche.smoothMotionEnabled = mainAvant;
    }

    protected override bool GenerateTeleportRequest(IXRInteractor interactor, RaycastHit hit, ref TeleportRequest requete)
    {
        if (joueur == null || joueur.Camera == null || eau == null ||
            !base.GenerateTeleportRequest(interactor, hit, ref requete))
            return false;

        Vector3 position = requete.destinationPosition;
        float hauteurCasque = joueur.Camera.transform.position.y - joueur.transform.position.y;
        // Le menton touche l’eau, ce qui laisse NageJoueur activer la nage à l’arrivée.
        position.y = eau.GetWaterLevel(position) + 0.03f - hauteurCasque;
        requete.destinationPosition = position;
        return true;
    }
}
