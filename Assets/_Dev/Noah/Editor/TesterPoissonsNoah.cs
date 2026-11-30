using System;
using System.Collections;
using System.IO;
using System.Linq;
using NaughtyWaterBuoyancy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Compte les poissons de 01_Bateau en mode Play, sans rien enregistrer.
/// - Menu Outils → Noah → Tester la quantité de poissons
/// - Ligne de commande (Unity fermé) : -executeMethod TesterPoissonsNoah.LancerCLI (rapport dans Logs/TestPoissons)
/// Tests : nombre par zone, répartition en profondeur (surtout dans les eaux profondes), au moins 8 poissons
/// à portée de la canne et de l'arc au point de pêche, même quand on en attrape plusieurs d'affilée.
/// </summary>
[InitializeOnLoad]
public static class TesterPoissonsNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string CleActif = "TestPoissons.Actif";
    const string CleCLI = "TestPoissons.CLI";
    const float PorteePeche = 4.5f; // sous la surface : le flotteur attire à 5 m, la flèche va à 5-7 m

    static IEnumerator routine;
    static float attenteJusqua;
    static int echecs;
    static string Rapport => Path.GetFullPath("Logs/TestPoissons/rapport.txt");

    [MenuItem("Outils/Noah/Tester la quantité de poissons")]
    static void Menu() => Demarrer(false);

    public static void LancerCLI() => Demarrer(true);

    static void Demarrer(bool cli)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Rapport));
        File.WriteAllText(Rapport, $"Test de la quantité de poissons — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterPoissonsNoah()
    {
        if (!SessionState.GetBool(CleActif, false)) return;
        EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredPlayMode) Lancer(); };
        if (EditorApplication.isPlaying) Lancer();
    }

    static void Lancer()
    {
        if (routine != null) return;
        routine = Tests();
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (!EditorApplication.isPlaying || Time.realtimeSinceStartup < attenteJusqua) return;
        bool encore;
        try
        {
            encore = routine.MoveNext();
            if (encore) attenteJusqua = Time.realtimeSinceStartup + (routine.Current is float s ? s : 0f);
        }
        catch (Exception e) { Echec("Test interrompu : " + e); encore = false; }
        if (encore) return;

        EditorApplication.update -= Avancer;
        routine = null;
        SessionState.SetBool(CleActif, false);
        Ligne($"\nBILAN : {echecs} échec(s).");
        Debug.Log($"[Test poissons] {echecs} échec(s). Rapport : {Rapport}");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(echecs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Ligne(string t) => File.AppendAllText(Rapport, t + "\n");
    static void Verifier(bool ok, string t) { if (!ok) echecs++; Ligne((ok ? "  [OK]    " : "  [ÉCHEC] ") + t); }
    static void Echec(string t) { echecs++; Ligne("  [ÉCHEC] " + t); }

    static float PartBateau;
    static bool Nage(Poisson p) => p != null && p.EtatActuel == Poisson.Etat.Nage;

    static IEnumerator Tests()
    {
        yield return 5f; // zones mesurées, générateurs remplis
        var eau = Object.FindAnyObjectByType<WaterVolume>();
        var gens = Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None);

        // ---------- 1. Nombre par zone ----------
        Ligne("\n1. Poissons par zone");
        string[] familles = { "PechePointDePeche", "PecheSurface", "PecheCarte_", "PecheProfond_" };
        foreach (var f in familles)
        {
            var g = gens.Where(x => x.name.StartsWith(f)).ToArray();
            Ligne($"  {f,-18} {g.Length,2} zone(s) : {g.Sum(x => x.PoissonsActifs.Count(Nage)),5} poissons (max {g.Sum(x => x.MaxPoissons)})");
        }
        var bateau = gens.Where(x => !familles.Any(f => x.name.StartsWith(f))).ToArray();
        Ligne($"  {"Bateau",-18} {bateau.Length,2} zone(s) : {bateau.Sum(x => x.PoissonsActifs.Count(Nage)),5} poissons (max {bateau.Sum(x => x.MaxPoissons)})");
        int total = gens.Sum(x => x.PoissonsActifs.Count(Nage)), max = gens.Sum(x => x.MaxPoissons);
        Verifier(total >= max * 0.9f, $"Total : {total} poissons (max {max})");
        var opt = Object.FindAnyObjectByType<OptimiseurPoissons>();
        Vector3 oeil = Camera.main.transform.position;
        int proches = gens.SelectMany(g => g.PoissonsActifs).Count(p => p != null && Vector3.Distance(p.transform.position, oeil) < 40f);
        Ligne($"  [INFO]  Depuis le point de départ du joueur : {proches} poissons à moins de 40 m (dessinés et animés sur le Quest)" +
              (opt != null ? $", OptimiseurPoissons : {opt.Actifs} actifs" : ""));

        // Diagnostic : où sont les poissons des zones près du bateau ?
        foreach (var g in gens.Where(x => !familles.Skip(2).Any(f => x.name.StartsWith(f))))
        {
            var ps = g.PoissonsActifs.Where(Nage).Select(p => p.transform.position).ToList();
            if (ps.Count == 0) { Ligne($"  [INFO]  {g.name} : aucun poisson"); continue; }
            var bb = new Bounds(ps[0], Vector3.zero); foreach (var q in ps) bb.Encapsulate(q);
            Ligne($"  [INFO]  {g.name} : zone {g.Zone.Boite.center} {g.Zone.Boite.size}, poissons dans {bb.center} {bb.size}, surface {g.Zone.SurfaceY:F1}");
        }

        // ---------- 1b. Près du bateau / au large ----------
        var coque = GameObject.Find("StylShip_Body");
        Vector3 centreBateau = coque != null ? coque.GetComponent<Renderer>().bounds.center : Vector3.zero;
        var nageurs = gens.SelectMany(g => g.PoissonsActifs.Where(Nage)).ToList();
        float Dist(Poisson p) { Vector3 d = p.transform.position - centreBateau; d.y = 0f; return d.magnitude; }
        float[] rayons = { 0f, 30f, 60f, 120f, 250f, 10000f };
        Ligne($"\n1b. Distance au bateau (à plat) ; eau : {eau.GetComponent<Collider>().bounds.size}");
        for (int i = 0; i < rayons.Length - 1; i++)
        {
            int n = nageurs.Count(p => Dist(p) >= rayons[i] && Dist(p) < rayons[i + 1]);
            Ligne($"  {rayons[i],4:0}-{(rayons[i + 1] > 5000 ? "∞" : rayons[i + 1].ToString("0")),-4} m : {n,5} ({100f * n / Mathf.Max(1, nageurs.Count):0} %)");
        }
        PartBateau = nageurs.Count(p => Dist(p) < 60f) / (float)Mathf.Max(1, nageurs.Count);
        Verifier(PartBateau > 0.2f && PartBateau < 0.3f, $"~25 % des poissons à moins de 60 m du bateau ({100f * PartBateau:0} %), ~75 % plus loin");
        // Étalement : poissons par case de 25 m sur la zone de nage (aucune case vide, pas d'énormes écarts).
        Bounds be = eau.GetComponent<Collider>().bounds;
        var cases = new int[8, 8];
        foreach (var p in nageurs)
        {
            int ci = Mathf.Clamp((int)((p.transform.position.x - be.min.x) / be.size.x * 8f), 0, 7);
            int cj = Mathf.Clamp((int)((p.transform.position.z - be.min.z) / be.size.z * 8f), 0, 7);
            cases[ci, cj]++;
        }
        var valeurs = cases.Cast<int>().ToArray();
        Ligne($"  Par case de 25 m : min {valeurs.Min()}, médiane {valeurs.OrderBy(v => v).ElementAt(32)}, max {valeurs.Max()}");
        Verifier(valeurs.Min() >= 10, "Aucune case de la zone de nage sans poissons (≥ 10 par case de 25 m)");

        // ---------- 2. Profondeur ----------
        Ligne("\n2. Répartition en profondeur (poissons qui nagent)");
        var tous = gens.SelectMany(g => g.PoissonsActifs.Where(Nage).Select(p => (p, g))).ToList();
        float[] bornes = { 0f, 5f, 15f, 30f, 45f, 70f, 1000f };
        for (int i = 0; i < bornes.Length - 1; i++)
        {
            int n = tous.Count(t => { float d = eau.GetWaterLevel(t.p.transform.position) - t.p.transform.position.y; return d >= bornes[i] && d < bornes[i + 1]; });
            Ligne($"  {bornes[i],4:0}-{(bornes[i + 1] > 500 ? "∞" : bornes[i + 1].ToString("0")),-4} m : {n,5}");
        }
        // Eaux profondes : là où le fond est à plus de 30 m, combien de poissons sont dans la moitié basse de l'eau ?
        int profondEau = 0, basEau = 0, gouffre = 0;
        foreach (var (p, g) in tous)
        {
            Vector3 pos = p.transform.position;
            float surface = g.Zone.SurfaceY, hauteur = surface - g.Zone.FondA(pos);
            if (hauteur < 30f) continue;
            profondEau++;
            if (surface - pos.y > hauteur * 0.5f) basEau++;
            if (surface - pos.y > 70f) gouffre++;
        }
        Ligne($"  Fond à plus de 30 m : {profondEau} poissons, dont {basEau} dans la moitié basse de l'eau et {gouffre} sous 70 m");
        Verifier(basEau >= 500, $"Les eaux profondes sont peuplées jusqu'en bas ({basEau} poissons dans la moitié basse)");
        Verifier(tous.Count(t => eau.GetWaterLevel(t.p.transform.position) - t.p.transform.position.y < 15f) >= 900,
                 "Les poissons des niveaux hauts sont toujours là (≥ 900 à moins de 15 m)");

        // ---------- 2b. Les poissons qui valent le plus sont au fond ----------
        Ligne("\n2b. Espèces à 100 $ et plus, versions dorées / albinos, baudroies et crabes dorés");
        bool Profonde(GenerateurPoissons g) => g.name.StartsWith("PecheProfond_");
        // (un « géant » d'une espèce moyenne peut dépasser 100 $ près de la surface : seules l'espèce et les versions dorée / albinos comptent)
        var chers = tous.Where(t => t.p.Espece.prixParPoisson >= 100f || t.p.VarianteActuelle == Poisson.Variante.Dore ||
                                    t.p.VarianteActuelle == Poisson.Variante.Albinos ||
                                    t.p.Espece.name == "Espece_Baudroie" || t.p.Espece.name == "Espece_CrabeDore").ToList();
        int horsFond = chers.Count(t => !Profonde(t.g));
        float profMoy = chers.Count > 0 ? chers.Average(t => eau.GetWaterLevel(t.p.transform.position) - t.p.transform.position.y) : 0f;
        Ligne($"  {chers.Count} poissons chers, profondeur moyenne {profMoy:0} m ; {horsFond} hors des zones profondes");
        Verifier(chers.Count >= 100 && horsFond == 0, "Les poissons qui valent le plus ne sont que dans les grands fonds");
        var baudroies = tous.Where(t => t.p.Espece.name == "Espece_Baudroie").ToList();
        float baudMin = baudroies.Count > 0 ? baudroies.Min(t => eau.GetWaterLevel(t.p.transform.position) - t.p.transform.position.y) : 0f;
        Verifier(baudroies.Count > 0 && baudMin > 12f, $"Baudroies seulement en eau profonde ({baudroies.Count}, la moins profonde à {baudMin:0} m)");
        Verifier(baudroies.All(t => t.p.transform.Find("Modele") == null || t.p.GetComponentsInChildren<Transform>(true).Any(x => x.name == "Lueur")),
                 "Chaque baudroie a sa lueur au bout de l'antenne");
        var crabesDores = tous.Where(t => t.p.Espece.name == "Espece_CrabeDore").ToList();
        float ecartFond = crabesDores.Count > 0 ? crabesDores.Average(t => t.p.transform.position.y - t.g.Zone.FondA(t.p.transform.position)) : 99f;
        Verifier(crabesDores.Count >= 10 && ecartFond < 1.5f,
                 $"Crabes dorés sur le fond des grands fonds ({crabesDores.Count}, à {ecartFond:0.0} m du fond en moyenne, {crabesDores.FirstOrDefault().p?.Valeur ?? 0f:0} $ chacun)");
        int doresSurface = tous.Count(t => !Profonde(t.g) && (t.p.VarianteActuelle == Poisson.Variante.Dore || t.p.VarianteActuelle == Poisson.Variante.Albinos));
        Verifier(doresSurface == 0, $"Pas de version dorée ou albinos près de la surface ({doresSurface})");

        // ---------- 3. À portée de la canne et de l'arc au point de pêche ----------
        Ligne($"\n3. Point de pêche : poissons à moins de {PorteePeche} m sous l'eau (zone PecheSurface), en en prenant 3 toutes les 2 s");
        var surfaceGen = gens.FirstOrDefault(g => g.name == "PecheSurface");
        if (surfaceGen == null) { Echec("Zone PecheSurface introuvable (relancer Intégrer les poissons de Nabil)"); yield break; }
        Ligne($"  Espèces : {string.Join(", ", surfaceGen.Especes.Select(e => e.name.Replace("Espece_", "")))}");
        int minimum = int.MaxValue, pris = 0;
        float prochainePrise = Time.time + 2f;
        for (float t0 = Time.time; Time.time - t0 < 30f;)
        {
            Bounds b = surfaceGen.Zone.Boite;
            int n = gens.SelectMany(g => g.PoissonsActifs).Where(Nage).Count(p =>
            {
                Vector3 pos = p.transform.position;
                return pos.x >= b.min.x && pos.x <= b.max.x && pos.z >= b.min.z && pos.z <= b.max.z &&
                       eau.GetWaterLevel(pos) - pos.y <= PorteePeche && p.Espece != null && p.Espece.attrapable && p.Espece.appetit > 0f;
            });
            if (Time.time - t0 > 1f) minimum = Mathf.Min(minimum, n);
            if (Time.time >= prochainePrise)
            {
                prochainePrise = Time.time + 2f;
                foreach (var p in surfaceGen.PoissonsActifs.Where(Nage).Take(3).ToList()) { p.Retirer(); pris++; }
            }
            yield return 0.1f;
        }
        Verifier(minimum >= 8, $"Toujours au moins 8 poissons attrapables à portée (minimum observé : {minimum}, {pris} poissons pris pendant le test)");
    }
}
