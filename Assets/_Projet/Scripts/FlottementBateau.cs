using NaughtyWaterBuoyancy;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlottementBateau : MonoBehaviour
{
    [SerializeField] private WaterVolume eau;
    [SerializeField] private Transform joueur;
    [SerializeField, Min(0f)] private float amplitudeMaximale = 0.08f;

    private float hauteurAuRepos;

    private void Awake()
    {
        hauteurAuRepos = transform.position.y;
    }

    private void FixedUpdate()
    {
        if (eau == null)
            return;

        Vector3 position = transform.position;
        float vague = eau.GetWaterLevel(position) - eau.transform.position.y;
        float cible = hauteurAuRepos + Mathf.Clamp(vague, -amplitudeMaximale, amplitudeMaximale);
        float hauteur = Mathf.MoveTowards(position.y, cible, 0.08f * Time.fixedDeltaTime);
        Vector3 mouvement = Vector3.up * (hauteur - position.y);

        // Le joueur et le pont suivent la même translation, sans faire pencher la caméra.
        transform.position += mouvement;
        if (joueur != null && !joueur.IsChildOf(transform))
            joueur.position += mouvement;
    }
}
