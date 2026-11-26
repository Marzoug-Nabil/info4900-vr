using UnityEngine;

/// <summary>
/// Viseur de l'arc : pendant qu'on tend la corde, une ligne fine montre la trajectoire de la flèche
/// et un cercle marque l'endroit où elle touchera (surface de l'eau, bateau, objet...).
/// Sous l'eau, la suite du trajet (plus sombre) montre jusqu'où la flèche descend avant de ralentir.
/// La prédiction suit la même physique que la flèche (gravité, puis freinage de l'eau de Fleche).
/// Ajouté automatiquement par Arc.
/// </summary>
[RequireComponent(typeof(Arc))]
public class ViseurArc : MonoBehaviour
{
    [Tooltip("Temps de vol prédit au maximum (s).")]
    public float tempsMax = 2.5f;
    [Tooltip("Pas de la prédiction (s). Même valeur que la physique pour une trajectoire exacte.")]
    public float pas = 0.02f;
    public Color couleurAir = new Color(0.75f, 0.95f, 1f);
    public Color couleurEau = new Color(0.2f, 0.55f, 0.75f);
    public float epaisseur = 0.004f;
    [Tooltip("La ligne n'apparaît qu'à partir de cette tension (0 à 1).")]
    [Range(0f, 1f)] public float tensionMin = 0.15f;

    const int PointsMax = 160;
    const int PointsCercle = 32;

    Arc arc;
    LineRenderer ligneAir, ligneEau, cercle;
    readonly Vector3[] pointsAir = new Vector3[PointsMax];
    readonly Vector3[] pointsEau = new Vector3[PointsMax];
    readonly Vector3[] pointsCercle = new Vector3[PointsCercle];
    readonly RaycastHit[] touches = new RaycastHit[8];
    NaughtyWaterBuoyancy.WaterVolume eau;
    float apparition; // fondu d'apparition (0 à 1)

    void Awake()
    {
        arc = GetComponent<Arc>();
        eau = FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
    }

    void Start()
    {
        // Même shader que la corde de l'arc (toujours inclus dans le build), avec nos couleurs.
        Material baseMat = arc.corde != null ? arc.corde.sharedMaterial : null;
        ligneAir = CreerLigne("ViseurTrajectoire", baseMat, couleurAir, epaisseur, epaisseur * 0.5f);
        ligneEau = CreerLigne("ViseurSousLEau", baseMat, couleurEau, epaisseur * 0.6f, epaisseur * 0.3f);
        cercle = CreerLigne("ViseurCercle", baseMat, couleurAir, epaisseur * 1.2f, epaisseur * 1.2f);
        cercle.loop = true;
        cercle.positionCount = PointsCercle;
        Cacher();
    }

