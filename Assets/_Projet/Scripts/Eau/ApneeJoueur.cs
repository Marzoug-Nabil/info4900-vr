using System.Collections.Generic;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Apnée (à mettre sur EauJour) : la tête ne peut rester sous l'eau que dureeApnee secondes,
// ou dureeBouteille avec la bouteille d'oxygène (BouteilleOxygene, la montre affiche alors le temps restant).
// Le corps prévient, au même nombre de secondes avant la fin avec ou sans bouteille :
//   - secondesCoeur avant la fin : battement de cœur entendu et senti dans les manettes, de plus en plus rapide ;
//   - secondesVision avant la fin : la vue se rétrécit et s'assombrit par les bords ;
//   - à 0 : la vue devient noire et on se réveille sur le bateau (PlayerSpawnPoint), ou à la surface
//     s'il n'y a pas de bateau dans la scène, en reprenant son souffle (le filet perd ses poissons).
// En surface, une grande inspiration et le souffle se recharge en dureeRecharge secondes.
[DisallowMultipleComponent]
[RequireComponent(typeof(WaterVolume))]
public sealed class ApneeJoueur : MonoBehaviour
{
    [SerializeField, Tooltip("Temps maximum la tête sous l'eau, sans bouteille (s).")]
    private float dureeApnee = 40f;
    [SerializeField, Tooltip("Temps maximum la tête sous l'eau avec la bouteille d'oxygène (s).")]
    private float dureeBouteille = 150f;
    [SerializeField, Tooltip("Temps pour reprendre tout son souffle à la surface (s).")]
    private float dureeRecharge = 3f;
    [SerializeField, Tooltip("Secondes restantes à partir desquelles on entend son cœur.")]
    private float secondesCoeur = 20f;
    [SerializeField, Tooltip("Secondes restantes à partir desquelles la vue se rétrécit.")]
    private float secondesVision = 10f;
    [SerializeField, Tooltip("Shader Hidden/VisionApnee (assigné par l'outil, pour qu'il soit inclus dans le build).")]
    private Shader vision;
    [SerializeField, Tooltip("Vide = son provisoire généré par le code.")]
    private AudioClip battement;
    [SerializeField, Tooltip("Vide = son provisoire généré par le code.")]
    private AudioClip inspiration;

    private const float DistanceVoile = 0.1f;    // m devant les yeux
    private const float DemiTailleVoile = 0.3f;  // couvre ~140° de champ de vision
    private const float DureeEvanouissement = 1.5f;
    private const float DureeReveil = 1f;

    private enum Etat { Normal, Evanouissement, Reveil }

    private static readonly int IdOuverture = Shader.PropertyToID("_Ouverture");
    private static readonly int IdIntensite = Shader.PropertyToID("_Intensite");
    private static readonly int IdNoir = Shader.PropertyToID("_Noir");
    private static readonly int IdEtendue = Shader.PropertyToID("_Etendue");

    private readonly List<NearFarInteractor> manettes = new List<NearFarInteractor>();
    private WaterVolume eau;
    private XROrigin origine;
    private Transform tete;
    private CharacterController corps;
    private AudioSource source;
    private GameObject voile;
    private Material materiauVoile;

    private Etat etat;
    private float souffle;
    private float noir;
    private bool sousLEau;
    private bool etaitSousLEau;
    private float prochainBattement;
    private float dureeActuelle;

    /// Appelé quand le joueur se noie, juste avant son réveil (ex. le filet perd ses poissons).
    public static event System.Action Noyade;

    /// Temps maximum sous l'eau en ce moment (avec ou sans bouteille).
    public float DureeMax => BouteilleOxygene.Equipee ? dureeBouteille : dureeApnee;
    /// Souffle restant, de 0 (vide) à 1 (plein).
    public float Souffle => DureeMax > 0f ? souffle / DureeMax : 1f;
    /// Secondes restantes sous l'eau (affichées par la montre).
    public float SecondesRestantes => dureeActuelle != DureeMax ? DureeMax : souffle; // bouteille achetée cette image : déjà le plein
    public bool TeteSousLEau => sousLEau;

