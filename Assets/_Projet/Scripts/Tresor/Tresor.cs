using System.Collections;
using UnityEngine;

/// <summary>
/// Coffre au trésor caché au fond de l'eau, dans un endroit très sombre.
/// - Plus le joueur est proche, plus il brille (lumière dorée, halo qui pulse, étincelles qui montent) et plus on
///   entend son scintillement (son 3D généré par le code, aucun fichier).
/// - La montre (BoussoleTresor) pointe vers lui une fois la clé achetée.
/// - Le bout de la clé (CleTresor) près de la serrure : le coffre s'ouvre, puis l'écran de victoire apparaît.
/// Placé dans 01_Bateau par Outils → Noah → Trésor caché.
/// </summary>
public class Tresor : MonoBehaviour
{
    public static Tresor Instance { get; private set; }

    [Header("Coffre")]
    [Tooltip("Couvercle : son origine est sur la charnière, il s'ouvre en tournant autour de son axe X.")]
    public Transform couvercle;
    public float angleOuverture = -100f;
    [Tooltip("Point de la serrure (devant le coffre).")]
    public Transform serrure;
    [Tooltip("Distance (m) entre le bout de la clé et la serrure pour ouvrir.")]
    public float rayonSerrure = 0.15f;

    [Header("Effets quand on est proche")]
    [Tooltip("Au-delà, aucun effet (m).")]
    public float distanceEffets = 30f;
    [Tooltip("En deçà, effets au maximum (m).")]
    public float distancePleine = 3f;
    public Color couleur = new Color(1f, 0.78f, 0.3f);
    public float intensiteLumiere = 2f;
    [Tooltip("Sphères du halo (shader Projet/Lueur), dont l'intensité suit la distance.")]
    public Renderer[] halos;
    [Tooltip("Matériau des étincelles (particules additives).")]
    public Material materiauEtincelles;
    [Tooltip("Matériau blanc de l'écran de victoire (sphère vue de l'intérieur).")]
    public Material materiauEcranBlanc;
    public float volumeSon = 0.8f;

    public bool Ouvert { get; private set; }

    Light lumiere;
    ParticleSystem etincelles;
    AudioSource son;
    Transform oeil;
    MaterialPropertyBlock bloc;
    float[] intensitesHalo;

