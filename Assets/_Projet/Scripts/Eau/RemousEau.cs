using System.Collections.Generic;
using UnityEngine;

// Simulation physique des vaguelettes autour du joueur (équation des ondes, sur le GPU).
// Ce qui pousse l'eau (mains, corps, et plus tard poissons ou flèches) appelle RemousEau.Ajouter ;
// l'eau propage ensuite les vaguelettes d'elle-même : elles s'étalent, se croisent et s'amortissent.
// Le shader de l'eau lit le résultat (_RemousTex) pour l'éclairage et l'écume.
[DisallowMultipleComponent]
public sealed class RemousEau : MonoBehaviour
{
    private const int ImpulsionsMax = 24; // = IMPULSIONS_MAX dans SimulationRemous.shader

    [SerializeField, Tooltip("Shader Hidden/SimulationRemous (assigné par l'outil, pour qu'il soit inclus dans le build).")]
    private Shader simulation;
    [SerializeField, Tooltip("Côté de la zone simulée autour du joueur (m).")]
    private float taille = 12f;
    [SerializeField, Tooltip("Résolution de la simulation (pixels de côté).")]
    private int resolution = 256;
    [SerializeField, Tooltip("Pas de simulation par seconde : plus c'est haut, plus les vaguelettes vont vite.")]
    private float pasParSeconde = 30f;
    [SerializeField, Range(0.9f, 1f), Tooltip("Énergie gardée à chaque pas (1 = les vagues ne s'arrêtent jamais).")]
    private float amortissement = 0.985f;

    private static readonly int IdTexture = Shader.PropertyToID("_RemousTex");
    private static readonly int IdZone = Shader.PropertyToID("_RemousZone");
    private static readonly int IdPas = Shader.PropertyToID("_RemousPas");
    private static readonly int IdDecalage = Shader.PropertyToID("_Decalage");
    private static readonly int IdAmortissement = Shader.PropertyToID("_Amortissement");
    private static readonly int IdImpulsions = Shader.PropertyToID("_Impulsions");
    private static readonly int IdNombre = Shader.PropertyToID("_NbImpulsions");

    private static readonly List<Vector4> enAttente = new List<Vector4>();
    private static RemousEau actif;

    private readonly Vector4[] impulsions = new Vector4[ImpulsionsMax];
    private RenderTexture actuel, suivant;
    private Material materiau;
    private Transform suivi;
    private Vector2 centre;
    private bool centrePlace;
    private float accumulateur;

    /// Pousse l'eau au point donné (seuls x et z comptent). Hauteur positive = bosse, négative = creux (en mètres).
    public static void Ajouter(Vector3 position, float hauteur, float rayon = 0.1f)
    {
        if (actif == null || enAttente.Count >= ImpulsionsMax * 2)
            return;
        enAttente.Add(new Vector4(position.x, position.z, rayon, hauteur));
    }

    private void OnEnable()
    {
        if (simulation == null)
        {
            Debug.LogWarning("RemousEau : shader de simulation manquant (relancer Outils → Issa → Créer l'eau).", this);
            enabled = false;
            return;
        }

        var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf) ? RenderTextureFormat.RGHalf : RenderTextureFormat.ARGBHalf;
        actuel = Creer(format);
        suivant = Creer(format);
        materiau = new Material(simulation);
        actif = this;
    }

    private void OnDisable()
    {
        if (actif == this)
            actif = null;
        enAttente.Clear();
        Shader.SetGlobalVector(IdZone, Vector4.zero); // le shader de l'eau ignore alors les remous
        if (actuel != null) actuel.Release();
        if (suivant != null) suivant.Release();
        if (materiau != null) Destroy(materiau);
    }

    private void Update()
    {
        if (suivi == null)
        {
            if (Camera.main == null)
                return;
            suivi = Camera.main.transform;
        }

        float duree = 1f / pasParSeconde;
        accumulateur += Time.deltaTime;
        for (int i = 0; i < 3 && accumulateur >= duree; i++)
        {
            accumulateur -= duree;
            Pas();
        }
        accumulateur = Mathf.Min(accumulateur, duree); // pas de rattrapage infini après une saccade

        Shader.SetGlobalTexture(IdTexture, actuel);
        Shader.SetGlobalVector(IdZone, new Vector4(centre.x, centre.y, taille, 1f / taille));
        Shader.SetGlobalFloat(IdPas, 1f / resolution);
    }

    private void Pas()
    {
        // La zone suit le joueur, par sauts d'un pixel entier pour que l'eau ne glisse pas.
        float pixel = taille / resolution;
        var voulu = new Vector2(Mathf.Round(suivi.position.x / pixel) * pixel, Mathf.Round(suivi.position.z / pixel) * pixel);
        Vector2 decalage = centrePlace ? (voulu - centre) / taille : Vector2.zero;
        centre = voulu;
        centrePlace = true;

        int nombre = Mathf.Min(enAttente.Count, ImpulsionsMax);
        for (int i = 0; i < nombre; i++)
        {
            Vector4 p = enAttente[enAttente.Count - nombre + i]; // les plus récentes si trop nombreuses
            impulsions[i] = new Vector4((p.x - centre.x) / taille + 0.5f, (p.y - centre.y) / taille + 0.5f, p.z / taille, p.w);
        }
        enAttente.Clear();

        materiau.SetVector(IdDecalage, decalage);
        materiau.SetFloat(IdAmortissement, amortissement);
        materiau.SetVectorArray(IdImpulsions, impulsions);
        materiau.SetInt(IdNombre, nombre);
        Graphics.Blit(actuel, suivant, materiau);
        (actuel, suivant) = (suivant, actuel);
    }

    private RenderTexture Creer(RenderTextureFormat format)
    {
        var texture = new RenderTexture(resolution, resolution, 0, format)
        {
            name = "RemousEau",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.Create();
        Graphics.Blit(Texture2D.blackTexture, texture); // eau calme au départ
        return texture;
    }
}