    private void Start()
    {
        eau = GetComponent<WaterVolume>();
        souffle = dureeActuelle = DureeMax;
        origine = FindFirstObjectByType<XROrigin>();
        if (origine == null)
            return;

        tete = origine.Camera.transform;
        corps = origine.GetComponent<CharacterController>();
        manettes.AddRange(origine.GetComponentsInChildren<NearFarInteractor>(true));

        // Sons « dans la tête » : pas de position dans l'espace.
        source = tete.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        if (battement == null)
            battement = CreerBattement();
        if (inspiration == null)
            inspiration = CreerInspiration();

        if (vision != null)
            CreerVoile();
        else
            Debug.LogWarning("ApneeJoueur : shader de vision manquant (relancer Outils → Issa → Créer l'eau).", this);
    }

    private void Update()
    {
        if (origine == null)
            return;

        float dt = Time.deltaTime;
        sousLEau = tete.position.y < eau.GetWaterLevel(tete.position);

        // Bouteille achetée (ou perdue) : on repart avec le plein.
        if (dureeActuelle != DureeMax)
            souffle = dureeActuelle = DureeMax;

        switch (etat)
        {
            case Etat.Normal:
                if (sousLEau)
                {
                    souffle = Mathf.Max(0f, souffle - dt);
                    if (souffle <= 0f)
                        etat = Etat.Evanouissement;
                }
                else
                {
                    // Grande inspiration en sortant la tête, si on a vraiment manqué d'air.
                    // (sans bouteille : après 12 s sous l'eau ; avec : seulement si on a entendu son cœur)
                    if (etaitSousLEau && souffle < (BouteilleOxygene.Equipee ? secondesCoeur : 0.7f * dureeApnee))
                        source.PlayOneShot(inspiration);
                    souffle = Mathf.Min(DureeMax, souffle + DureeMax / Mathf.Max(dureeRecharge, 0.01f) * dt);
                }
                break;

            case Etat.Evanouissement:
                noir = Mathf.Min(1f, noir + dt / DureeEvanouissement);
                if (noir >= 1f)
                {
                    SeReveiller();
                    etat = Etat.Reveil;
                }
                break;

            case Etat.Reveil:
                noir = Mathf.Max(0f, noir - dt / DureeReveil);
                if (noir <= 0f)
                    etat = Etat.Normal;
                break;
        }

        etaitSousLEau = sousLEau;
        FaireBattreLeCoeur();
        MettreAJourLaVue();
    }

    private void OnDisable()
    {
        if (voile != null)
            voile.SetActive(false);
    }

    private void OnDestroy()
    {
        if (voile != null)
            Destroy(voile);
        if (materiauVoile != null)
            Destroy(materiauVoile);
    }

    // Le cœur s'entend et se sent dans les manettes, de plus en plus vite et fort ; il se calme en reprenant son souffle.
    private void FaireBattreLeCoeur()
    {
        if (souffle >= secondesCoeur || Time.time < prochainBattement)
            return;

        float k = 1f - souffle / Mathf.Max(secondesCoeur, 0.01f); // 0 au début, 1 quand il n'y a plus d'air
        source.PlayOneShot(battement, Mathf.Lerp(0.35f, 1f, k));
        foreach (var manette in manettes)
            Haptique.Vibrer(manette, Mathf.Lerp(0.15f, 0.6f, k), 0.08f);
        prochainBattement = Time.time + Mathf.Lerp(1.2f, 0.45f, k);
    }

    // La vue se rétrécit et s'assombrit par les bords ; noir complet à l'évanouissement.
    private void MettreAJourLaVue()
    {
        if (voile == null)
            return;

        float k = Mathf.Clamp01(1f - souffle / Mathf.Max(secondesVision, 0.01f));
        bool visible = k > 0f || noir > 0f;
        if (voile.activeSelf != visible)
            voile.SetActive(visible); // caché quand inutile : rien à dessiner
        if (!visible)
            return;

        materiauVoile.SetFloat(IdIntensite, k);
        materiauVoile.SetFloat(IdOuverture, Mathf.Lerp(2f, 0.35f, k)); // de ~63° à ~19° de champ resté clair
        materiauVoile.SetFloat(IdNoir, noir);
    }

