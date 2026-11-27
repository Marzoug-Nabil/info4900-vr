using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

// À mettre sur l'eau (EauJour). Quand le menton du joueur touche la surface :
// plus de gravité, le joystick de marche fait nager dans la direction du regard,
// le joueur flotte en suivant une partie de la houle (yeux toujours hors de l'eau),
// et remonte doucement s'il est plus profond. En tombant dans l'eau (saut du bateau), il s'enfonce
// avec sa vitesse de chute, freiné par l'eau, puis remonte. Les brasses (BrasseJoueur) donnent de l'élan vertical.
[DisallowMultipleComponent]
[RequireComponent(typeof(WaterVolume))]
public sealed class NageJoueur : MonoBehaviour
{
    [SerializeField, Tooltip("Distance entre les yeux et le menton (m). On nage dès que le menton touche l'eau, et au repos l'eau arrive au menton.")]
    private float hauteurMenton = 0.08f;
    [SerializeField, Range(0f, 1f), Tooltip("Part de la houle suivie par la tête (1 = toute la vague, moins = plus confortable).")]
    private float suiviVagues = 0.75f;
    [SerializeField, Tooltip("Hauteur minimale des yeux au-dessus de l'eau quand on flotte (m).")]
    private float margeYeux = 0.04f;
    [SerializeField, Tooltip("Temps de réaction de la flottaison (s) : plus petit = suit plus vite, plus grand = plus doux.")]
    private float lissage = 0.15f;
    [SerializeField, Tooltip("Vitesse de nage avec le joystick (m/s).")]
    private float vitesseNage = 1.5f;
    [SerializeField, Tooltip("Vitesse de remontée vers la surface quand on ne nage pas (m/s). 0 = on reste sur place (plongée).")]
    private float flottabilite = 0.8f;
    [SerializeField, Tooltip("Marge pour sortir de l'eau, évite d'alterner nage/chute à la surface (m).")]
    private float margeSortie = 0.15f;
    [SerializeField, Tooltip("Profondeur du menton (m) jusqu'à laquelle on flotte en surface ; plus bas, on plonge.")]
    private float zoneSurface = 0.3f;
    [SerializeField, Tooltip("Freinage de l'eau sur la vitesse verticale (m/s²) : plus grand = on s'enfonce moins en sautant.")]
    private float freinEau = 8f;
    [SerializeField, Tooltip("Vitesse verticale maximale (m/s), en tombant dans l'eau ou avec les brasses.")]
    private float vitesseVerticaleMax = 8f;

    private WaterVolume eau;
    private Collider zone;
    private XROrigin origine;
    private CharacterController corps;
    private GravityProvider gravite;
    private ContinuousMoveProvider deplacement;

    private bool nage;
    private bool graviteInitiale;
    private float vitesseMarche;
    private float minMoveInitial;
    private float niveauMoyen = float.NaN;       // niveau de l'eau lissé (sans les vagues)
    private float hauteurPrecedente = float.NaN; // hauteur de la tête à la fin de l'image précédente
    private float plongeeJusqua;

    private const float DureeMoyenne = 3f;       // s, plus long qu'une vague
    private const float VitessePlongee = 0.5f;   // m/s vers le bas venant du joueur = il veut plonger

    private float vitesseVerticale; // élan vertical (> 0 : monte), freiné par l'eau

    public bool EnTrainDeNager => nage;
    public float VitesseVerticale => vitesseVerticale;

    /// Brasse (BrasseJoueur) : ajoute de l'élan vers le haut (ou vers le bas si négatif).
    public void Pousser(float vitesseVersLeHaut)
    {
        vitesseVerticale = Mathf.Clamp(vitesseVerticale + vitesseVersLeHaut, -vitesseVerticaleMax, vitesseVerticaleMax);
    }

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
            return;

        float dt = Time.deltaTime;
        niveauMoyen = float.IsNaN(niveauMoyen) ? surface : Mathf.Lerp(niveauMoyen, surface, 1f - Mathf.Exp(-dt / DureeMoyenne));

        // La tête descend d'elle-même (joystick, brasse, se baisser) : on la laisse plonger un moment.
        if (!float.IsNaN(hauteurPrecedente) && tete.y - hauteurPrecedente < -VitessePlongee * dt)
            plongeeJusqua = Time.time + 0.4f;

        float enfoncement = surface - menton; // > 0 : menton sous l'eau
        bool sousLaSurface = vitesseVerticale < -0.05f || enfoncement >= zoneSurface || Time.time < plongeeJusqua;
        if (sousLaSurface)
        {
            // Élan (chute, brasse) freiné par l'eau ; ensuite la flottabilité fait remonter vers la surface.
            vitesseVerticale = Mathf.MoveTowards(vitesseVerticale, enfoncement > 0f ? flottabilite : 0f, freinEau * dt);
            Deplacer(Vector3.up * (vitesseVerticale * dt));
        }
        else
        {
            vitesseVerticale = 0f;
            // Flotte en suivant une partie de la houle (confort), sans que les yeux passent sous l'eau.
            float cible = niveauMoyen + suiviVagues * (surface - niveauMoyen);
            // Pas trop haut non plus dans les creux : sinon on sortirait de l'eau et on retomberait.
            cible = Mathf.Clamp(cible, surface + margeYeux - hauteurMenton, surface + margeSortie * 0.5f);
            Deplacer(Vector3.up * ((cible - menton) * (1f - Mathf.Exp(-dt / Mathf.Max(lissage, 0.01f)))));
        }

        hauteurPrecedente = origine.Camera.transform.position.y;
    }

    private void OnDisable()
    {
        if (nage)
            Changer(false);
    }

    private void Changer(bool entrer)
    {
        nage = entrer;
        niveauMoyen = hauteurPrecedente = float.NaN;
        plongeeJusqua = 0f;
        if (entrer)
        {
            graviteInitiale = gravite.useGravity;
            vitesseMarche = deplacement.moveSpeed;
        }
        if (corps != null)
        {
            // Sinon le CharacterController ignore les petits mouvements de la houle (< 1 mm par image).
            if (entrer)
                minMoveInitial = corps.minMoveDistance;
            corps.minMoveDistance = entrer ? 0f : minMoveInitial;
        }

        // On entre dans l'eau avec sa vitesse de chute (saut du bateau) : on s'enfonce, puis on remonte.
        float chute = corps != null && corps.enabled ? corps.velocity.y : 0f;
        vitesseVerticale = entrer ? Mathf.Clamp(chute, -vitesseVerticaleMax, 0f) : 0f;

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
