using System.Collections.Generic;
using UnityEngine;

// Boîte où les poissons ont le droit de nager. Ils restent toujours sous la surface.
// La boîte est alignée sur les axes du monde (la rotation est ignorée).
//
// Profondeur automatique : au début du jeu, la zone mesure le fond marin sous elle et descend
// jusqu'à lui (le haut reste à la surface). Si l'équipe rend l'eau plus profonde, la zone suit
// toute seule, et les espèces réglées en « profondeur relative » (haut / milieu / bas de l'eau) aussi.
// Les poissons ne rentrent jamais dans le fond (rochers, récifs).
[DefaultExecutionOrder(-100)] // mesure le fond avant que les poissons apparaissent
public class ZoneNage : MonoBehaviour
{
    [Tooltip("Taille de la zone en mètres (la hauteur est remplacée au début du jeu si « Profondeur auto » est cochée et qu'un fond est trouvé)")]
    public Vector3 taille = new Vector3(20f, 6f, 20f);

    [Tooltip("Objet de la surface de l'eau (système d'eau d'Issa). Vide = haut de la boîte.")]
    public Transform surfaceEau;

    [Tooltip("Distance minimale entre les poissons et la surface")]
    public float margeSurface = 0.15f;

    [Header("Profondeur automatique")]
    [Tooltip("Au début du jeu, la zone mesure le fond marin et descend jusqu'à lui")]
    public bool profondeurAuto = true;
    [Tooltip("Fond marin. Vide = cherché tout seul (objet dont le nom contient « Fond », ou n'importe quel sol sous l'eau)")]
    public Transform fondMarin;
    [Tooltip("Distance minimale entre les poissons et le fond (m)")]
    public float margeFond = 0.6f;
    [Tooltip("La zone ne descend jamais plus bas que ça sous la surface (m)")]
    public float profondeurMax = 60f;
    [Tooltip("Nombre de mesures du fond par côté de la zone")]
    [Range(2, 32)] public int resolution = 12;
    [Tooltip("Exposant appliqué aux profondeurs relatives selon l'eau locale (1 = tel quel, < 1 = poissons plus bas).")]
    [Range(0.3f, 1f)] public float etalement = 0.6f;
    [Tooltip("Les poissons apparaissent seulement là où l'eau est au moins aussi profonde (m). 0 = partout.\n" +
             "Sert aux zones des grands fonds (Noah) : leurs poissons ne tombent pas sur les hauts-fonds.")]
    public float eauMinimale = 0f;

    float decalageY;        // la boîte peut descendre sans déplacer l'objet (et ses enfants)
    float[] hauteursFond;   // hauteur du fond sur une grille resolution × resolution (NaN = rien trouvé)
    Bounds boiteMesure;     // boîte (en X/Z) au moment de la mesure

    public float SurfaceY =>
        surfaceEau != null ? surfaceEau.position.y : transform.position.y + decalageY + taille.y * 0.5f;

    public Bounds Boite => new Bounds(transform.position + Vector3.up * decalageY, taille);

    // Hauteur d'eau de la zone (de la surface au bas de la boîte), en mètres.
    public float Profondeur => Mathf.Max(0.1f, SurfaceY - Boite.min.y);

    // Vrai si la zone a trouvé le fond marin au début du jeu.
    public bool FondMesure => hauteursFond != null;

    void Awake()
    {
        if (profondeurAuto) MesurerFond();
    }

    // Profondeur (en mètres, sous la surface) où cette espèce nage.
    // « Profondeur relative » : en fraction de la hauteur d'eau (0 = surface, 1 = fond), donc ça s'adapte.
    public Vector2 Bande(EspecePoisson e)
    {
        if (e == null) return new Vector2(0.3f, 3f);
        Vector2 r = e.profondeurRelative;
        if (r.y <= 0f) return e.profondeur;
        float h = Profondeur;
        return new Vector2(Mathf.Max(margeSurface, r.x * h), Mathf.Max(margeSurface, r.y * h));
    }

