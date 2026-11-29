using System.Collections.Generic;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

// À mettre avec NageJoueur (sur EauJour). Deux façons de nager, utilisables ensemble :
// - joystick : NageJoueur déplace le joueur vers le regard, et les mains virtuelles font une brasse animée ;
// - vrai geste : une main qui pousse l'eau envoie le joueur dans le sens opposé (en 3D), comme une vraie brasse.
[DisallowMultipleComponent]
[RequireComponent(typeof(NageJoueur))]
public sealed class BrasseJoueur : MonoBehaviour
{
    [Header("Vrai geste de brasse")]
    [SerializeField, Tooltip("Vitesse gagnée (m/s) par mètre de main qui pousse l'eau.")]
    private float puissanceGeste = 4f;
    [SerializeField, Range(0f, 1f), Tooltip("Force d'une main de profil ou à l'envers (retour des bras), par rapport à la paume qui pousse.")]
    private float efficaciteRetour = 0.15f;
    [SerializeField, Tooltip("Une main jusqu'à cette hauteur au-dessus de l'eau (m) pousse encore.")]
    private float margeMainHorsEau = 0.1f;
    [SerializeField, Tooltip("En dessous de cette vitesse de main (m/s), le geste ne propulse pas.")]
    private float vitesseMinMain = 0.3f;
    [SerializeField, Tooltip("Vitesse maximale obtenue par le geste (m/s).")]
    private float vitesseMaxGeste = 3f;
    [SerializeField, Tooltip("Freinage de l'eau : plus c'est grand, plus l'élan s'arrête vite (1/s).")]
    private float freinage = 1.5f;

    [Header("Brasse animée (joystick)")]
    [SerializeField, Tooltip("Durée d'un mouvement de brasse complet (s).")]
    private float dureeCycle = 1.4f;
    [SerializeField, Tooltip("Taille du mouvement des mains.")]
    private float amplitude = 1f;
    [SerializeField, Tooltip("Vitesse de la tête (m/s) à partir de laquelle on considère qu'on nage (sert surtout au simulateur sur PC).")]
    private float vitesseTeteMin = 0.6f;
    [SerializeField, Tooltip("Rotation des paumes vers l'extérieur quand on écarte les bras (degrés). Négatif si elles tournent du mauvais côté.")]
    private float angleOuverture = 90f;

    // Trajet du poignet droit, repère de la tête (x droite, y haut, z devant) ; la gauche est en miroir.
    // Les yeux flottent ~8 cm au-dessus de l'eau (NageJoueur) : y ≈ -0.08 met le poignet à la surface,
    // donc la main à moitié dans l'eau ; on descend un peu en ramenant les mains vers la poitrine.
    private static readonly Vector3 BrasTendus = new Vector3(0.08f, -0.10f, 0.55f);
    private static readonly Vector3 Ecartes = new Vector3(0.35f, -0.08f, 0.40f);
    private static readonly Vector3 Ramenes = new Vector3(0.12f, -0.16f, 0.18f);
    // Yeux à moins de cette profondeur (m) : on nage en surface, brasse à l'horizontale.
    private const float ProfondeurBrasseSurface = 0.3f;

    private sealed class Main
    {
        public Transform manette;
        public MainVirtuelle virtuelle; // null avec le rig sans mains : pas d'animation, mais le geste marche
        public Vector3 decalageInitial;
        public Vector3 rotationInitiale;
        public Transform poignet;       // os placé par MainVirtuelle
        public Transform prise;         // repère PriseMain : Z = côté pouce, Y = dos de la main
        public float signe;             // +1 droite, -1 gauche
        public Vector3 positionPrecedente;
        public bool initialisee;
        public Vector3 positionMondePrecedente;
    }

    [Header("Eau poussée à la surface")]
    [SerializeField, Tooltip("Distance à la surface (m) jusqu'à laquelle une main pousse l'eau (de moins en moins en profondeur).")]
    private float hauteurRemous = 0.35f;
    [SerializeField, Tooltip("Vitesse (m/s) à partir de laquelle une main pousse l'eau.")]
    private float vitesseRemousMin = 0.1f;
    [SerializeField, Tooltip("Quantité d'eau déplacée : hauteur de la bosse (m) par mètre parcouru dans l'eau.")]
    private float puissanceRemous = 0.3f;

