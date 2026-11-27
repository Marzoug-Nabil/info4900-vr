using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Scène démo de Noah : bancs de petits poissons (espèces « enBanc » de Nabil) en plus des poissons seuls.
/// Chaque banc est une espèce différente : ses poissons suivent la même destination (CibleBanc du générateur).
/// Un poisson pêché est remplacé par un nouveau qui apparaît ailleurs dans la zone et rejoint son banc.
/// </summary>
[DefaultExecutionOrder(100)] // après le Start du générateur (qui fait apparaître ses poissons)
public class BancsDePoissons : MonoBehaviour
{
    public GenerateurPoissons generateur;
    [Tooltip("Petites espèces qui nagent en banc. Chaque banc en prend une différente.")]
    public EspecePoisson[] especes;
    public int nombreBancs = 4;
    public int poissonsParBanc = 8;
    [Tooltip("Rayon du groupe à l'apparition (m).")]
    public float rayon = 1.2f;
    [Tooltip("Secondes entre deux remplacements de poissons pêchés.")]
    public float delaiRemplacement = 1.5f;

    class Banc
    {
        public EspecePoisson espece;
        public readonly List<Poisson> membres = new List<Poisson>();
    }

    readonly List<Banc> bancs = new List<Banc>();
    float minuteur;

    public int NombreBancs => bancs.Count;
    public int PoissonsDansLesBancs => bancs.Sum(b => b.membres.Count);

    void Start()
    {
        if (generateur == null || generateur.Zone == null || especes == null) return;
        var choix = especes.Where(e => e != null && e.prefab != null).OrderBy(_ => Random.value).Take(nombreBancs);
        foreach (var e in choix)
        {
            var banc = new Banc { espece = e };
            Vector3 centre = generateur.Zone.PointAleatoire(e.profondeur);
            for (int i = 0; i < poissonsParBanc; i++)
                Ajouter(banc, generateur.Zone.Limiter(centre + Random.insideUnitSphere * rayon, e.profondeur.x));
            bancs.Add(banc);
        }

        // Le générateur a déjà rempli la zone jusqu'à son maximum : on retire des poissons seuls pour faire la place des bancs.
        int enTrop = generateur.PoissonsActifs.Count - generateur.MaxPoissons;
        var seuls = generateur.PoissonsActifs.Where(p => p != null && !bancs.Any(b => b.membres.Contains(p))).Take(Mathf.Max(0, enTrop)).ToList();
        foreach (var p in seuls) p.Retirer();
    }

    void Update()
    {
        minuteur -= Time.deltaTime;
        if (minuteur > 0f) return;
        minuteur = delaiRemplacement;

        foreach (var banc in bancs)
        {
            // Pêché (accroché, sorti de l'eau) ou rendu au générateur (peut-être réutilisé pour une autre espèce).
            banc.membres.RemoveAll(p => p == null || !p.gameObject.activeInHierarchy || p.Espece != banc.espece || p.EtatActuel != Poisson.Etat.Nage);
            if (banc.membres.Count < poissonsParBanc)
            {
                // Un seul à la fois, ailleurs dans la zone : il rejoint le banc en nageant.
                Ajouter(banc, generateur.Zone.PointAleatoire(banc.espece.profondeur));
                return;
            }
        }
    }

    void Ajouter(Banc banc, Vector3 position)
    {
        var p = generateur.FaireApparaitre(banc.espece, position);
        if (p != null) banc.membres.Add(p);
    }
}
