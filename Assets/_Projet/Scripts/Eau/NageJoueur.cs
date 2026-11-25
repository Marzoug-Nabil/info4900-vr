using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

// À mettre sur l'eau (EauJour). Quand la poitrine du joueur est sous la surface :
// plus de gravité, le joystick de marche fait nager dans la direction du regard,
// et le joueur remonte doucement vers la surface s'il ne nage pas.
[DisallowMultipleComponent]
[RequireComponent(typeof(WaterVolume))]
public sealed class NageJoueur : MonoBehaviour
{
    [SerializeField, Tooltip("Distance sous les yeux où se trouve la poitrine (m). Au repos, la tête dépasse de l'eau de cette hauteur.")]
    private float hauteurPoitrine = 0.4f;
    [SerializeField, Tooltip("Vitesse de nage avec le joystick (m/s).")]
    private float vitesseNage = 1.5f;
    [SerializeField, Tooltip("Vitesse de remontée vers la surface quand on ne nage pas (m/s). 0 = on reste sur place (plongée).")]
    private float flottabilite = 0.4f;
    [SerializeField, Tooltip("Marge pour sortir de l'eau, évite d'alterner nage/chute à la surface (m).")]
    private float margeSortie = 0.15f;

    private WaterVolume eau;
    private Collider zone;
    private XROrigin origine;
    private CharacterController corps;
    private GravityProvider gravite;
    private ContinuousMoveProvider deplacement;

    private bool nage;
    private bool graviteInitiale;
    private float vitesseMarche;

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
        float poitrine = tete.y - hauteurPoitrine;
        bool dansLEau = auDessusDeLEau && poitrine < surface + (nage ? margeSortie : 0f);

        if (dansLEau != nage)
            Changer(dansLEau);

        float enfoncement = surface - poitrine;
        if (nage && flottabilite > 0f && enfoncement > 0f)
            Deplacer(Vector3.up * Mathf.Min(flottabilite * Time.deltaTime, enfoncement));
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