    private WaterVolume eau;

    private readonly List<Main> mains = new List<Main>();
    private NageJoueur nage;
    private XROrigin origine;
    private CharacterController corps;
    private ContinuousMoveProvider deplacement;
    private Transform tete;
    private Vector3 elan;
    private Vector3 enAttente; // petits déplacements cumulés
    private float phase;
    private float poidsAnimation;
    private Vector3 positionTetePrecedente;

    private void Start()
    {
        nage = GetComponent<NageJoueur>();
        eau = GetComponent<WaterVolume>();
        origine = FindFirstObjectByType<XROrigin>();
        if (origine == null)
            return;

        tete = origine.Camera.transform;
        positionTetePrecedente = tete.position;
        corps = origine.GetComponent<CharacterController>();
        deplacement = origine.GetComponentInChildren<ContinuousMoveProvider>();

        var virtuelles = origine.GetComponentsInChildren<MainVirtuelle>(true);
        if (virtuelles.Length > 0)
        {
            foreach (var v in virtuelles)
                mains.Add(new Main
                {
                    manette = v.transform, virtuelle = v,
                    decalageInitial = v.decalagePosition, rotationInitiale = v.decalageRotation,
                    poignet = MainVirtuelle.TrouverOs(v.modele, v.cote, "Wrist"),
                    prise = TrouverEnfant(v.modele, "PriseMain"),
                    signe = v.cote == MainVirtuelle.Cote.Gauche ? -1f : 1f
                });
        }
        else
        {
            foreach (var suivi in origine.GetComponentsInChildren<TrackedPoseDriver>(true))
                if (suivi.transform != tete)
                    mains.Add(new Main { manette = suivi.transform, signe = suivi.name.Contains("Left") ? -1f : 1f });
        }
    }

    private void Update()
    {
        if (origine == null || Time.deltaTime <= 0f)
            return;

        bool dansLEau = nage.EnTrainDeNager;
        PropulserParLeGeste(dansLEau);
        AnimerLesMains(dansLEau);
        FaireDesRemous();
    }

    // Une main (vraie ou animée) qui traverse la surface pousse l'eau : elle monte devant et se creuse derrière ;
    // la simulation de RemousEau en fait des vaguelettes.
    private void FaireDesRemous()
    {
        if (eau == null)
            return;

        foreach (var main in mains)
        {
            Vector3 position = main.poignet != null ? main.poignet.position : main.manette.position;
            Pousser(position, main.positionMondePrecedente, 0.05f);
            main.positionMondePrecedente = position;
        }
    }

    private void Pousser(Vector3 position, Vector3 precedente, float rayon)
    {
        Vector3 deplacement = position - precedente;
        deplacement.y = 0f;
        float distance = deplacement.magnitude;
        if (distance < vitesseRemousMin * Time.deltaTime || distance > 1f) // immobile, ou téléporté
            return;
        float ecartSurface = Mathf.Abs(position.y - eau.GetWaterLevel(position));
        if (ecartSurface > hauteurRemous)
            return;

        // Plus la main est loin de la surface, moins elle la soulève.
        Vector3 direction = deplacement / distance;
        float hauteur = distance * puissanceRemous * (1f - ecartSurface / hauteurRemous);
        RemousEau.Ajouter(position + direction * rayon, hauteur, rayon);
        RemousEau.Ajouter(position - direction * rayon, -hauteur, rayon);
    }

    private void OnDisable()
    {
        foreach (var main in mains)
            if (main.virtuelle != null)
            {
                main.virtuelle.decalagePosition = main.decalageInitial;
                main.virtuelle.decalageRotation = main.rotationInitiale;
            }
    }