    void Awake()
    {
        Instance = this;
        bloc = new MaterialPropertyBlock();
        CreerLumiere();
        CreerEtincelles();
        CreerSon();
        if (halos != null)
        {
            intensitesHalo = new float[halos.Length];
            for (int i = 0; i < halos.Length; i++)
                intensitesHalo[i] = halos[i] != null && halos[i].sharedMaterial.HasProperty("_Intensite") ? halos[i].sharedMaterial.GetFloat("_Intensite") : 1f;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void CreerLumiere()
    {
        var go = new GameObject("LumiereTresor");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.9f, 0.3f);
        lumiere = go.AddComponent<Light>();
        lumiere.type = LightType.Point;
        lumiere.color = couleur;
        lumiere.range = 7f;
        lumiere.intensity = 0f;
        lumiere.shadows = LightShadows.None;
        lumiere.enabled = false;
    }

    void CreerEtincelles()
    {
        var go = new GameObject("Etincelles");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // vers le haut
        etincelles = go.AddComponent<ParticleSystem>();
        etincelles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = etincelles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(couleur, Color.white);
        main.maxParticles = 150;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var forme = etincelles.shape;
        forme.shapeType = ParticleSystemShapeType.Box;
        forme.scale = new Vector3(0.7f, 0.45f, 0.1f);
        var emission = etincelles.emission;
        emission.rateOverTime = 0f;
        var taille = etincelles.sizeOverLifetime;
        taille.enabled = true;
        taille.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
        var rendu = go.GetComponent<ParticleSystemRenderer>();
        rendu.sharedMaterial = materiauEtincelles;
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        etincelles.Play();
    }

    // Scintillement : clochettes aléatoires (gamme pentatonique) qui résonnent, sur une boucle de 6 s, + un souffle grave.
    void CreerSon()
    {
        const int frequence = 22050;
        const float duree = 6f;
        int n = (int)(frequence * duree);
        var donnees = new float[n];
        var alea = new System.Random(2026);
        float[] notes = { 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f, 2093f, 2349.3f, 2637f };
        for (int k = 0; k < 26; k++)
        {
            int debut = alea.Next(0, n);
            float f = notes[alea.Next(notes.Length)];
            float amp = 0.05f + 0.07f * (float)alea.NextDouble();
            int longueur = (int)(frequence * 1.6f);
            for (int i = 0; i < longueur; i++)
            {
                float t = i / (float)frequence;
                float env = Mathf.Exp(-t * 3.2f) * Mathf.Min(1f, t * 400f);
                float v = amp * env * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t));
                donnees[(debut + i) % n] += v; // la boucle se referme sans coupure
            }
        }
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)frequence;
            donnees[i] += 0.04f * Mathf.Sin(2f * Mathf.PI * 110f * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / duree));
            donnees[i] = Mathf.Clamp(donnees[i], -1f, 1f);
        }
        var clip = AudioClip.Create("ScintillementTresor", n, 1, frequence, false);
        clip.SetData(donnees, 0);

        son = gameObject.AddComponent<AudioSource>();
        son.clip = clip;
        son.loop = true;
        son.spatialBlend = 1f;
        son.rolloffMode = AudioRolloffMode.Linear;
        son.minDistance = 2f;
        son.maxDistance = distanceEffets + 5f;
        son.dopplerLevel = 0f;
        son.volume = volumeSon;
        son.playOnAwake = false;
        son.Play();
    }

    void Update()
    {
        if (oeil == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            oeil = cam.transform;
        }

        // Effets selon la distance (0 loin, 1 tout près).
        float d = Vector3.Distance(oeil.position, transform.position);
        float k = 1f - Mathf.Clamp01((d - distancePleine) / Mathf.Max(0.1f, distanceEffets - distancePleine));
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 2.4f);
        lumiere.enabled = k > 0f;
        lumiere.intensity = intensiteLumiere * k * pulse * (Ouvert ? 2f : 1f);
        var emission = etincelles.emission;
        emission.rateOverTime = (Ouvert ? 60f : 25f) * k;
        if (halos != null)
            for (int i = 0; i < halos.Length; i++)
            {
                if (halos[i] == null) continue;
                halos[i].enabled = k > 0f;
                halos[i].GetPropertyBlock(bloc);
                bloc.SetFloat("_Intensite", intensitesHalo[i] * k);
                halos[i].SetPropertyBlock(bloc);
            }

        // La clé dans la serrure : le coffre s'ouvre.
        var cle = CleTresor.Instance;
        if (!Ouvert && cle != null && CleTresor.Achetee && serrure != null &&
            Vector3.Distance(cle.Bout, serrure.position) < rayonSerrure)
            StartCoroutine(Ouvrir());
    }

    /// Ouvre le coffre (aussi utilisable par les tests), puis affiche l'écran de victoire.
    public IEnumerator Ouvrir()
    {
        if (Ouvert) yield break;
        Ouvert = true;
        Sons.Jouer("ObjectifAtteint", transform.position);
        var cle = CleTresor.Instance;
        if (cle != null && cle.EstTenue) Haptique.Vibrer(cle.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>().firstInteractorSelecting, 1f, 0.4f);
        etincelles.Emit(80);

        Quaternion ferme = couvercle != null ? couvercle.localRotation : Quaternion.identity;
        Quaternion ouvert = ferme * Quaternion.Euler(angleOuverture, 0f, 0f);
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            float s = Mathf.SmoothStep(0f, 1f, t / 1.2f);
            if (couvercle != null) couvercle.localRotation = Quaternion.Slerp(ferme, ouvert, s);
            yield return null;
        }
        if (couvercle != null) couvercle.localRotation = ouvert;
        etincelles.Emit(120);
        yield return new WaitForSeconds(1.2f);
        EcranVictoire.Afficher(materiauEcranBlanc);
    }
}
