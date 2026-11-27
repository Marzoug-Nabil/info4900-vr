using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Choix du déplacement (ligne du menu pause), à mettre sur le XR Origin.
/// - Marche : joystick gauche pour marcher, joystick droit pour tourner. Pas de téléportation.
/// - Téléportation : joystick vers l'avant pour viser un point et s'y téléporter, joystick droit pour tourner.
/// Dans l'eau (NageJoueur), le joystick gauche fait toujours nager, quel que soit le choix.
/// Avec la nage fluide (NageFluide), les deux joysticks lui sont laissés : aucun fournisseur XR dans l'eau.
/// Menu ouvert : aucun déplacement. Le choix est gardé (PlayerPrefs), même après Recommencer.
/// </summary>
public class ChoixDeplacement : MonoBehaviour, IOptionMenu
{
    public enum Mode { Marche = 0, Teleportation = 1 }

    const string Cle = "Options.Deplacement";
    public Mode mode = Mode.Marche;

    ContinuousMoveProvider marche;
    TeleportationProvider teleportation;
    SnapTurnProvider tourner;
    ControllerInputActionManager gauche, droite;
    XRRayInteractor[] rayonsTeleportation;
    NageJoueur nage;
    int etatApplique = -1;

    public string Titre => "Déplacement";
    public string[] Choix => new[] { "Marche", "Téléportation" };
    public int ChoixActuel => (int)mode;
    public int Ordre => 0;

    public void Choisir(int index)
    {
        mode = (Mode)Mathf.Clamp(index, 0, 1);
        PlayerPrefs.SetInt(Cle, (int)mode);
        etatApplique = -1;
    }

    void Awake()
    {
        mode = (Mode)PlayerPrefs.GetInt(Cle, (int)mode);
        var rig = GetComponentInParent<XROrigin>();
        Transform racine = rig != null ? rig.transform : transform;
        marche = racine.GetComponentInChildren<ContinuousMoveProvider>(true);
        teleportation = racine.GetComponentInChildren<TeleportationProvider>(true);
        tourner = racine.GetComponentInChildren<SnapTurnProvider>(true);
        var manettes = racine.GetComponentsInChildren<ControllerInputActionManager>(true);
        gauche = manettes.FirstOrDefault(m => m.name.Contains("Left"));
        droite = manettes.FirstOrDefault(m => m.name.Contains("Right"));
        rayonsTeleportation = racine.GetComponentsInChildren<XRRayInteractor>(true)
            .Where(r => r.name.Contains("Teleport")).ToArray();
    }

    void Start() => nage = FindAnyObjectByType<NageJoueur>(); // une seule recherche (pas dans Update)

    void Update()
    {
        bool fluide = NageFluide.Actif != null && NageFluide.Actif.EnTrainDeNager;
        bool dansLEau = fluide || (nage != null && nage.isActiveAndEnabled && nage.EnTrainDeNager);
        bool pause = MenuPause.EstOuvert || fluide; // NageFluide lit les joysticks elle-même
        int etat = (int)mode | (dansLEau ? 2 : 0) | (pause ? 4 : 0);
        if (etat == etatApplique) return; // rien n'a changé
        etatApplique = etat;

        bool joystick = mode == Mode.Marche || dansLEau; // nager se fait toujours au joystick
        if (marche != null) marche.enabled = joystick && !pause;
        if (teleportation != null) teleportation.enabled = !joystick && !pause;
        if (tourner != null) tourner.enabled = !pause;
        // Sans téléportation, l'arc ne doit pas apparaître quand on pousse le joystick.
        foreach (var r in rayonsTeleportation) if (r != null) r.enabled = !joystick && !pause;
        // Main gauche : joystick = marcher/nager, sinon il vise la téléportation. Main droite : tourner (et téléporter).
        if (gauche != null) gauche.smoothMotionEnabled = joystick;
        if (droite != null) droite.smoothMotionEnabled = false;
    }
}