    // Vrai geste : comme dans l'eau, une main qui pousse l'eau envoie le joueur dans le sens opposé
    // (ramener les mains vers soi → on avance, pousser vers le bas → on monte, vers l'arrière → on avance).
    // La paume compte : tournée vers le mouvement elle pousse fort, de profil (retour des bras) presque pas.
    // Seule une main dans l'eau pousse. Les positions sont prises dans le repère du XR Origin :
    // se déplacer ou tourner ne compte pas comme un geste.
    private void PropulserParLeGeste(bool dansLEau)
    {
        float dt = Time.deltaTime;
        Vector3 poitrine = tete.position + Vector3.down * 0.3f;

        foreach (var main in mains)
        {
            Vector3 locale = origine.transform.InverseTransformPoint(main.manette.position);
            if (main.initialisee && dansLEau)
            {
                Vector3 vitesseMain = origine.transform.TransformDirection(locale - main.positionPrecedente) / dt;
                float vitesse = vitesseMain.magnitude;
                bool mainDansLEau = eau == null || main.manette.position.y < eau.GetWaterLevel(main.manette.position) + margeMainHorsEau;
                if (mainDansLEau && vitesse > vitesseMinMain && vitesse < 15f) // > 15 m/s : suivi perdu
                {
                    Vector3 direction = vitesseMain / vitesse;
                    float efficacite;
                    if (main.prise != null)
                    {
                        // Comme une rame : la paume tournée vers le mouvement pousse, la main de profil ou à l'envers glisse.
                        float face = Vector3.Dot(direction, -main.prise.up); // Y de PriseMain = dos de la main
                        efficacite = Mathf.Lerp(efficaciteRetour, 1f, Mathf.Clamp01(face));
                    }
                    else
                    {
                        // Sans repère de paume : le retour des bras (main qui s'éloigne de la poitrine) pousse peu.
                        Vector3 versMain = main.manette.position - poitrine;
                        float eloigne = versMain.sqrMagnitude > 0.0001f ? Vector3.Dot(direction, versMain.normalized) : 0f;
                        efficacite = eloigne > 0.3f ? efficaciteRetour : 1f;
                    }
                    Vector3 poussee = -vitesseMain / vitesse * ((vitesse - vitesseMinMain) * puissanceGeste * efficacite * dt);
                    nage.Pousser(poussee.y); // le vertical va dans l'élan de NageJoueur (freiné par l'eau, flottabilité)
                    poussee.y = 0f;
                    elan += poussee;
                }
            }
            main.positionPrecedente = locale;
            main.initialisee = true;
        }

        if (!dansLEau)
        {
            elan = Vector3.zero;
            return;
        }

        elan = Vector3.ClampMagnitude(elan, vitesseMaxGeste) * Mathf.Exp(-freinage * dt);
        if (elan.sqrMagnitude < 0.0001f)
            return;

        Vector3 mouvement = elan * dt;
        if (corps != null && corps.enabled)
        {
            // Le CharacterController ignore un pas plus court que minMoveDistance : on cumule.
            enAttente += mouvement;
            if (enAttente.magnitude < corps.minMoveDistance)
                return;
            corps.Move(enAttente);
            enAttente = Vector3.zero;
        }
        else
            origine.transform.position += mouvement;
    }

