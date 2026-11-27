using System.Collections.Generic;
using UnityEngine;

// Fait apparaître les poissons dans une ZoneNage et garde leur nombre à maxPoissons.
// Les poissons sont réutilisés (pool) au lieu d'être détruits : mieux pour le Quest.
public class GenerateurPoissons : MonoBehaviour
{
    [SerializeField] ZoneNage zone;
    [Tooltip("Espèces possibles (chance = 'frequence' de chaque espèce)")]
    [SerializeField] EspecePoisson[] especes;
    [Tooltip("Garder bas sur Quest (10 à 20)")]
    [SerializeField] int maxPoissons = 15;
    [Tooltip("Secondes entre deux réapparitions quand il manque des poissons")]
    [SerializeField] float delaiReapparition = 3f;
    [SerializeField] bool apparitionAuDemarrage = true;

    [Header("Effets")]
    [Tooltip("Prefab de particules pour les éclaboussures (créé par Outils > Nabil)")]
    [Header("Versions rares (chance pour chaque poisson qui apparaît)")]
    [Range(0f, 1f)] [SerializeField] float chanceGeant = 0.05f;
    [Range(0f, 1f)] [SerializeField] float chanceAlbinos = 0.01f;
    [Range(0f, 1f)] [SerializeField] float chanceDore = 0.005f;

    [SerializeField] ParticleSystem effetEclaboussure;
    [SerializeField] int gouttesParEclaboussure = 16;

    [Header("Bancs")]
    [Tooltip("La destination d'un banc change toutes les X secondes (min, max)")]
    [SerializeField] Vector2 changementCibleBanc = new Vector2(4f, 9f);

    readonly List<Poisson> actifs = new List<Poisson>();
    readonly Dictionary<EspecePoisson, Queue<Poisson>> reserve = new Dictionary<EspecePoisson, Queue<Poisson>>();
    readonly Dictionary<EspecePoisson, Vector3> ciblesBanc = new Dictionary<EspecePoisson, Vector3>();
    readonly Dictionary<EspecePoisson, float> prochainChangementBanc = new Dictionary<EspecePoisson, float>();
    ParticleSystem eclaboussure;
    float minuteur;

    public IReadOnlyList<Poisson> PoissonsActifs => actifs;
    public bool ApparitionActive { get; set; } = true;

    void Awake()
    {
        // Un seul système de particules pour toutes les éclaboussures (léger pour le Quest).
        if (effetEclaboussure != null)
        {
            eclaboussure = Instantiate(effetEclaboussure, transform);
            eclaboussure.Play();
        }
    }

    // Destination commune à tous les poissons d'un banc (même espèce).
    public Vector3 CibleBanc(EspecePoisson e)
    {
        if (!ciblesBanc.TryGetValue(e, out Vector3 c) ||
            !prochainChangementBanc.TryGetValue(e, out float t) || Time.time >= t)
        {
            c = zone.PointAleatoire(e.profondeur);
            ciblesBanc[e] = c;
            prochainChangementBanc[e] = Time.time + Random.Range(changementCibleBanc.x, changementCibleBanc.y);
        }
        return c;
    }

