using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Appât au bout de la ligne (à mettre sur l'hameçon ou le bouchon de la canne).
// Les poissons proches viennent le grignoter, puis mordent.
//
// Pour la canne (Noah) :
//   appat.Ferrer();              // coup de canne quand le poisson mord
//   appat.Mouliner(vitesse);     // à appeler chaque frame pendant qu'on mouline (0 à 1)
//   appat.Tension                // 0 à 1 : pour plier la canne, faire vibrer la manette
//   appat.DirectionTraction      // direction dans laquelle le poisson tire
[DisallowMultipleComponent]
public class Appat : MonoBehaviour
{
    public static readonly List<Appat> Actifs = new List<Appat>();

    [Header("Règles")]
    [Tooltip("Nombre de poissons qui peuvent foncer vers l'appât en même temps (le premier arrivé mord)")]
    [SerializeField] int maxCandidats = 3;
    [Tooltip("Temps (s) pour ferrer après la morsure")]
    [SerializeField] float fenetreFerrage = 1f;
    [Tooltip("Temps (s) de tension maximale avant que le fil casse")]
    [SerializeField] float tempsAvantRupture = 0.7f;

    [Header("Physique (si l'appât a un Rigidbody non kinématique)")]
    [SerializeField] bool appliquerForces = true;
    [Tooltip("Force max du poisson sur l'appât pendant le combat (newtons)")]
    [SerializeField] float forceTractionMax = 6f;
    [Tooltip("Petite secousse du bouchon à chaque touche")]
    [SerializeField] float impulsionTouche = 0.15f;
    [Tooltip("Grosse secousse quand le poisson mord")]
    [SerializeField] float impulsionMorsure = 0.6f;

    [Header("Événements (sons, vibrations, interface)")]
    public UnityEvent quandTouche = new UnityEvent();      // le poisson grignote
    public UnityEvent quandMord = new UnityEvent();        // il faut ferrer maintenant !
    public UnityEvent quandFerre = new UnityEvent();       // poisson accroché, le combat commence
    public UnityEvent quandRate = new UnityEvent();        // ferré trop tôt ou trop tard
    public UnityEvent quandRupture = new UnityEvent();     // le fil a cassé
    public UnityEvent quandEpuise = new UnityEvent();      // le poisson est fatigué : on peut le sortir
    public UnityEvent quandRamene = new UnityEvent();      // poisson sorti de l'eau

    // Le poisson qui a gagné la course et s'occupe de l'appât (null = personne).
    public PoissonMordeur PoissonInteresse { get; private set; }
    // Peut-on encore accepter un poisson dans la course ?
    public bool PeutAccueillir => PoissonInteresse == null && candidats.Count < maxCandidats;
    public int NombreCandidats => candidats.Count;
    public float Tension { get; private set; }
    public float VitesseMoulinet { get; private set; }
    public Vector3 DirectionTraction => PoissonInteresse != null ? PoissonInteresse.DirectionTraction : Vector3.zero;
    public bool PeutFerrer => PoissonInteresse != null && PoissonInteresse.EtatActuel == PoissonMordeur.Etat.Mord;
    public bool PoissonAccroche => PoissonInteresse != null &&
        (PoissonInteresse.EtatActuel == PoissonMordeur.Etat.Accroche || PoissonInteresse.EtatActuel == PoissonMordeur.Etat.Epuise);
    public float FenetreFerrage => fenetreFerrage;

    // Surface sous l'appât : celle des vagues d'Issa s'il y en a (sinon le niveau plat de la zone).
    public float SurfaceY => eau != null ? eau.GetWaterLevel(transform.position) : Zone != null ? Zone.SurfaceY : 0f;
    // Tolérance pour les vagues : le flotteur qui saute de quelques centimètres au-dessus d'une vague reste « dans l'eau »
    // (sinon le poisson qui grignote s'enfuyait à chaque vague et ne mordait jamais).
    const float ToleranceVagues = 0.12f;
    public bool EstDansLEau => transform.position.y < SurfaceY + ToleranceVagues;
    // Zone de nage où se trouve l'appât (il y a une zone par coin de la carte, plus celles du bateau et du point de pêche).
    // Avant, c'était la première zone trouvée dans la scène : avec plusieurs zones, souvent une zone loin du bateau,
    // et plus aucun poisson ne venait à l'appât.
    public ZoneNage Zone
    {
        get
        {
            if (zone != null && DansXZ(zone, transform.position)) return zone;
            if (zones == null || Time.time >= prochaineRecherche)
            {
                zones = FindObjectsByType<ZoneNage>(FindObjectsSortMode.None);
                prochaineRecherche = Time.time + 5f;
            }
            foreach (var z in zones)
                if (z != null && DansXZ(z, transform.position)) { zone = z; return z; }
            return zone; // hors de toutes les zones : la dernière (les poissons ne viendront pas)
        }
    }

    static bool DansXZ(ZoneNage z, Vector3 p)
    {
        Bounds b = z.Boite;
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    ZoneNage[] zones;
    float prochaineRecherche;

    Rigidbody rb;
    ZoneNage zone;
    NaughtyWaterBuoyancy.WaterVolume eau;
    float tempsSurtension;
    readonly List<PoissonMordeur> candidats = new List<PoissonMordeur>();

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        zone = FindFirstObjectByType<ZoneNage>();
        eau = FindFirstObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
    }

    void OnEnable() => Actifs.Add(this);

    void OnDisable()
    {
        Actifs.Remove(this);
        foreach (PoissonMordeur c in candidats.ToArray()) c.Fuir(false);
        if (PoissonInteresse != null) PoissonInteresse.Fuir(false);
        candidats.Clear();
        PoissonInteresse = null;
        Tension = 0f;
    }

    // ---------- Pour la canne ----------

    // Coup de canne. Réussi seulement pendant la morsure.
    public void Ferrer()
    {
        // Coup de canne pendant que les poissons arrivent : ils ont tous peur.
        if (PoissonInteresse == null)
        {
            if (candidats.Count == 0) return;
            foreach (PoissonMordeur c in candidats.ToArray()) c.Fuir(true);
            quandRate?.Invoke();
            return;
        }

        if (PeutFerrer)
        {
            PoissonInteresse.Accrocher();
            quandFerre?.Invoke();
        }
        else if (!PoissonAccroche)
        {
            PoissonInteresse.Fuir(true); // trop tôt : le poisson a peur
            quandRate?.Invoke();
        }
    }

    // À appeler chaque frame pendant qu'on mouline (0 = arrêt, 1 = vite).
    public void Mouliner(float vitesse)
    {
        VitesseMoulinet = Mathf.Max(VitesseMoulinet, Mathf.Clamp01(vitesse));
    }

    // ---------- Appelé par les poissons ----------

    // Un poisson entre dans la course vers l'appât.
    public bool Reserver(PoissonMordeur poisson)
    {
        if (candidats.Contains(poisson)) return true;
        if (!PeutAccueillir) return false;
        candidats.Add(poisson);
        return true;
    }

    // Le premier poisson arrivé gagne la course : les autres repartent.
    public bool Gagner(PoissonMordeur poisson)
    {
        if (PoissonInteresse != null || !candidats.Contains(poisson)) return false;

        PoissonInteresse = poisson;
        candidats.Remove(poisson);
        foreach (PoissonMordeur perdant in candidats.ToArray()) perdant.Fuir(false);
        candidats.Clear();
        return true;
    }

    public void Liberer(PoissonMordeur poisson)
    {
        candidats.Remove(poisson);
        if (PoissonInteresse != poisson) return;
        PoissonInteresse = null;
        Tension = 0f;
        tempsSurtension = 0f;
    }

    public void SignalerTouche()
    {
        Secouer(impulsionTouche);
        quandTouche?.Invoke();
    }

    public void SignalerMorsure()
    {
        Secouer(impulsionMorsure);
        quandMord?.Invoke();
    }

    public void SignalerRate() => quandRate?.Invoke();
    public void SignalerEpuise() => quandEpuise?.Invoke();
    public void SignalerRamene() => quandRamene?.Invoke();

    // ---------- Combat ----------

    void Update()
    {
        float dt = Time.deltaTime;

        if (PoissonAccroche)
        {
            float traction = PoissonInteresse.Force01;
            bool epuise = PoissonInteresse.EtatActuel == PoissonMordeur.Etat.Epuise;

            // Mouliner contre un poisson qui tire fait monter la tension.
            Tension = Mathf.Clamp01(traction * 0.55f + VitesseMoulinet * (0.1f + traction * 0.8f));

            // Sortir de l'eau un poisson qui n'est pas épuisé : le fil force au maximum.
            if (!EstDansLEau && !epuise) Tension = 1f;

            tempsSurtension = Tension >= 0.99f ? tempsSurtension + dt : 0f;
            if (tempsSurtension >= tempsAvantRupture)
            {
                PoissonInteresse.Fuir(false);
                Tension = 0f;
                tempsSurtension = 0f;
                quandRupture?.Invoke();
            }
            else if (!EstDansLEau && epuise)
            {
                PoissonInteresse.EtreRamene(transform);
            }
        }
        else
        {
            Tension = 0f;
        }

        // Le moulinet s'arrête si la canne n'appelle plus Mouliner().
        VitesseMoulinet = Mathf.MoveTowards(VitesseMoulinet, 0f, dt * 5f);
    }

    void FixedUpdate()
    {
        if (!appliquerForces || rb == null || rb.isKinematic || !PoissonAccroche) return;
        rb.AddForce(PoissonInteresse.DirectionTraction * (forceTractionMax * PoissonInteresse.Force01), ForceMode.Force);
    }

    void Secouer(float impulsion)
    {
        if (appliquerForces && rb != null && !rb.isKinematic)
            rb.AddForce(Vector3.down * impulsion, ForceMode.Impulse);
    }
}