    // Quand on nage au joystick, les mains virtuelles quittent les manettes pour faire la brasse devant le joueur.
    private void AnimerLesMains(bool dansLEau)
    {
        float dt = Time.deltaTime;
        Vector2 joystick = Vector2.zero;
        if (deplacement != null && deplacement.enabled) // coupé dans l'eau par ChoixDeplacement
            joystick = deplacement.leftHandMoveInput.ReadValue() + deplacement.rightHandMoveInput.ReadValue();

        // Le simulateur XR (tests sur PC) déplace la tête sans passer par le joystick :
        // on anime aussi quand la tête avance d'elle-même, sans compter l'élan du vrai geste.
        Vector3 vitesseTete = (tete.position - positionTetePrecedente) / dt - elan;
        vitesseTete.y = 0f; // couler ou suivre la houle n'est pas nager
        positionTetePrecedente = tete.position;
        float vitesseNage = deplacement != null ? Mathf.Max(deplacement.moveSpeed, 0.1f) : 1.5f;
        float forceTete = vitesseTete.magnitude > vitesseTeteMin ? vitesseTete.magnitude / vitesseNage : 0f;

        float force = dansLEau ? Mathf.Clamp01(Mathf.Max(joystick.magnitude, forceTete)) : 0f;

        bool actif = force > 0.1f;
        poidsAnimation = Mathf.MoveTowards(poidsAnimation, actif ? 1f : 0f, dt * 3f);
        if (actif)
            phase = Mathf.Repeat(phase + dt / dureeCycle * Mathf.Lerp(0.6f, 1f, force), 1f);

        // En surface, la brasse se fait à l'horizontale (seul le cap de la tête compte) : les mains restent
        // à fleur d'eau même si on regarde un peu vers le bas. En plongée, elle suit tout le regard.
        bool enSurface = eau != null && tete.position.y - eau.GetWaterLevel(tete.position) > -ProfondeurBrasseSurface;
        Quaternion repere = enSurface ? Quaternion.Euler(0f, tete.eulerAngles.y, 0f) : tete.rotation;

        foreach (var main in mains)
        {
            if (main.virtuelle == null)
                continue;
            if (poidsAnimation <= 0f)
            {
                main.virtuelle.decalagePosition = main.decalageInitial;
                main.virtuelle.decalageRotation = main.rotationInitiale;
                continue;
            }

            Vector3 point = PointDeBrasse(phase) * amplitude;
            point.x *= main.signe;
            Vector3 cibleMonde = tete.position + repere * point;
            Vector3 decalageBrasse = main.manette.InverseTransformPoint(cibleMonde);
            main.virtuelle.decalagePosition = Vector3.Lerp(main.decalageInitial, decalageBrasse, poidsAnimation);

            if (main.poignet == null || main.prise == null)
                continue; // pas de repère de paume : seule la position suit la brasse

            // Paume voulue, repère de la tête : doigts devant, paume vers le bas, puis tournée vers l'extérieur.
            Vector3 dos = repere * Vector3.up, pouce = repere * Vector3.right * -main.signe;
            Quaternion paume = Quaternion.AngleAxis(main.signe * RoulisDeBrasse(phase) * angleOuverture, repere * Vector3.forward)
                               * Quaternion.LookRotation(pouce, dos);
            // Le poignet porte la paume : on retire l'écart fixe poignet → PriseMain, puis on passe dans le repère de la manette.
            Quaternion paumeDansPoignet = Quaternion.Inverse(main.poignet.rotation) * main.prise.rotation;
            Quaternion poignetVoulu = paume * Quaternion.Inverse(paumeDansPoignet);
            Quaternion decalageVoulu = Quaternion.Inverse(main.manette.rotation) * poignetVoulu;
            main.virtuelle.decalageRotation = Quaternion.Slerp(Quaternion.Euler(main.rotationInitiale), decalageVoulu, poidsAnimation).eulerAngles;
        }
    }

    // Rotation des paumes (1 = tournées vers l'extérieur) : on tourne en écartant, un peu vers l'intérieur
    // en ramenant, puis à plat pour retendre les bras.
    private static float RoulisDeBrasse(float t)
    {
        if (t < 0.35f)
            return Mathf.SmoothStep(0f, 1f, t / 0.2f);
        if (t < 0.6f)
            return Mathf.Lerp(1f, -0.25f, Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.25f));
        return Mathf.Lerp(-0.25f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
    }

    private static Transform TrouverEnfant(Transform parent, string nom)
    {
        if (parent == null)
            return null;
        foreach (var enfant in parent.GetComponentsInChildren<Transform>(true))
            if (enfant.name == nom)
                return enfant;
        return null;
    }

    // Brasse : bras tendus → on écarte (35 % du cycle) → on ramène vers la poitrine (25 %) → on retend (40 %).
    private static Vector3 PointDeBrasse(float t)
    {
        if (t < 0.35f)
            return Vector3.Lerp(BrasTendus, Ecartes, Mathf.SmoothStep(0f, 1f, t / 0.35f));
        if (t < 0.6f)
            return Vector3.Lerp(Ecartes, Ramenes, Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.25f));
        return Vector3.Lerp(Ramenes, BrasTendus, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
    }
}
