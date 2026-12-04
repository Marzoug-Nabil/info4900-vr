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
    [Tooltip("Distance (m) entre les copies d'un même groupe à l'apparition")]
    [SerializeField] float espacementGroupe = 0.6f;
    [Tooltip("Secondes entre deux réapparitions quand il manque des poissons")]
    [SerializeField] float delaiReapparition = 3f;
    [SerializeField] bool apparitionAuDemarrage = true;
    [Tooltip("Part des poissons en moins sous « Profondeur Surface » (0.2 = 20 % de moins), pour la performance près du bateau. Ceux de la surface restent.")]
    [Range(0f, 1f)] [SerializeField] float reductionEnProfondeur = 0f;
    [Tooltip("Jusqu'à cette profondeur (m), les poissons ne sont pas réduits")]
    [SerializeField] float profondeurSurface = 3f;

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
    [Tooltip("Distance (m) entre deux destinations d'un banc (min, max) : le banc se promène au lieu de traverser la zone")]
    [SerializeField] Vector2 pasBanc = new Vector2(3f, 9f);
    [Tooltip("Chance qu'un poisson d'espèce en groupe apparaisse SEUL (on voit aussi des poissons isolés)")]
    [Range(0f, 1f)] [SerializeField] float chanceSolitaire = 0.25f;
    [Tooltip("Part maximale des poissons pour une même espèce (0.2 = 20 % du max) : plus de variété")]
    [Range(0.05f, 1f)] [SerializeField] float partMaxParEspece = 0.2f;

    [Header("Gros poissons de décor (requins, thons, baleine…)")]
    [Tooltip("Toujours ce nombre de gros poissons (espèces « non attrapables ») dans l'eau, EN PLUS de Max Poissons")]
    [SerializeField] int grosPoissons = 3;

    readonly List<Poisson> actifs = new List<Poisson>();
    readonly List<Poisson> decor = new List<Poisson>(); // gros poissons de décor (comptés à part)
    readonly Dictionary<EspecePoisson, Queue<Poisson>> reserve = new Dictionary<EspecePoisson, Queue<Poisson>>();
    // Chaque groupe a SA destination : deux bancs de la même espèce restent séparés.
    readonly Dictionary<int, Vector3> ciblesBanc = new Dictionary<int, Vector3>();
    readonly Dictionary<int, float> prochainChangementBanc = new Dictionary<int, float>();
    int prochainGroupe = 1;
    ParticleSystem eclaboussure;
    float minuteur, tempsCumule;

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

    // Destination commune aux poissons d'un même groupe (banc). 'depuis' = position d'un poisson du groupe.
    public Vector3 CibleBanc(EspecePoisson e, int groupe, Vector3 depuis)
    {
        if (!ciblesBanc.TryGetValue(groupe, out Vector3 c) ||
            !prochainChangementBanc.TryGetValue(groupe, out float t) || Time.time >= t)
        {
            // Le banc se promène : prochaine destination pas trop loin, à la profondeur de l'espèce.
            Vector2 cote = Random.insideUnitCircle.normalized * Random.Range(pasBanc.x, pasBanc.y);
            Vector3 p = new Vector3(depuis.x + cote.x, 0f, depuis.z + cote.y);
            Vector2 bande = zone.Bande(e, p); // profondeur selon l'eau à cet endroit
            p.y = zone.SurfaceY - Random.Range(bande.x, bande.y);
            c = Random.value < 0.15f ? zone.PointAleatoire(e) : zone.Limiter(p, bande.x); // parfois, il part plus loin
            ciblesBanc[groupe] = c;
            prochainChangementBanc[groupe] = Time.time + Random.Range(changementCibleBanc.x, changementCibleBanc.y);
        }
        return c;
    }

    // Ancienne version (un seul banc par espèce), gardée pour compatibilité.
    public Vector3 CibleBanc(EspecePoisson e) => CibleBanc(e, 0, zone != null ? zone.Boite.center : Vector3.zero);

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
        RemplirJusquAuMax();
        ReduireEnProfondeur();
        while (decor.Count < grosPoissons && FaireApparaitreDecor() != null) { }
        minuteur = delaiReapparition;
    }

    // Retire une part des poissons du dessous, sans les remplacer (le maximum baisse d'autant).
    void ReduireEnProfondeur()
    {
        if (reductionEnProfondeur <= 0f) return;
        var dessous = actifs.FindAll(p => zone.SurfaceY - p.transform.position.y > profondeurSurface);
        int enMoins = Mathf.RoundToInt(dessous.Count * reductionEnProfondeur);
        for (int i = 0; i < enMoins; i++) dessous[i * dessous.Count / enMoins].Retirer();
        maxPoissons -= enMoins;
    }

    void Update()
    {
        // 4 fois par seconde suffit : il y a une centaine de générateurs.
        tempsCumule += Time.deltaTime;
        if (tempsCumule < 0.25f) return;
        float dt = tempsCumule;
        tempsCumule = 0f;

        // Retire de la liste les poissons détruits (ex. avec leur flèche) et ceux qui ne nagent plus
        // (attrapés : au crochet, à la flèche, sur le pont) : un autre poisson apparaît à leur place.
        actifs.RemoveAll(p => p == null || p.EtatActuel != Poisson.Etat.Nage);

        if (!ApparitionActive) return;
        if (decor.Count < grosPoissons) FaireApparaitreDecor();
        if (actifs.Count >= maxPoissons) return;

        minuteur -= dt;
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
        if (e == null) return null; // toutes les espèces ont déjà leur part
        if (e.prefab == null)
        {
            Debug.LogWarning($"[GenerateurPoissons] L'espèce '{(e ? e.name : "vide")}' n'a pas de prefab.", this);
            return null;
        }

        // Plusieurs copies de la même espèce apparaissent ensemble (un petit banc), sans dépasser maxPoissons.
        int copies = Mathf.Max(1, Random.Range(e.groupe.x, Mathf.Max(e.groupe.x, e.groupe.y) + 1));
        int dejaLa = 0;
        foreach (Poisson p in actifs) if (p != null && p.Espece == e) dejaLa++;
        copies = Mathf.Min(copies, Mathf.Max(1, Mathf.Max(3, Mathf.CeilToInt(maxPoissons * partMaxParEspece)) - dejaLa));
        if (copies > 1 && Random.value < chanceSolitaire) copies = 1; // parfois un poisson tout seul
        int groupe = prochainGroupe++;
        copies = Mathf.Min(copies, Mathf.Max(1, maxPoissons - actifs.Count));

        Vector3 centre = zone.PointAleatoire(e);
        float direction = Random.Range(0f, 360f);
        Poisson premier = null;
        for (int i = 0; i < copies; i++)
        {
            Vector3 position = centre;
            if (i > 0)
            {
                Vector3 decalage = Random.insideUnitSphere * espacementGroupe;
                decalage.y *= 0.4f;
                position = zone.Limiter(centre + decalage, zone.Bande(e, centre).x);
            }

            Poisson poisson = Prendre(e);
            poisson.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, direction + Random.Range(-20f, 20f), 0f));
            poisson.Generateur = this;
            poisson.gameObject.SetActive(true);
            poisson.Initialiser(e, zone);
            PoissonComportement c = poisson.GetComponent<PoissonComportement>();
            if (c != null) c.DefinirGroupe(groupe, copies > 1);
            actifs.Add(poisson);
            if (premier == null) premier = poisson;
        }
        return premier;
    }

    // Fait apparaître des poissons (par groupes) jusqu'à maxPoissons.
    void RemplirJusquAuMax()
    {
        for (int essais = 0; actifs.Count < maxPoissons && essais < maxPoissons * 2; essais++)
            if (FaireApparaitre() == null) break;
    }

    // Fait apparaître UN poisson de cette espèce à cet endroit (ex. les bancs de la scène démo de Noah).
    public Poisson FaireApparaitre(EspecePoisson e, Vector3 position)
    {
        if (zone == null || e == null || e.prefab == null) return null;
        Poisson poisson = Prendre(e);
        poisson.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        poisson.Generateur = this;
        poisson.gameObject.SetActive(true);
        poisson.Initialiser(e, zone);
        PoissonComportement c = poisson.GetComponent<PoissonComportement>();
        if (c != null) c.DefinirGroupe(prochainGroupe++, false);
        actifs.Add(poisson);
        return poisson;
    }

    // Un gros poisson de décor, d'une espèce qui n'est pas déjà dans l'eau si possible.
    Poisson FaireApparaitreDecor()
    {
        if (zone == null || especes == null) return null;
        var possibles = new List<EspecePoisson>();
        foreach (EspecePoisson e in especes)
            if (e != null && !e.attrapable && e.prefab != null) possibles.Add(e);
        if (possibles.Count == 0) return null;

        var absentes = possibles.FindAll(e => !decor.Exists(p => p != null && p.Espece == e));
        List<EspecePoisson> choix = absentes.Count > 0 ? absentes : possibles;
        EspecePoisson espece = choix[Random.Range(0, choix.Count)];

        Poisson poisson = Prendre(espece);
        poisson.transform.SetPositionAndRotation(zone.PointAleatoire(espece), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        poisson.Generateur = this;
        poisson.gameObject.SetActive(true);
        poisson.Initialiser(espece, zone);
        PoissonComportement c = poisson.GetComponent<PoissonComportement>();
        if (c != null) c.DefinirGroupe(prochainGroupe++, false);
        decor.Add(poisson);
        return poisson;
    }

    public ZoneNage Zone => zone;
    public int MaxPoissons => maxPoissons;

    // Appelé par Poisson.Retirer : remet le poisson dans la réserve.
    public void Rendre(Poisson poisson)
    {
        actifs.Remove(poisson);
        decor.Remove(poisson);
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
        for (int i = decor.Count - 1; i >= 0; i--)
            if (decor[i] != null) decor[i].Retirer();
        decor.Clear();
    }

    // Retire tous les poissons puis en refait apparaître maxPoissons.
    public void Reinitialiser()
    {
        RetirerTous();
        RemplirJusquAuMax();
        while (decor.Count < grosPoissons && FaireApparaitreDecor() != null) { }
        minuteur = delaiReapparition;
    }

    // Espèce au hasard (selon 'frequence'), sans qu'une seule espèce prenne toute la place.
    EspecePoisson ChoisirEspece()
    {
        int limite = Mathf.Max(3, Mathf.CeilToInt(maxPoissons * partMaxParEspece));
        var compte = new Dictionary<EspecePoisson, int>();
        foreach (Poisson p in actifs)
            if (p != null && p.Espece != null) compte[p.Espece] = compte.TryGetValue(p.Espece, out int n) ? n + 1 : 1;

        float total = 0f;
        foreach (EspecePoisson e in especes)
            if (e != null && e.attrapable && (!compte.TryGetValue(e, out int n) || n < limite)) total += Mathf.Max(0f, e.frequence);
        if (total <= 0f) return null;

        float tirage = Random.value * total;
        foreach (EspecePoisson e in especes)
        {
            if (e == null || !e.attrapable || (compte.TryGetValue(e, out int n) && n >= limite)) continue; // le décor est géré à part
            tirage -= Mathf.Max(0f, e.frequence);
            if (tirage <= 0f) return e;
        }
        return null;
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
