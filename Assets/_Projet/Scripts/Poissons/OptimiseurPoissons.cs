using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Permet d'avoir des centaines de poissons sur le Quest : ceux qui sont loin de la caméra (dans le brouillard)
/// ne sont ni dessinés, ni animés, ni déplacés. Ils reprennent dès que le joueur s'approche.
/// Les autres sont calculés moins souvent quand ils sont un peu loin ou hors de vue (Poisson.Cadence).
/// Seuls les poissons qui nagent librement sont concernés (pas ceux qui sont attrapés ou au bout d'une ligne).
/// S'installe tout seul dans toute scène qui a un GenerateurPoissons.
/// </summary>
public class OptimiseurPoissons : MonoBehaviour
{
    [Tooltip("Distance (m) au-delà de laquelle un poisson est mis en pause. Le brouillard cache le reste.")]
    public float distance = 35f;
    [Tooltip("Marge pour ne pas faire clignoter un poisson à la limite (m).")]
    public float marge = 4f;
    [Tooltip("Même un tout petit poisson reste visible jusqu'à cette distance (m).")]
    public float distanceMin = 15f;
    const float PorteeParMetre = 55f; // distance d'affichage (m) par mètre de poisson
    const float HorsDeLEau = 0.65f;   // vus d'au-dessus de la surface, les poissons se distinguent moins loin
    [Tooltip("Temps entre deux tris (s).")]
    public float intervalle = 0.25f;

    [Tooltip("Au-delà, le poisson avance sans battre de la queue (m).")]
    public float distanceAnimation = 20f;

    class Etat
    {
        public Animator[] animateurs;
        public float longueur;
        public Renderer[] rendus;
        public Behaviour[] comportements;
        public PoissonMordeur mordeur;
        public bool actif = true;
        public readonly List<Behaviour> coupes = new List<Behaviour>(); // ce que l'optimiseur a coupé (et seulement ça)
    }

    readonly Dictionary<Poisson, Etat> etats = new Dictionary<Poisson, Etat>();
    GenerateurPoissons[] generateurs;
    NaughtyWaterBuoyancy.WaterVolume eau;
    float facteur = 1f;
    float prochaineListe, aTraiter;
    int suivant, comptes; // générateur à trier ensuite, poissons actifs comptés dans ce tour

    /// Nombre de poissons actifs (proches) au dernier tri (diagnostic).
    public int Actifs { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ajouter();
        Ajouter();
    }

    static void Ajouter()
    {
        if (FindAnyObjectByType<OptimiseurPoissons>() != null || FindAnyObjectByType<GenerateurPoissons>() == null) return;
        new GameObject("OptimiseurPoissons").AddComponent<OptimiseurPoissons>();
    }

    void Update()
    {
        if (generateurs == null || Time.unscaledTime >= prochaineListe)
        {
            generateurs = FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None);
            prochaineListe = Time.unscaledTime + 10f;
        }
        var cam = Camera.main;
        if (cam == null || generateurs.Length == 0) return;
        Vector3 oeil = cam.transform.position;
        if (eau == null) eau = FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        facteur = eau != null && oeil.y > eau.GetWaterLevel(oeil) + 0.2f ? HorsDeLEau : 1f;

        // Quelques générateurs par image (tous en « intervalle » secondes) : pas de saccade.
        aTraiter = Mathf.Min(aTraiter + generateurs.Length * Time.unscaledDeltaTime / intervalle, generateurs.Length);
        for (; aTraiter >= 1f; aTraiter--)
        {
            if (suivant >= generateurs.Length) { suivant = 0; Actifs = comptes; comptes = 0; }
            var g = generateurs[suivant++];
            if (g != null) Trier(g, oeil);
        }
    }

    void Trier(GenerateurPoissons g, Vector3 oeil)
    {
        foreach (var p in g.PoissonsActifs)
        {
            if (p == null) continue;
            if (!etats.TryGetValue(p, out Etat e)) etats[p] = e = Preparer(p);
            // Libre = nage seul : ni attrapé, ni attiré par un appât ou accroché à une ligne (PoissonMordeur gère alors son comportement).
            bool libre = p.EtatActuel == Poisson.Etat.Nage && (e.mordeur == null || e.mordeur.EtatActuel == PoissonMordeur.Etat.Libre);
            float d2 = (p.transform.position - oeil).sqrMagnitude;
            // Un petit poisson disparaît plus tôt qu'un gros : à 20 m, il ne fait que quelques pixels dans le brouillard.
            float portee = Mathf.Clamp(e.longueur * PorteeParMetre, Mathf.Min(distanceMin, distance), distance) * facteur;
            float proche2 = portee * portee, loin2 = (portee + marge) * (portee + marge);
            // Hystérésis : il faut être bien plus près pour se réveiller que pour s'endormir.
            bool voulu = !libre || (e.actif ? d2 < loin2 : d2 < proche2);
            Appliquer(e, voulu);
            if (!voulu) continue;
            comptes++;

            bool animer = !libre || d2 < distanceAnimation * distanceAnimation;
            foreach (var a in e.animateurs) if (a != null && a.enabled != animer) a.enabled = animer;
            p.Cadence = !libre || d2 < 9f ? 1 : !Visible(e) ? 6 : d2 < 100f ? 1 : d2 < 400f ? 2 : 4;
        }
    }

    static bool Visible(Etat e)
    {
        foreach (var r in e.rendus) if (r != null && r.isVisible) return true;
        return false;
    }

    static Etat Preparer(Poisson p)
    {
        var comportements = new List<Behaviour>();
        var animateurs = p.GetComponentsInChildren<Animator>(true).Where(a => a.enabled && a.runtimeAnimatorController != null).ToArray();
        foreach (var a in animateurs) a.cullingMode = AnimatorCullingMode.CullCompletely; // hors de vue : pas d'animation
        comportements.AddRange(p.GetComponentsInChildren<PoissonComportement>(true));
        comportements.AddRange(p.GetComponentsInChildren<CrustaceComportement>(true));
        comportements.AddRange(p.GetComponentsInChildren<NageProcedurale>(true));
        comportements.AddRange(p.GetComponentsInChildren<PoissonMordeur>(true)); // aucun appât aussi loin
        return new Etat { animateurs = animateurs, longueur = p.GetComponent<Collider>().bounds.size.magnitude, rendus = p.GetComponentsInChildren<Renderer>(true), comportements = comportements.ToArray(), mordeur = p.GetComponent<PoissonMordeur>() };
    }

    static void Appliquer(Etat e, bool actif)
    {
        if (actif)
        {
            if (e.actif) return;
            foreach (var r in e.rendus) if (r != null) r.enabled = true;
            foreach (var c in e.coupes) if (c != null) c.enabled = true;
            e.coupes.Clear();
        }
        else
        {
            // Un poisson réutilisé par le générateur a pu être réactivé : on recoupe ce qui tourne encore.
            foreach (var r in e.rendus) if (r != null && r.enabled) r.enabled = false;
            foreach (var c in e.comportements)
                if (c != null && c.enabled) { c.enabled = false; e.coupes.Add(c); }
            foreach (var a in e.animateurs) if (a != null && a.enabled) a.enabled = false;
        }
        e.actif = actif;
    }
}
