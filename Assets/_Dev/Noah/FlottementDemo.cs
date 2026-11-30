using NaughtyWaterBuoyancy;
using UnityEngine;

/// <summary>
/// Scène démo de Noah : le bateau flotte (monte, descend, roule et tangue doucement) et emmène le joueur.
/// Remplace FlottementBateau (Aaron) dans la démo seulement.
/// - Hauteur et inclinaison suivent l'eau d'Issa (4 points de la coque) + une houle lente.
/// - Le joueur suit le point du pont sous ses pieds, mais sa tête ne penche pas (évite le mal des transports).
///   Seulement s'il est sur le bateau : dans l'eau, il ne bouge pas avec lui.
/// </summary>
[DefaultExecutionOrder(-100)] // avant la locomotion du joueur
public class FlottementDemo : MonoBehaviour
{
    public WaterVolume eau;
    public Transform joueur;
    [Tooltip("Coque : sert à placer les 4 points qui lisent la hauteur de l'eau.")]
    public Renderer coque;

    [Header("Houle (amplitude, période en secondes)")]
    public float houle = 0.2f;
    public float periodeHoule = 7f;
    [Tooltip("Roulis (degrés) : penche à gauche et à droite.")]
    public float roulis = 1.5f;
    public float periodeRoulis = 9f;
    [Tooltip("Tangage (degrés) : avant et arrière.")]
    public float tangage = 0.8f;
    public float periodeTangage = 11f;
    [Tooltip("Lenteur de la réaction du bateau aux vagues (s).")]
    public float inertie = 1.2f;

    Vector3 positionRepos;
    Quaternion rotationRepos;
    Vector3 centre;
    float demiLongueur, demiLargeur;
    float hauteur, angleTangage, angleRoulis;

    void Awake()
    {
        positionRepos = transform.position;
        rotationRepos = transform.rotation;
        Bounds b = coque != null ? coque.bounds : new Bounds(transform.position, new Vector3(4f, 1f, 10f));
        centre = b.center;
        demiLongueur = Mathf.Max(0.5f, b.extents.z);
        demiLargeur = Mathf.Max(0.5f, b.extents.x);
    }

    void Update()
    {
        float t = Time.time;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Hauteur de l'eau sous l'avant, l'arrière, bâbord et tribord.
        float avant = Niveau(centre + Vector3.forward * demiLongueur);
        float arriere = Niveau(centre - Vector3.forward * demiLongueur);
        float gauche = Niveau(centre - Vector3.right * demiLargeur);
        float droite = Niveau(centre + Vector3.right * demiLargeur);

        float cibleHauteur = (avant + arriere + gauche + droite) * 0.25f + houle * Mathf.Sin(2f * Mathf.PI * t / periodeHoule);
        float cibleTangage = -Mathf.Atan2(avant - arriere, 2f * demiLongueur) * Mathf.Rad2Deg
                             + tangage * Mathf.Sin(2f * Mathf.PI * t / periodeTangage + 1.3f);
        float cibleRoulis = Mathf.Atan2(droite - gauche, 2f * demiLargeur) * Mathf.Rad2Deg
                            + roulis * Mathf.Sin(2f * Mathf.PI * t / periodeRoulis + 0.6f);

        float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, inertie));
        hauteur = Mathf.Lerp(hauteur, cibleHauteur, k);
        angleTangage = Mathf.Lerp(angleTangage, cibleTangage, k);
        angleRoulis = Mathf.Lerp(angleRoulis, cibleRoulis, k);

        // Point du pont sous le joueur, avant de bouger le bateau (seulement s'il est debout sur le bateau).
        bool surLeBateau = joueur != null && SurLeBateau();
        Vector3 piedsLocal = joueur != null ? transform.InverseTransformPoint(joueur.position) : Vector3.zero;

        transform.SetPositionAndRotation(positionRepos + Vector3.up * hauteur,
            rotationRepos * Quaternion.Euler(angleTangage, 0f, angleRoulis));

        // Le joueur suit ce point (translation seulement : la caméra ne penche pas).
        // Déplacement direct (pas CharacterController.Move, qui se cognerait aux colliders du pont pas encore déplacés).
        if (surLeBateau)
            joueur.position = transform.TransformPoint(piedsLocal);

        // Met à jour la physique tout de suite (pont et joueur) pour la gravité et la marche de cette image.
        Physics.SyncTransforms();
    }

    // Rayon vers le bas depuis le bassin du joueur : touche-t-il le bateau juste sous ses pieds ?
    // (Le rayon part de l'intérieur du CharacterController, qui n'est donc pas touché.)
    bool SurLeBateau()
    {
        return Physics.Raycast(joueur.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit impact, 0.9f, ~0, QueryTriggerInteraction.Ignore)
               && impact.collider.transform.IsChildOf(transform);
    }

    float Niveau(Vector3 p) => eau != null ? eau.GetWaterLevel(p) - eau.transform.position.y : 0f;
}