    private void SeReveiller()
    {
        bool actif = corps != null && corps.enabled;
        if (actif)
            corps.enabled = false; // sinon le CharacterController annule le déplacement

        // Point de départ du bateau (placé par Aaron) ; sans bateau, à la surface juste au-dessus de soi.
        GameObject depart = GameObject.Find("PlayerSpawnPoint");
        if (depart != null)
        {
            origine.transform.SetPositionAndRotation(depart.transform.position, depart.transform.rotation);
        }
        else
        {
            Vector3 position = tete.position;
            position.y = eau.GetWaterLevel(position) + 0.12f; // yeux juste au-dessus de l'eau
            origine.MoveCameraToWorldLocation(position);
        }

        if (actif)
            corps.enabled = true;

        Noyade?.Invoke();

        souffle = DureeMax;
        source.PlayOneShot(inspiration);
    }

    private void CreerVoile()
    {
        voile = GameObject.CreatePrimitive(PrimitiveType.Quad);
        voile.name = "VoileApnee";
        Destroy(voile.GetComponent<Collider>());
        voile.transform.SetParent(tete, false);
        voile.transform.localPosition = new Vector3(0f, 0f, DistanceVoile);
        voile.transform.localScale = new Vector3(DemiTailleVoile * 2f, DemiTailleVoile * 2f, 1f);

        materiauVoile = new Material(vision);
        materiauVoile.SetFloat(IdEtendue, DemiTailleVoile / DistanceVoile);
        var rendu = voile.GetComponent<MeshRenderer>();
        rendu.sharedMaterial = materiauVoile;
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        voile.SetActive(false);
    }

    // ---------- Sons provisoires (à remplacer par de vrais sons d'Ayoube dans l'Inspector) ----------

    private const int Frequence = 22050;

    // « Boum-boum » grave : deux coups sourds.
    private static AudioClip CreerBattement()
    {
        var donnees = new float[(int)(0.6f * Frequence)];
        AjouterCoup(donnees, 0f, 0.9f);
        AjouterCoup(donnees, 0.26f, 0.6f);
        var clip = AudioClip.Create("BattementCoeur", donnees.Length, 1, Frequence, false);
        clip.SetData(donnees, 0);
        return clip;
    }

    private static void AjouterCoup(float[] donnees, float debut, float force)
    {
        float phase = 0f;
        int premier = (int)(debut * Frequence);
        for (int i = premier; i < donnees.Length; i++)
        {
            float t = (i - premier) / (float)Frequence;
            if (t > 0.2f)
                break;
            phase += 2f * Mathf.PI * Mathf.Lerp(65f, 40f, t / 0.2f) / Frequence;
            float enveloppe = Mathf.Exp(-t / 0.05f) * (1f - Mathf.Exp(-t / 0.004f));
            donnees[i] += force * Mathf.Sin(phase) * enveloppe;
        }
    }

    // Souffle qu'on aspire : bruit filtré qui monte puis s'arrête.
    private static AudioClip CreerInspiration()
    {
        var donnees = new float[(int)(1.1f * Frequence)];
        var hasard = new System.Random(1);
        float filtre = 0f;
        for (int i = 0; i < donnees.Length; i++)
        {
            float t = i / (float)Frequence;
            float enveloppe = t < 0.8f ? Mathf.SmoothStep(0f, 1f, t / 0.8f) : 1f - (t - 0.8f) / 0.3f;
            float bruit = (float)(hasard.NextDouble() * 2.0 - 1.0);
            filtre += Mathf.Lerp(0.05f, 0.25f, t / 1.1f) * (bruit - filtre);
            donnees[i] = filtre * Mathf.Clamp01(enveloppe) * 1.5f;
        }
        var clip = AudioClip.Create("Inspiration", donnees.Length, 1, Frequence, false);
        clip.SetData(donnees, 0);
        return clip;
    }
}
