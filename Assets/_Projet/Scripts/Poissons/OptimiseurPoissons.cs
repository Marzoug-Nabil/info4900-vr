using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Permet d'avoir des centaines de poissons sur le Quest : ceux qui sont loin de la caméra (dans le brouillard)
/// ne sont ni dessinés, ni animés, ni déplacés. Ils reprennent dès que le joueur s'approche.
/// Seuls les poissons qui nagent librement sont concernés (pas ceux qui sont attrapés ou au bout d'une ligne).
/// S'installe tout seul dans toute scène qui a un GenerateurPoissons.
/// </summary>
public class OptimiseurPoissons : MonoBehaviour
{
    [Tooltip("Distance (m) au-delà de laquelle un poisson est mis en pause. Le brouillard cache le reste.")]
    public float distance = 40f;
    [Tooltip("Marge pour ne pas faire clignoter un poisson à la limite (m).")]
    public float marge = 4f;
    [Tooltip("Temps entre deux tris (s).")]
    public float intervalle = 0.25f;

    class Etat
    {
        public Renderer[] rendus;
        public Behaviour[] comportements;
        public PoissonMordeur mordeur;
        public bool actif = true;
        public readonly List<Behaviour> coupes = new List<Behaviour>(); // ce que l'optimiseur a coupé (et seulement ça)
    }

    readonly Dictionary<Poisson, Etat> etats = new Dictionary<Poisson, Etat>();
    GenerateurPoissons[] generateurs;
    float prochainTri, prochaineListe;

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
        if (Time.unscaledTime < prochainTri) return;
        prochainTri = Time.unscaledTime + intervalle;
        if (generateurs == null || Time.unscaledTime >= prochaineListe)
        {
            generateurs = FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None);
            prochaineListe = Time.unscaledTime + 3f;
        }
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 oeil = cam.transform.position;
        float proche2 = distance * distance, loin2 = (distance + marge) * (distance + marge);
        int actifs = 0;

        foreach (var g in generateurs)
        {
            if (g == null) continue;
            foreach (var p in g.PoissonsActifs)
            {
                if (p == null) continue;
                if (!etats.TryGetValue(p, out Etat e)) etats[p] = e = Preparer(p);
                // Libre = nage seul : ni attrapé, ni attiré par un appât ou accroché à une ligne (PoissonMordeur gère alors son comportement).
                bool libre = p.EtatActuel == Poisson.Etat.Nage && (e.mordeur == null || e.mordeur.EtatActuel == PoissonMordeur.Etat.Libre);
                float d2 = (p.transform.position - oeil).sqrMagnitude;
                // Hystérésis : il faut être bien plus près pour se réveiller que pour s'endormir.
                bool voulu = !libre || (e.actif ? d2 < loin2 : d2 < proche2);
                Appliquer(e, voulu);
                if (voulu) actifs++;
            }
        }
        Actifs = actifs;
    }

    static Etat Preparer(Poisson p)
    {
        var comportements = new List<Behaviour>();
        comportements.AddRange(p.GetComponentsInChildren<Animator>(true));
        comportements.AddRange(p.GetComponentsInChildren<PoissonComportement>(true));
        comportements.AddRange(p.GetComponentsInChildren<CrustaceComportement>(true));
        comportements.AddRange(p.GetComponentsInChildren<NageProcedurale>(true));
        return new Etat { rendus = p.GetComponentsInChildren<Renderer>(true), comportements = comportements.ToArray(), mordeur = p.GetComponent<PoissonMordeur>() };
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
        }
        e.actif = actif;
    }
}
