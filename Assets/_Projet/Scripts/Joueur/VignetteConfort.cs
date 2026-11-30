using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Vignette de confort (ligne « Vignette » du menu pause) : les bords de la vue s'assombrissent quand le joueur
/// est déplacé par le jeu (nage, propulseur, marche au joystick), pour réduire le mal des transports.
/// Les mouvements de la tête dans la pièce ne comptent pas : on mesure seulement le déplacement du XR Origin.
/// Choix : Aucune, Faible, Forte. Le choix est gardé (PlayerPrefs), même après Recommencer.
/// À mettre sur le XR Origin ; « rendu » est le maillage TunnelingVignette (sample XRI) placé sous la caméra.
/// </summary>
public class VignetteConfort : MonoBehaviour, IOptionMenu
{
    public enum Force { Aucune = 0, Faible = 1, Forte = 2 }

    const string Cle = "Options.Vignette";
    public Force force = Force.Aucune;

    [Tooltip("Maillage de la vignette (TunnelingVignette), enfant de la caméra.")]
    public Renderer rendu;
    [Tooltip("Ouverture de la vue à pleine vitesse pour Faible et Forte (1 = aucune vignette).")]
    public Vector2 ouvertureMin = new Vector2(0.8f, 0.6f);
    [Tooltip("Vitesse (m/s) où la vignette commence, puis où elle est complète.")]
    public Vector2 vitesses = new Vector2(0.4f, 2.5f);
    [Tooltip("Temps pour se fermer, puis pour se rouvrir (s).")]
    public Vector2 temps = new Vector2(0.15f, 0.4f);
    public float adoucissement = 0.2f;

    static readonly int IdOuverture = Shader.PropertyToID("_ApertureSize");
    static readonly int IdAdoucissement = Shader.PropertyToID("_FeatheringEffect");

    Transform origine;
    Vector3 positionPrecedente;
    float intensite;
    MaterialPropertyBlock bloc;

    public string Titre => "Vignette";
    public string[] Choix => new[] { "Aucune", "Faible", "Forte" };
    public int ChoixActuel => (int)force;
    public int Ordre => 1;

    public void Choisir(int index)
    {
        force = (Force)Mathf.Clamp(index, 0, 2);
        PlayerPrefs.SetInt(Cle, (int)force);
        if (force == Force.Aucune) Cacher();
    }

    void Awake()
    {
        force = (Force)Mathf.Clamp(PlayerPrefs.GetInt(Cle, (int)force), 0, 2);
        var rig = GetComponentInParent<XROrigin>();
        origine = rig != null ? rig.transform : transform;
        positionPrecedente = origine.position;
        bloc = new MaterialPropertyBlock();
        Cacher();
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || rendu == null) return; // menu pause

        Vector3 deplacement = origine.position - positionPrecedente;
        positionPrecedente = origine.position;
        if (force == Force.Aucune) return;
        if (deplacement.sqrMagnitude > 4f) deplacement = Vector3.zero; // téléportation : pas de vignette

        // La houle et le bateau bougent surtout à la verticale : elle compte moitié moins.
        Vector3 v = deplacement / dt;
        float vitesse = new Vector2(v.x, v.z).magnitude + 0.5f * Mathf.Abs(v.y);
        float cible = Mathf.InverseLerp(vitesses.x, vitesses.y, vitesse);
        float duree = cible > intensite ? temps.x : temps.y;
        intensite = Mathf.MoveTowards(intensite, cible, dt / Mathf.Max(0.01f, duree));

        if (intensite <= 0.001f) { Cacher(); return; }
        float min = force == Force.Faible ? ouvertureMin.x : ouvertureMin.y;
        rendu.GetPropertyBlock(bloc);
        bloc.SetFloat(IdOuverture, Mathf.Lerp(1f, min, intensite));
        bloc.SetFloat(IdAdoucissement, adoucissement);
        rendu.SetPropertyBlock(bloc);
        rendu.enabled = true;
    }

    void Cacher()
    {
        intensite = 0f;
        if (rendu != null) rendu.enabled = false;
    }
}
