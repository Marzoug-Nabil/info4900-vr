using UnityEngine;

/// <summary>
/// Empêche les poissons de nager à travers la coque quand la zone de nage entoure le bateau.
/// Les poissons de Nabil n'évitent pas les obstacles : après leur déplacement, on repousse ceux qui sont
/// dans l'ellipse de la coque (vue de dessus) jusqu'à son bord. À mettre à côté du GenerateurPoissons.
/// </summary>
[DefaultExecutionOrder(100)] // après le déplacement des poissons
public class PoissonsHorsCoque : MonoBehaviour
{
    public GenerateurPoissons generateur;
    public Renderer coque;
    [Tooltip("Distance gardée entre les poissons et la coque (m).")]
    public float marge = 1f;

    void Start()
    {
        // Zone loin de la coque : rien à repousser.
        if (generateur == null || generateur.Zone == null || coque == null) return;
        Bounds b = coque.bounds, z = generateur.Zone.Boite;
        float m = marge + 2f;
        if (z.min.x > b.max.x + m || z.max.x < b.min.x - m || z.min.z > b.max.z + m || z.max.z < b.min.z - m) enabled = false;
    }

    void LateUpdate()
    {
        if (generateur == null || coque == null) return;
        Bounds b = coque.bounds;
        float rayonX = b.extents.x + marge;
        float rayonZ = b.extents.z + marge;

        var poissons = generateur.PoissonsActifs;
        for (int i = 0; i < poissons.Count; i++)
        {
            var p = poissons[i];
            if (p == null || p.EtatActuel != Poisson.Etat.Nage) continue;
            Vector3 pos = p.transform.position;
            if (pos.y < b.min.y - 0.3f) continue; // sous la quille : rien à faire
            float dx = (pos.x - b.center.x) / rayonX;
            float dz = (pos.z - b.center.z) / rayonZ;
            float r2 = dx * dx + dz * dz;
            if (r2 >= 1f) continue;

            // Un poisson qui va vers l'appât (ou qui le mord) suit le flotteur : on le laisse faire,
            // sinon il ne pourrait jamais atteindre un flotteur tombé près de la coque.
            if (p.TryGetComponent(out PoissonMordeur mordeur) && mordeur.EtatActuel != PoissonMordeur.Etat.Libre) continue;

            // Repousse jusqu'au bord de l'ellipse, dans la direction du poisson.
            if (r2 < 1e-6f) { dx = 1f; dz = 0f; r2 = 1f; }
            float r = Mathf.Sqrt(r2);
            pos.x = b.center.x + dx / r * rayonX;
            pos.z = b.center.z + dz / r * rayonZ;
            p.transform.position = pos;
        }
    }
}