    // Bande de profondeur de l'espèce à cet endroit : la profondeur relative suit la hauteur d'eau LOCALE
    // (sur un haut-fond, les poissons « du fond » restent près de ce fond-là ; au-dessus d'un gouffre, ils descendent).
    public Vector2 Bande(EspecePoisson e, Vector3 p)
    {
        if (e == null || e.profondeurRelative.y <= 0f || hauteursFond == null) return Bande(e);
        float h = Mathf.Clamp(SurfaceY - FondA(p), 0.5f, profondeurMax);
        // Étalement : les fractions sont « tirées » vers le bas (0,15 → 0,32 ; 0,35 → 0,53), sinon presque tous les poissons
        // restent dans les premiers mètres quand l'eau est profonde.
        Vector2 r = new Vector2(Mathf.Pow(e.profondeurRelative.x, etalement), Mathf.Pow(e.profondeurRelative.y, etalement));
        return new Vector2(Mathf.Max(margeSurface, r.x * h), Mathf.Max(margeSurface, r.y * h));
    }

    // Point au hasard dans la boîte, à la profondeur de cette espèce (selon l'eau à cet endroit).
    public Vector3 PointAleatoire(EspecePoisson e)
    {
        Vector3 p = PointXZ();
        Vector2 bande = Bande(e, p);
        p.y = SurfaceY - Random.Range(bande.x, bande.y);
        return Limiter(p, bande.x);
    }

    // Point au hasard dans la boîte, à une profondeur comprise dans 'profondeur'.
    public Vector3 PointAleatoire(Vector2 profondeur)
    {
        Vector3 p = PointXZ();
        p.y = SurfaceY - Random.Range(profondeur.x, profondeur.y);
        return Limiter(p, profondeur.x);
    }

    // Position X/Z au hasard dans la boîte (là où l'eau est assez profonde si eauMinimale > 0).
    Vector3 PointXZ()
    {
        Bounds b = Boite;
        var p = new Vector3(Random.Range(b.min.x, b.max.x), 0f, Random.Range(b.min.z, b.max.z));
        if (eauMinimale <= 0f || hauteursFond == null) return p;
        for (int essai = 0; essai < 16 && SurfaceY - FondA(p) < eauMinimale; essai++)
            p = new Vector3(Random.Range(b.min.x, b.max.x), 0f, Random.Range(b.min.z, b.max.z));
        return p;
    }

    // Garde un point dans la boîte, sous la surface et au-dessus du fond.
    public Vector3 Limiter(Vector3 p, float profondeurMin = 0f)
    {
        Bounds b = Boite;
        float haut = Mathf.Min(b.max.y, SurfaceY - Mathf.Max(profondeurMin, margeSurface));
        p.x = Mathf.Clamp(p.x, b.min.x, b.max.x);
        p.z = Mathf.Clamp(p.z, b.min.z, b.max.z);
        float bas = Mathf.Min(FondA(p) + margeFond, haut);
        p.y = Mathf.Clamp(p.y, bas, haut);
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

    // Hauteur du vrai fond à cet endroit (bas de la boîte si le fond n'a pas été mesuré là).
    // Le fond n'est plus limité au bas de la boîte : les crabes vont sur le vrai fond, même plus bas que profondeurMax.
    public float FondA(Vector3 p)
    {
        float basBoite = Boite.min.y;
        if (hauteursFond == null) return basBoite;

        float u = Mathf.InverseLerp(boiteMesure.min.x, boiteMesure.max.x, p.x) * (resolution - 1);
        float v = Mathf.InverseLerp(boiteMesure.min.z, boiteMesure.max.z, p.z) * (resolution - 1);
        int i = Mathf.Min((int)u, resolution - 2), j = Mathf.Min((int)v, resolution - 2);
        float fu = u - i, fv = v - j;
        float h00 = Lire(i, j, basBoite), h10 = Lire(i + 1, j, basBoite);
        float h01 = Lire(i, j + 1, basBoite), h11 = Lire(i + 1, j + 1, basBoite);
        return Mathf.Lerp(Mathf.Lerp(h00, h10, fu), Mathf.Lerp(h01, h11, fu), fv);
    }

    float Lire(int i, int j, float parDefaut)
    {
        float h = hauteursFond[j * resolution + i];
        return float.IsNaN(h) ? parDefaut : h;
    }

    // ---------- Mesure du fond ----------

    void MesurerFond()
    {
        Bounds b = Boite;
        float haut = surfaceEau != null ? SurfaceY : b.max.y; // le haut de la zone = la surface

        // Le fond d'Aaron n'a pas de collider : on lui en met un le temps de la mesure.
        var cibles = new List<Collider>();
        var temporaires = new List<MeshCollider>();
        Transform fond = fondMarin != null ? fondMarin : ChercherFond(haut);
        if (fond != null)
        {
            cibles.AddRange(fond.GetComponentsInChildren<Collider>());
            if (cibles.Count == 0)
                foreach (MeshFilter mf in fond.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    temporaires.Add(mc);
                    cibles.Add(mc);
                }
            Physics.SyncTransforms();
        }

        resolution = Mathf.Clamp(resolution, 2, 32);
        var hauteurs = new float[resolution * resolution];
        float plusBas = float.MaxValue;
        int trouves = 0;
        for (int j = 0; j < resolution; j++)
            for (int i = 0; i < resolution; i++)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, i / (float)(resolution - 1));
                float z = Mathf.Lerp(b.min.z, b.max.z, j / (float)(resolution - 1));
                float h = Sonder(new Vector3(x, haut, z), cibles);
                hauteurs[j * resolution + i] = h;
                if (float.IsNaN(h)) continue;
                trouves++;
                plusBas = Mathf.Min(plusBas, h);
            }

