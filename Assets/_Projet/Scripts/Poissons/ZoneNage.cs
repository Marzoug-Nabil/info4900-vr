using UnityEngine;

// Boîte où les poissons ont le droit de nager. Ils restent toujours sous la surface.
// La boîte est alignée sur les axes du monde (la rotation est ignorée).
public class ZoneNage : MonoBehaviour
{
    [Tooltip("Taille de la zone en mètres")]
    public Vector3 taille = new Vector3(20f, 6f, 20f);

    [Tooltip("Objet de la surface de l'eau (système d'eau d'Issa). Vide = haut de la boîte.")]
    public Transform surfaceEau;

    [Tooltip("Distance minimale entre les poissons et la surface")]
    public float margeSurface = 0.15f;

    public float SurfaceY =>
        surfaceEau != null ? surfaceEau.position.y : transform.position.y + taille.y * 0.5f;

    public Bounds Boite => new Bounds(transform.position, taille);

    // Point au hasard dans la boîte, à une profondeur comprise dans 'profondeur'.
    public Vector3 PointAleatoire(Vector2 profondeur)
    {
        Bounds b = Boite;
        float x = Random.Range(b.min.x, b.max.x);
        float z = Random.Range(b.min.z, b.max.z);
        float y = SurfaceY - Random.Range(profondeur.x, profondeur.y);
        return Limiter(new Vector3(x, y, z), profondeur.x);
    }

    // Garde un point dans la boîte et sous la surface.
    public Vector3 Limiter(Vector3 p, float profondeurMin = 0f)
    {
        Bounds b = Boite;
        float haut = Mathf.Min(b.max.y, SurfaceY - Mathf.Max(profondeurMin, margeSurface));
        p.x = Mathf.Clamp(p.x, b.min.x, b.max.x);
        p.z = Mathf.Clamp(p.z, b.min.z, b.max.z);
        p.y = Mathf.Clamp(p.y, b.min.y, haut);
        return p;
    }

    // Garde seulement X et Z dans la boîte (utilisé pendant un saut, au-dessus de l'eau).
    public Vector3 LimiterXZ(Vector3 p)
    {
        Bounds b = Boite;
        p.x = Mathf.Clamp(p.x, b.min.x, b.max.x);
        p.z = Mathf.Clamp(p.z, b.min.z, b.max.z);
        return p;
    }

    void OnDrawGizmos()
    {
        Bounds b = Boite;
        Gizmos.color = new Color(0f, 0.6f, 1f, 0.8f);
        Gizmos.DrawWireCube(b.center, b.size);

        // Surface de l'eau
        Gizmos.color = new Color(0f, 1f, 1f, 0.15f);
        Gizmos.DrawCube(new Vector3(b.center.x, SurfaceY, b.center.z), new Vector3(b.size.x, 0.01f, b.size.z));
    }
}
