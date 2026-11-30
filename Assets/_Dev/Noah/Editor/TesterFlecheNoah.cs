using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NaughtyWaterBuoyancy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Teste la pêche à la flèche dans 01_Bateau, en mode Play, sans rien enregistrer.
/// - Menu Outils → Noah → Tester la flèche sur les poissons
/// - Ligne de commande (Unity fermé) : -executeMethod TesterFlecheNoah.LancerCLI (rapport dans Logs/TestFleche)
/// Tests : profondeur atteinte, poisson harponné sous l'eau, poisson qui pend à la pointe, poisson raté traversé.
/// </summary>
[InitializeOnLoad]
public static class TesterFlecheNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string CleActif = "TestFleche.Actif";
    const string CleCLI = "TestFleche.CLI";

    static IEnumerator routine;
    static float attenteJusqua;
    static int echecs;
    static string Rapport => Path.GetFullPath("Logs/TestFleche/rapport.txt");

    [MenuItem("Outils/Noah/Tester la flèche sur les poissons")]
    static void Menu() => Demarrer(false);

    public static void LancerCLI() => Demarrer(true);

    static void Demarrer(bool cli)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Rapport));
        File.WriteAllText(Rapport, $"Test de la flèche sur les poissons — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterFlecheNoah()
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
        Debug.Log($"[Test flèche] {echecs} échec(s). Rapport : {Rapport}");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(echecs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Ligne(string t) => File.AppendAllText(Rapport, t + "\n");
    static void Verifier(bool ok, string t) { if (!ok) echecs++; Ligne((ok ? "  [OK]    " : "  [ÉCHEC] ") + t); }
    static void Echec(string t) { echecs++; Ligne("  [ÉCHEC] " + t); }

    static IEnumerator Tests()
    {
        yield return 3f; // poissons générés, eau prête
        var eau = Object.FindAnyObjectByType<WaterVolume>();
        var fleches = Object.FindObjectsByType<Fleche>(FindObjectsSortMode.None).Where(f => !f.EstTenue).ToList();
        if (eau == null || fleches.Count == 0) { Echec($"Eau {(eau != null ? "ok" : "absente")}, {fleches.Count} flèche(s) libre(s)"); yield break; }
        while (fleches.Count < 3) fleches.Add(Object.Instantiate(fleches[0])); // copies pour les trois tests
        for (int k = 1; k < fleches.Count; k++) fleches[k].gameObject.SetActive(false); // ressorties au moment du tir
        yield return 0.2f;

        // ---------- 1. Profondeur : tir fort vers le bas, sans poisson sur le trajet ----------
        Ligne("\n1. Profondeur atteinte (tir à 45 m/s vers le bas, en biais de 45°)");
        var f1 = fleches[0];
        Vector3 loin = eau.transform.position + new Vector3(40f, 0f, 40f);
        Vector3 depart = new Vector3(loin.x, eau.GetWaterLevel(loin) + 1.5f, loin.z);
        Vector3 dir = new Vector3(0f, -1f, 1f).normalized;
        f1.transform.SetParent(null, true); // plus sur le râtelier du bateau
        f1.Placer(depart - dir * 0.4f, Quaternion.LookRotation(dir));
        f1.Tirer(dir * 45f);
        float yMin = depart.y, surface = eau.GetWaterLevel(depart);
        float vCoule = 0f;
        for (float t = 0f; t < 3f; t += 0.05f)
        {
            yMin = Mathf.Min(yMin, f1.Pointe.position.y);
            if (surface - f1.Pointe.position.y > 1f && f1.Corps.linearVelocity.magnitude < 4f) vCoule = Mathf.Max(vCoule, -f1.Corps.linearVelocity.y); // phase où elle coule
            yield return 0.05f;
        }
        bool auFond = Physics.Raycast(f1.Pointe.position + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore);
        if (auFond) Ligne("  [INFO]  La flèche est arrivée sur le fond");
        Ligne($"  Pointe descendue à {surface - yMin:F1} m sous la surface en 3 s ; en coulant, elle va jusqu'à {vCoule:F1} m/s");
        Verifier(surface - yMin > 4f || auFond, "La flèche descend à plus de 4 m (ou jusqu'au fond)");
        Verifier(vCoule > 1.2f, "En coulant, elle va encore assez vite pour harponner (> 1,2 m/s)");

        foreach (var g in Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None))
            Ligne($"  [INFO]  Générateur {g.name} : {g.PoissonsActifs.Count} poissons (max {g.MaxPoissons}), zone centrée en {g.Zone.Boite.center}, profondeur {g.Zone.Profondeur:F0} m");
        var profondeurs = Object.FindObjectsByType<Poisson>(FindObjectsSortMode.None)
            .Where(p => p.GetComponent<CrustaceComportement>() == null)
            .Select(p => eau.GetWaterLevel(p.transform.position) - p.transform.position.y).OrderBy(d => d).ToList();
        if (profondeurs.Count > 0)
            Ligne($"  [INFO]  {profondeurs.Count} poissons (sans les crustacés) : de {profondeurs[0]:F1} à {profondeurs[^1]:F1} m, " +
                  $"médiane {profondeurs[profondeurs.Count / 2]:F1} m, {profondeurs.Count(d => d > 5f)} à plus de 5 m");

        // ---------- Poissons sur toute la carte ----------
        Ligne("\nPoissons sur la carte");
        yield return 3f; // laisser les crabes rejoindre le fond
        var tousPoissons = Object.FindObjectsByType<Poisson>(FindObjectsSortMode.None).Where(p => p.EtatActuel == Poisson.Etat.Nage).ToList();
        int total = Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None).Sum(g => g.PoissonsActifs.Count);
        var opt = Object.FindAnyObjectByType<OptimiseurPoissons>();
        Ligne($"  [INFO]  {total} poissons en jeu ; {(opt != null ? opt.Actifs.ToString() : "?")} actifs près de la caméra (les autres en pause)");
        Verifier(total >= 400, $"Au moins 400 poissons ({total})");
        Verifier(opt != null && opt.Actifs < total, "L'optimiseur met en pause les poissons lointains");
        var sols = new HashSet<Collider>(Object.FindAnyObjectByType<DecorInstancie>()?.GetComponentsInChildren<Collider>() ?? new Collider[0]);
        var crabes = tousPoissons.Where(p => p.GetComponent<CrustaceComportement>() != null).ToList();
        int flottants = 0; float pire = 0f;
        foreach (var c in crabes)
        {
            // Sol le plus haut sous le crabe (relief, gros rochers, tunnels, piliers).
            float solY = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(c.transform.position + Vector3.up * 0.5f, Vector3.down, 200f))
                if (sols.Contains(h.collider)) solY = Mathf.Max(solY, h.point.y);
            if (float.IsNegativeInfinity(solY)) continue;
            float ecart = c.transform.position.y - solY;
            if (ecart > 0.6f) { flottants++; pire = Mathf.Max(pire, ecart); }
        }
        Verifier(crabes.Count > 0 && flottants <= crabes.Count / 20, $"Crabes sur le fond : {crabes.Count - flottants}/{crabes.Count} à moins de 60 cm du sol" + (flottants > 0 ? $" (pire {pire:F1} m)" : ""));
        var prof = tousPoissons.Where(p => p.GetComponent<CrustaceComportement>() == null).Select(p => eau.GetWaterLevel(p.transform.position) - p.transform.position.y).OrderBy(d => d).ToList();
        if (prof.Count > 0)
            Ligne($"  [INFO]  Profondeur des poissons : {prof.Count(d => d < 10f)} à moins de 10 m, {prof.Count(d => d >= 10f && d < 25f)} de 10 à 25 m, " +
                  $"{prof.Count(d => d >= 25f && d < 50f)} de 25 à 50 m, {prof.Count(d => d >= 50f)} plus bas (max {prof[^1]:F0} m)");
        Verifier(prof.Count(d => d >= 25f) > 20, "Des poissons nagent aussi en profondeur (plus de 25 m)");
        foreach (var g in Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None).Where(g => g.name.EndsWith("3_3")))
        {
            var pr = g.PoissonsActifs.Where(p => p != null).Select(p => (p.Espece.name, d: eau.GetWaterLevel(p.transform.position) - p.transform.position.y,
                                                                          b: g.Zone.Bande(p.Espece, p.transform.position), fond: g.Zone.SurfaceY - g.Zone.FondA(p.transform.position))).ToList();
            Ligne($"  [DIAG]  {g.name} (fond mesuré {g.Zone.FondMesure}) : " + string.Join(" ; ", pr.Take(8).Select(x => $"{x.name} à {x.d:F1} m (bande {x.b.x:F1}-{x.b.y:F1}, fond {x.fond:F0})")));
        }

        // ---------- Lampe de plongée ----------
        Ligne("\nLampe de plongée");
        var lampe = Object.FindAnyObjectByType<LampePoche>();
        Verifier(lampe != null, "La lampe est installée (avec la montre)");
        if (lampe != null)
        {
            typeof(BouteilleOxygene).GetProperty("Equipee").SetValue(null, true); // comme si la bouteille était achetée
            var origine = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var nage = origine.GetComponentsInChildren<Behaviour>().Where(b => b is CharacterController == false && b.GetType().Name == "NageFluide").ToList();
            Vector3 avant = origine.transform.position;
            origine.transform.position = new Vector3(avant.x - 12f, eau.GetWaterLevel(avant) - 9f, avant.z);
            yield return 0.3f;
            var mains = Object.FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (mains.All(m => !m.gameObject.activeInHierarchy))
                Ligne("  [INFO]  Sans casque, les mains virtuelles sont cachées : la lampe (au poignet) aussi. Allumage non testé ici.");
            else
                Verifier(lampe.Allumee, $"Allumée toute seule à {eau.GetWaterLevel(origine.Camera.transform.position) - origine.Camera.transform.position.y:F0} m de profondeur");
            origine.transform.position = avant;
            yield return 0.3f;
            Verifier(!lampe.Allumee, "Éteinte de retour sur le bateau");
        }

        // ---------- 2. Poisson harponné sous l'eau ----------
        Ligne("\n2. Poisson harponné (tir vertical depuis 1,5 m au-dessus de l'eau)");
        Poisson cible = ChoisirPoisson(eau, null, out float profondeur);
        if (cible == null) { Echec("Aucun poisson attrapable visible depuis la surface"); yield break; }
        var f2 = fleches[1];
        f2.chances = new PriseCrochet.Chances(1f, 1f, 1f, false); // pas de hasard pour le test
        Immobiliser(cible);
        Ligne($"  Cible : {cible.NomAffiche} à {profondeur:F1} m sous la surface");
        Tirer(f2, cible, eau, 30f);
        Vector3 posCible = cible.transform.position;
        float ecartMin = float.MaxValue;
        for (float t = 0f; t < 5f && f2.PoissonPique == null; t += 0.05f)
        {
            Vector3 d = f2.Pointe.position - cible.GetComponent<CapsuleCollider>().bounds.center;
            if (Mathf.Abs(d.y) < 1f) ecartMin = Mathf.Min(ecartMin, new Vector2(d.x, d.z).magnitude);
            yield return 0.05f;
        }
        if (f2.PoissonPique != cible)
            Ligne($"  [DIAG]  poisson déplacé de {Vector3.Distance(posCible, cible.transform.position):F2} m pendant le tir ; " +
                  $"écart horizontal pointe-poisson au passage {(ecartMin < 1e6f ? ecartMin.ToString("F2") : "-")} m ; rayon hitbox {cible.GetComponent<CapsuleCollider>().radius * cible.transform.lossyScale.x:F2} m ; " +
                  $"scripts actifs : {string.Join(", ", cible.GetComponents<MonoBehaviour>().Where(b => b.enabled).Select(b => b.GetType().Name))}");
        Verifier(f2.PoissonPique == cible, f2.PoissonPique == cible ? "Poisson harponné" :
            $"Poisson NON harponné (pointe à {f2.Pointe.position.y - eau.GetWaterLevel(f2.Pointe.position):F1} m, état du poisson {cible.EtatActuel})");
        if (f2.PoissonPique != cible) Diagnostic(f2);
        if (f2.PoissonPique == cible)
        {
            yield return 1.5f;
            var cap = cible.GetComponent<CapsuleCollider>();
            Vector3 axe = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
            float angle = Vector3.Angle(cible.transform.TransformDirection(axe), Vector3.up);
            Vector3 bouche = cible.transform.TransformPoint(cap.center + axe * (cap.height * 0.5f - cap.radius * 0.5f));
            Verifier(angle < 20f, $"Le poisson pend sous la pointe (penché de {angle:F0}° par rapport à la verticale)");
            Verifier(Vector3.Distance(bouche, f2.Pointe.position) < 0.02f, $"Bouche sur la pointe ({Vector3.Distance(bouche, f2.Pointe.position) * 100f:F1} cm)");
            Verifier(cible.EtatActuel == Poisson.Etat.Attrape && cible.transform.IsChildOf(f2.transform), "Le poisson est attrapé et suit la flèche");
            // La flèche bouge : le poisson se balance puis se redresse.
            f2.Corps.isKinematic = true;
            f2.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * f2.transform.rotation;
            yield return 1f;
            angle = Vector3.Angle(cible.transform.TransformDirection(axe), Vector3.up);
            Verifier(angle < 20f, $"Après une rotation de la flèche, il pend toujours ({angle:F0}°)");
        }

        // ---------- Réapparition : le poisson attrapé est remplacé ----------
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>();
        if (gen != null && f2.PoissonPique == cible)
        {
            yield return 0.1f;
            bool compte = gen.PoissonsActifs.Contains(cible);
            Verifier(!compte, "Le poisson attrapé ne compte plus parmi les poissons qui nagent");
            int avant = gen.PoissonsActifs.Count;
            for (float t = 0f; t < 6f && gen.PoissonsActifs.Count < gen.MaxPoissons; t += 0.2f) yield return 0.2f;
            Verifier(gen.PoissonsActifs.Count >= gen.MaxPoissons, $"Réapparition : {avant} → {gen.PoissonsActifs.Count} poissons (max {gen.MaxPoissons})");
        }

        // ---------- 3. Poisson raté : la flèche continue ----------
        Ligne("\n3. Poisson raté (chance 0) : la flèche le traverse");
        Poisson autre = ChoisirPoisson(eau, cible, out profondeur);
        if (autre == null) { Ligne("  [INFO]  Pas d'autre poisson visible : test sauté"); yield break; }
        var f3 = fleches[2];
        f3.chances = new PriseCrochet.Chances(0f, 0f, 0f, false);
        Immobiliser(autre);
        Tirer(f3, autre, eau, 30f);
        float yPoisson = autre.transform.position.y;
        float yMin3 = float.MaxValue;
        for (float t = 0f; t < 2f; t += 0.05f) { yMin3 = Mathf.Min(yMin3, f3.Pointe.position.y); yield return 0.05f; }
        Verifier(f3.PoissonPique == null && autre.EtatActuel == Poisson.Etat.Nage, "Le poisson raté n'est pas attrapé");
        Verifier(yMin3 < yPoisson - 0.3f, $"La flèche est passée sous le poisson raté ({yPoisson - yMin3:F1} m plus bas)");
    }

    static void Diagnostic(Fleche f)
    {
        Ligne($"  [DIAG]  flèche : cinématique {f.Corps.isKinematic}, vitesse {f.Corps.linearVelocity}, parent " +
              $"{(f.transform.parent != null ? f.transform.parent.name + " (" + f.transform.parent.root.name + ")" : "aucun")}");
        foreach (var c in Physics.OverlapSphere(f.Pointe.position, 0.3f, ~0, QueryTriggerInteraction.Collide))
            if (c.attachedRigidbody == null || c.attachedRigidbody != f.Corps)
                Ligne($"  [DIAG]  près de la pointe : {c.name} ({c.GetType().Name}, trigger {c.isTrigger}, couche {LayerMask.LayerToName(c.gameObject.layer)}, racine {c.transform.root.name})");
    }

    // Poisson attrapable, sous l'eau, sans obstacle au-dessus de lui.
    static Poisson ChoisirPoisson(WaterVolume eau, Poisson sauf, out float profondeur)
    {
        profondeur = 0f;
        foreach (var p in Object.FindObjectsByType<Poisson>(FindObjectsSortMode.None)
                     .Where(p => p != sauf && p.PeutEtreAttrape && p.GetComponent<CapsuleCollider>() != null &&
                                 p.GetComponent<CrustaceComportement>() == null &&
                                 eau.GetWaterLevel(p.transform.position) - p.transform.position.y < 8f)
                     .OrderByDescending(p => eau.GetWaterLevel(p.transform.position) - p.transform.position.y))
        {
            Vector3 c = p.GetComponent<CapsuleCollider>().bounds.center;
            float surface = eau.GetWaterLevel(c);
            if (c.y > surface - 0.5f) continue;
            Vector3 haut = new Vector3(c.x, surface + 4f, c.z); // la flèche part de 2,3 m au-dessus de l'eau
            if (Physics.Raycast(haut, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<Poisson>() == p)
            {
                profondeur = surface - c.y;
                return p;
            }
        }
        return null;
    }

    static void Immobiliser(Poisson p)
    {
        foreach (var b in p.GetComponents<MonoBehaviour>())
            if (b is PoissonComportement || b.GetType().Name == "NageProcedurale") b.enabled = false;
    }

    static void Tirer(Fleche f, Poisson cible, WaterVolume eau, float vitesse)
    {
        Vector3 c = cible.GetComponent<CapsuleCollider>().bounds.center;
        Vector3 depart = new Vector3(c.x, eau.GetWaterLevel(c) + 1.5f, c.z);
        f.gameObject.SetActive(true);
        f.transform.SetParent(null, true);
        f.Placer(depart + Vector3.up * 0.8f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
        f.Tirer(Vector3.down * vitesse);
    }
}