        foreach (MeshCollider mc in temporaires) Destroy(mc);

        if (trouves == 0)
        {
            Debug.Log($"[ZoneNage] Aucun fond trouvé sous la zone : on garde la hauteur réglée ({taille.y:0.#} m).");
            return;
        }

        // Le haut reste où il est (à la surface) ; le bas descend jusqu'au point le plus profond.
        float bas = Mathf.Max(plusBas, haut - profondeurMax);
        taille.y = Mathf.Max(1f, haut - bas);
        decalageY = (haut + bas) * 0.5f - transform.position.y;
        hauteursFond = hauteurs;
        boiteMesure = Boite;
        Debug.Log($"[ZoneNage] Fond mesuré : {Profondeur:0.#} m d'eau sous la zone ({trouves}/{hauteurs.Length} mesures).");
    }

    // Hauteur du sol sous ce point (NaN si rien).
    float Sonder(Vector3 depart, List<Collider> cibles)
    {
        var rayon = new Ray(depart, Vector3.down);
        float best = float.NaN;
        if (cibles.Count > 0)
        {
            foreach (Collider c in cibles)
                if (c != null && c.Raycast(rayon, out RaycastHit hit, Mathf.Max(profondeurMax + 1f, 400f))) // le vrai fond, même très bas (crabes)
                    best = float.IsNaN(best) ? hit.point.y : Mathf.Max(best, hit.point.y);
            return best;
        }

        // Pas d'objet « fond » : n'importe quel sol fixe sous l'eau (pas le bateau, les poissons ou le joueur).
        foreach (RaycastHit hit in Physics.RaycastAll(rayon, Mathf.Max(profondeurMax + 1f, 400f), ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.attachedRigidbody != null) continue;
            if (hit.collider.GetComponentInParent<Poisson>() != null) continue;
            if (hit.point.y > depart.y - 1.5f) continue; // coque, bouées… collées à la surface
            if (float.IsNaN(best) || hit.point.y > best) best = hit.point.y;
        }
        return best;
    }

    // Objet du fond marin : le plus grand objet dont le nom contient « Fond » et qui est sous l'eau.
    static Transform ChercherFond(float surface)
    {
        Transform meilleur = null;
        float plusGrand = 0f;
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.IndexOf("fond", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            Bounds b = r.bounds;
            if (b.min.y >= surface) continue;
            float aire = b.size.x * b.size.z;
            if (aire > plusGrand) { plusGrand = aire; meilleur = r.transform; }
        }
        return meilleur;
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