    // Projette des gouttes vers le haut à cet endroit.
    public void Eclabousser(Vector3 position)
    {
        if (eclaboussure == null) return;

        var parametres = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < gouttesParEclaboussure; i++)
        {
            Vector2 cote = Random.insideUnitCircle * 1.2f;
            parametres.position = position;
            parametres.velocity = new Vector3(cote.x, Random.Range(2f, 3.5f), cote.y);
            eclaboussure.Emit(parametres, 1);
        }
    }

    void Start()
    {
        if (!apparitionAuDemarrage) return;
        for (int i = 0; i < maxPoissons; i++) FaireApparaitre();
        minuteur = delaiReapparition;
    }

    void Update()
    {
        // Retire de la liste les poissons détruits (ex. avec leur flèche).
        actifs.RemoveAll(p => p == null);

        if (!ApparitionActive || actifs.Count >= maxPoissons) return;

        minuteur -= Time.deltaTime;
        if (minuteur <= 0f)
        {
            FaireApparaitre();
            minuteur = delaiReapparition;
        }
    }

    // Fait apparaître un poisson d'une espèce au hasard. Retourne null en cas d'échec.
    public Poisson FaireApparaitre()
    {
        if (zone == null || especes == null || especes.Length == 0) return null;

        EspecePoisson e = ChoisirEspece();
        if (e == null || e.prefab == null)
        {
            Debug.LogWarning($"[GenerateurPoissons] L'espèce '{(e ? e.name : "vide")}' n'a pas de prefab.", this);
            return null;
        }

        return FaireApparaitre(e, zone.PointAleatoire(e.profondeur));
    }

    // Fait apparaître un poisson de cette espèce à cet endroit (ex. les bancs, scène démo de Noah).
    public Poisson FaireApparaitre(EspecePoisson e, Vector3 position)
    {
        if (zone == null || e == null || e.prefab == null) return null;
        Poisson poisson = Prendre(e);
        poisson.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        poisson.Generateur = this;
        poisson.gameObject.SetActive(true);
        poisson.Initialiser(e, zone);

        actifs.Add(poisson);
        return poisson;
    }

    public ZoneNage Zone => zone;
    public int MaxPoissons => maxPoissons;

    // Appelé par Poisson.Retirer : remet le poisson dans la réserve.
    public void Rendre(Poisson poisson)
    {
        actifs.Remove(poisson);
        poisson.gameObject.SetActive(false);
        poisson.transform.SetParent(transform, true);

        EspecePoisson e = poisson.Espece;
        if (e == null) { Destroy(poisson.gameObject); return; }
        if (!reserve.TryGetValue(e, out Queue<Poisson> file)) reserve[e] = file = new Queue<Poisson>();
        file.Enqueue(poisson);
    }

    // Retire tous les poissons (réinitialisation du jeu).
    public void RetirerTous()
    {
        for (int i = actifs.Count - 1; i >= 0; i--)
            if (actifs[i] != null) actifs[i].Retirer();
        actifs.Clear();
    }

    // Retire tous les poissons puis en refait apparaître maxPoissons.
    public void Reinitialiser()
    {
        RetirerTous();
        for (int i = 0; i < maxPoissons; i++) FaireApparaitre();
        minuteur = delaiReapparition;
    }

    EspecePoisson ChoisirEspece()
    {
        float total = 0f;
        foreach (EspecePoisson e in especes) if (e != null) total += Mathf.Max(0f, e.frequence);
        if (total <= 0f) return null;

        float tirage = Random.value * total;
        foreach (EspecePoisson e in especes)
        {
            if (e == null) continue;
            tirage -= Mathf.Max(0f, e.frequence);
            if (tirage <= 0f) return e;
        }
        return especes[especes.Length - 1];
    }

    Poisson Prendre(EspecePoisson e)
    {
        if (reserve.TryGetValue(e, out Queue<Poisson> file))
        {
            while (file.Count > 0)
            {
                Poisson p = file.Dequeue();
                if (p != null) return p;
            }
        }
        return Instantiate(e.prefab, transform);
    }

    // Tire au hasard la version du poisson (la plus rare d'abord).
    // Les espèces de ce générateur (pour le panneau des prix d'Ayoube, par exemple).
    public System.Collections.Generic.IReadOnlyList<EspecePoisson> Especes => especes;

    public Poisson.Variante TirerVariante()
    {
        float r = Random.value;
        if (r < chanceDore) return Poisson.Variante.Dore;
        r -= chanceDore;
        if (r < chanceAlbinos) return Poisson.Variante.Albinos;
        r -= chanceAlbinos;
        if (r < chanceGeant) return Poisson.Variante.Geant;
        return Poisson.Variante.Normale;
    }
}