    LineRenderer CreerLigne(string nom, Material baseMat, Color couleur, float debut, float fin)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.startWidth = debut;
        l.endWidth = fin;
        l.numCapVertices = 2;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        if (baseMat != null)
        {
            var mat = new Material(baseMat);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", couleur);
            l.sharedMaterial = mat;
        }
        return l;
    }

    void OnDestroy()
    {
        foreach (var l in new[] { ligneAir, ligneEau, cercle })
            if (l != null && l.sharedMaterial != null) Destroy(l.sharedMaterial);
    }

    void LateUpdate()
    {
        Fleche f = arc.FlecheEncochee;
        if (f == null || arc.Tension01 < tensionMin)
        {
            apparition = 0f;
            Cacher();
            return;
        }
        apparition = Mathf.MoveTowards(apparition, 1f, Time.deltaTime * 6f);
        Predire(f);
    }

    void Cacher()
    {
        if (ligneAir != null) ligneAir.enabled = false;
        if (ligneEau != null) ligneEau.enabled = false;
        if (cercle != null) cercle.enabled = false;
    }

    /// Simule le vol comme la physique de Unity (vitesse puis position, pas fixe), avec un rayon par pas.
    void Predire(Fleche f)
    {
        Vector3 p = f.transform.position, depart = p;
        Vector3 v = arc.VitesseTir;
        Vector3 g = Physics.gravity;
        int nAir = 0, nEau = 0;
        pointsAir[nAir++] = p;

        bool dansEau = false, touche = false;
        Vector3 pointImpact = p, normaleImpact = Vector3.up;
        int pasMax = Mathf.Min(PointsMax - 1, Mathf.CeilToInt(tempsMax / pas));

        for (int i = 0; i < pasMax; i++)
        {
            if (dansEau)
            {
                v = f.FreinerDansLEau(v, pas);
                v += g * (1f - f.pousseeEau) * pas;
            }
            else v += g * pas;

            Vector3 suivant = p + v * pas;

            // Obstacle sur ce pas ?
            if (Rayon(p, suivant, f, out RaycastHit hit))
            {
                Ajouter(dansEau, hit.point, ref nAir, ref nEau);
                if (!touche) { pointImpact = hit.point; normaleImpact = hit.normal; touche = true; }
                break;
            }

            // Entrée dans l'eau : le cercle se pose sur la surface, la suite est sous l'eau.
            if (!dansEau && eau != null)
            {
                float niveau = eau.GetWaterLevel(suivant);
                if (suivant.y < niveau)
                {
                    float t = Mathf.InverseLerp(p.y, suivant.y, niveau);
                    Vector3 surface = Vector3.Lerp(p, suivant, t);
                    pointsAir[nAir++] = surface;
                    pointsEau[nEau++] = surface;
                    pointImpact = surface;
                    normaleImpact = Vector3.up;
                    touche = true;
                    dansEau = true;
                    v *= f.vitesseGardeeEau;
                    p = surface;
                    continue;
                }
            }

            p = suivant;
            Ajouter(dansEau, p, ref nAir, ref nEau);

            // La corde retient la flèche : pas de trajectoire au-delà.
            if ((p - depart).sqrMagnitude > f.longueurMaxCorde * f.longueurMaxCorde) break;

            // Sous l'eau, la flèche n'est plus dangereuse une fois lente : on arrête la ligne là.
            if (dansEau && v.magnitude < f.vitesseMinPlanter) break;
        }

        ligneAir.positionCount = nAir;
        ligneAir.SetPositions(pointsAir);
        ligneAir.enabled = nAir > 1;

        ligneEau.positionCount = nEau;
        ligneEau.SetPositions(pointsEau);
        ligneEau.enabled = nEau > 1;

        cercle.enabled = touche;
        if (touche) DessinerCercle(pointImpact, normaleImpact);
    }

    void Ajouter(bool dansEau, Vector3 point, ref int nAir, ref int nEau)
    {
        if (dansEau) { if (nEau < PointsMax) pointsEau[nEau++] = point; }
        else if (nAir < PointsMax) pointsAir[nAir++] = point;
    }

    /// Premier obstacle solide entre a et b, sans compter l'arc, la flèche ni le joueur.
    bool Rayon(Vector3 a, Vector3 b, Fleche f, out RaycastHit meilleur)
    {
        meilleur = default;
        Vector3 d = b - a;
        float longueur = d.magnitude;
        if (longueur < 1e-5f) return false;

        int n = Physics.RaycastNonAlloc(a, d / longueur, touches, longueur, ~0, QueryTriggerInteraction.Ignore);
        float min = float.MaxValue;
        bool trouve = false;
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (c == null || c.transform.IsChildOf(transform) || c.transform.IsChildOf(f.transform)) continue;
            if (c is CharacterController || c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<Fleche>() != null) continue;
            if (touches[i].distance < min) { min = touches[i].distance; meilleur = touches[i]; trouve = true; }
        }
        return trouve;
    }

    /// Cercle posé sur la surface touchée ; il grandit avec la distance pour rester lisible, et respire un peu.
    void DessinerCercle(Vector3 centre, Vector3 normale)
    {
        float distance = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, centre) : 5f;
        float rayon = (0.06f + distance * 0.012f) * (1f + 0.06f * Mathf.Sin(Time.time * 6f)) * apparition;
        Vector3 axeA = Vector3.Cross(normale, Mathf.Abs(normale.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 axeB = Vector3.Cross(normale, axeA);
        Vector3 c = centre + normale * 0.01f; // juste au-dessus de la surface
        for (int i = 0; i < PointsCercle; i++)
        {
            float a = i / (float)PointsCercle * Mathf.PI * 2f;
            pointsCercle[i] = c + (axeA * Mathf.Cos(a) + axeB * Mathf.Sin(a)) * rayon;
        }
        cercle.SetPositions(pointsCercle);
        cercle.widthMultiplier = Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(distance / 15f));
    }
}
