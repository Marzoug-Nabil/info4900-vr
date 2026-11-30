using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

// Dans l'eau : ni déplacement ni rotation au joystick (demande d'Issa), on nage avec les mains.
// Le joystick et la rotation sont rétablis en sortant de l'eau.
public sealed class AncreNageAaron : TeleportationAnchor
{
    [SerializeField] private XROrigin joueur;
    [SerializeField] private WaterVolume eau;
    private NageJoueur nage;
    private ContinuousMoveProvider joystick;
    private ControllerInputActionManager mainGauche, mainDroite;
    private SnapTurnProvider tourner;
    private ContinuousTurnProvider tournerContinu;
    private ChoixDeplacement choix;
    private bool enNage;
    private bool joystickAvant, tournerAvant, tournerContinuAvant;
    private bool mainAvant, mainDroiteAvant;

    protected override void Awake()
    {
        base.Awake();
        nage = eau != null ? eau.GetComponent<NageJoueur>() : null;
        if (joueur == null)
            return;
        choix = joueur.GetComponentInChildren<ChoixDeplacement>(true);
        joystick = joueur.GetComponentInChildren<ContinuousMoveProvider>(true);
        tourner = joueur.GetComponentInChildren<SnapTurnProvider>(true);
        tournerContinu = joueur.GetComponentInChildren<ContinuousTurnProvider>(true);
        foreach (var manette in joueur.GetComponentsInChildren<ControllerInputActionManager>(true))
        {
            if (manette.name.Contains("Left")) mainGauche = manette;
            else if (manette.name.Contains("Right")) mainDroite = manette;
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
        tournerAvant = tourner != null && tourner.enabled;
        tournerContinuAvant = tournerContinu != null && tournerContinu.enabled;
        mainAvant = mainGauche != null && mainGauche.smoothMotionEnabled;
        mainDroiteAvant = mainDroite != null && mainDroite.smoothMotionEnabled;
        joystick.enabled = false;
        if (tourner != null) tourner.enabled = false;
        if (tournerContinu != null) tournerContinu.enabled = false;
        // Mode joystick sur les deux mains : le joystick ne vise plus la téléportation dans l'eau.
        if (mainGauche != null) mainGauche.smoothMotionEnabled = true;
        if (mainDroite != null) mainDroite.smoothMotionEnabled = true;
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
        if (tourner != null) tourner.enabled = tournerAvant;
        if (tournerContinu != null) tournerContinu.enabled = tournerContinuAvant;
        if (mainGauche != null)
            mainGauche.smoothMotionEnabled = mainAvant;
        if (mainDroite != null)
            mainDroite.smoothMotionEnabled = mainDroiteAvant;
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
