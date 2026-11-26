using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

// À mettre sur l'eau (EauJour). Quand le menton du joueur touche la surface :
// plus de gravité, le joystick de marche fait nager dans la direction du regard,
// le joueur flotte en suivant la houle, et remonte doucement s'il est plus profond.
[DisallowMultipleComponent]
[RequireComponent(typeof(WaterVolume))]
public sealed class NageJoueur : MonoBehaviour
{
    [SerializeField, Tooltip("Distance entre les yeux et le menton (m). On nage dès que le menton touche l'eau, et au repos l'eau arrive au menton.")]
    private float hauteurMenton = 0.08f;
    [SerializeField, Tooltip("Vitesse (m/s) à laquelle le corps redescend quand le menton dépasse de l'eau.")]
    private float poidsHorsDeLEau = 0.3f;
    [SerializeField, Tooltip("Vitesse de nage avec le joystick (m/s).")]
    private float vitesseNage = 1.5f;
    [SerializeField, Tooltip("Vitesse de remontée vers la surface quand on ne nage pas (m/s). 0 = on reste sur place (plongée).")]
    private float flottabilite = 0.4f;
    [SerializeField, Tooltip("Marge pour sortir de l'eau, évite d'alterner nage/chute à la surface (m).")]
    private float margeSortie = 0.15f;
    [SerializeField, Tooltip("Profondeur du menton (m) jusqu'à laquelle on suit la houle (on monte et descend avec l'eau).")]
    private float zoneSurface = 0.3f;

    private WaterVolume eau;
    private Collider zone;
    private XROrigin origine;
    private CharacterController corps;
    private GravityProvider gravite;
    private ContinuousMoveProvider deplacement;

    private bool nage;
    private bool graviteInitiale;
    private float vitesseMarche;
    private float surfacePrecedente = float.NaN;

    public bool EnTrainDeNager => nage;

    private void Start()
    {
        eau = GetComponent<WaterVolume>();
        zone = GetComponent<Collider>();
        origine = FindFirstObjectByType<XROrigin>();
        if (origine == null)
            return;

        corps = origine.GetComponent<CharacterController>();
        gravite = origine.GetComponentInChildren<GravityProvider>();
        deplacement = origine.GetComponentInChildren<ContinuousMoveProvider>();
        if (gravite == null || deplacement == null)
            Debug.LogWarning("NageJoueur : GravityProvider ou ContinuousMoveProvider introuvable dans le XR Origin.", this);
    }

    private void Update()
    {
        if (origine == null || gravite == null || deplacement == null || zone == null)
            return;

        Vector3 tete = origine.Camera.transform.position;
        Bounds limites = zone.bounds;
        bool auDessusDeLEau = tete.x >= limites.min.x && tete.x <= limites.max.x &&
                              tete.z >= limites.min.z && tete.z <= limites.max.z;

        float surface = eau.GetWaterLevel(tete);
        float menton = tete.y - hauteurMenton;
        bool dansLEau = auDessusDeLEau && menton < surface + (nage ? margeSortie : 0f);

        if (dansLEau != nage)
            Changer(dansLEau);

        if (!nage)
        {
            surfacePrecedente = float.NaN;
            return;
        }

        float enfoncement = surface - menton; // > 0 : menton sous l'eau

        // Près de la surface, on monte et on descend exactement comme l'eau sous soi (la houle).
        // On suit le mouvement de l'eau, pas une hauteur cible : plonger (joystick, geste, se baisser) reste possible.
        if (!float.IsNaN(surfacePrecedente) && enfoncement < zoneSurface)
            Deplacer(Vector3.up * Mathf.Clamp(surface - surfacePrecedente, -0.5f, 0.5f));
        surfacePrecedente = surface;

        // Menton sous l'eau : on remonte doucement vers la surface.
        if (flottabilite > 0f && enfoncement > 0f)
            Deplacer(Vector3.up * Mathf.Min(flottabilite * Time.deltaTime, enfoncement));
        // Menton hors de l'eau : le poids du corps le ramène au niveau de l'eau (sinon on flotte trop haut).
        else if (enfoncement < 0f)
            Deplacer(Vector3.down * Mathf.Min(poidsHorsDeLEau * Time.deltaTime, -enfoncement));
    }

    private void OnDisable()
    {
        if (nage)
            Changer(false);
    }

    private void Changer(bool entrer)
    {
        nage = entrer;
        if (entrer)
        {
            graviteInitiale = gravite.useGravity;
            vitesseMarche = deplacement.moveSpeed;
        }

        gravite.useGravity = !entrer && graviteInitiale;
        gravite.ResetFallForce(); // sinon on garde la vitesse de chute en entrant dans l'eau
        deplacement.enableFly = entrer; // le joystick suit le regard, y compris vers le haut et le bas
        deplacement.moveSpeed = entrer ? vitesseNage : vitesseMarche;
    }

    private void Deplacer(Vector3 mouvement)
    {
        if (corps != null && corps.enabled)
            corps.Move(mouvement);
        else
            origine.transform.position += mouvement;
    }
}
