using System.Linq;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Noah → Installer nage fluide, propulseur et menu pause dans 01_Bateau.
/// Ouvre 01_Bateau (scène d'Aaron, modifiée à la demande de Noah) et y ajoute, sans rien dupliquer
/// si on relance le menu :
///  1. Nage fluide (NageFluide) sur le XR Origin ; NageJoueur et BrasseJoueur (Issa) désactivés sur EauJour.
///  2. Fond marin solide (MeshCollider sur FondMarin + sol invisible), pour se poser au fond.
///  3. Propulseur de poignet (main gauche), regénéré pour avoir la version à jour.
///  4. Menu pause (bouton Menu ☰) avec les options Déplacement (Téléportation par défaut) et Vignette.
///  5. Vignette de confort : maillage TunnelingVignette (sample XRI) sous la caméra, réglée par VignetteConfort.
///  6. Poissons de Nabil (menu à part aussi) : toutes les espèces du dossier Especes (gros poissons de décor compris),
///     ~25 % près du bateau (100 autour de la coque, 140 devant le point de pêche, 14 en surface pour la canne et l'arc,
///     jamais moins de 8), ~75 % étalés sur toute la zone de nage (8 × 8 cases, moins denses près du bateau) et dans les
///     grands fonds (eau de plus de 25 m, jusqu'à 130 m). Les espèces chères (≥ 100 $), la baudroie, le crabe doré et
///     les versions dorées / albinos n'existent que dans les grands fonds (menu Poissons des grands fonds d'abord).
///     un nouveau toutes les 2 s,
///     zone autour du bateau dont la profondeur suit le fond (ZoneNage), poissons repoussés hors de la coque (PoissonsHorsCoque).
///     Retire aussi l'appât de test de Nabil (AppatTest), qui attirait les poissons.
/// </summary>
public static class IntegrerNageBateauNoah
{
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string DossierEspeces = "Assets/_Projet/Prefabs/Poissons/Especes";
    // Répartition visée : ~25 % des poissons à moins de RayonBateau du bateau, ~75 % plus loin, bien étalés.
    const int MaxPoissons = 100;        // autour de la coque
    const int MaxPoissonsPeche = 140;   // en plus, devant le point de pêche (DestinationPeche)
    const int GrilleZones = 8;          // 8 × 8 cases de ~25 m sur toute la zone de nage (poissons étalés partout)…
    const int MaxParCaseProche = 12;    // … dont les cases à moins de RayonBateau du bateau
    const int MaxParCaseLoin = 26;      // … et les autres ; OptimiseurPoissons met en pause ceux qui sont loin
    const float RayonBateau = 60f;
    const float ReductionProfondeur = 0.2f; // près du bateau : 20 % de poissons en moins sous 3 m (performance)
    const float ChanceSolitaireCarte = 0.5f; // plus de poissons seuls dans les cases (moins de gros bancs groupés)

    // Les plus chers (≥ PrixGrandsFonds, baudroie, crabe doré) et les versions dorées / albinos : grands fonds seulement.
    const float PrixGrandsFonds = 100f;
    const float PrixMinGrandsFonds = 20f; // les zones profondes n'ont pas les poissons à moins de 20 $
    const float ChanceDoreFond = 0.03f, ChanceAlbinosFond = 0.05f;
    const float ProfondeurMaxPoissons = 70f; // jusqu'aux fonds moyens (~45 m) ; au-dessus du gouffre, pas plus bas que 70 m

    // Zone de surface au point de pêche : là où le flotteur attire les poissons (5 m autour de lui) et où la flèche
    // va (5-7 m sous l'eau). Petite zone peu profonde, qui se remplit vite : au moins 8 poissons en permanence.
    const int MaxPoissonsSurface = 14;
    const float ProfondeurSurface = 4f;
    const float DelaiSurface = 0.5f;
    const float PoidsMaxSurface = 25f;  // pas les gros poissons qui ne mordent pas à l'hameçon

    // Zones profondes : les fonds (~42 m) et le gouffre (~110 m) étaient presque vides (les zones de la carte
    // s'arrêtent à 70 m et mettent la plupart des poissons près de la surface). Elles s'ajoutent aux autres.
    // Les poissons y apparaissent seulement là où l'eau a plus de EauMinimaleProfond, et chaque zone reçoit
    // une part de PoissonsProfonds selon la surface d'eau profonde qu'elle couvre.
    const int GrilleProfonde = 6;
    const int PoissonsProfonds = 900;
    const int MinPoissonsProfond = 8;
    const float EauMinimaleProfond = 25f;
    const float ProfondeurMaxProfond = 130f;
    const float EtalementProfond = 0.3f; // < 1 : les poissons descendent (0,15 de la hauteur d'eau → 57 %)
    const float DelaiReapparition = 2f; // secondes entre deux apparitions (3 s chez Nabil)
    const float MargeZone = 12f; // largeur de la bande de nage autour de la coque (m)
    const string PrefabVignette = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";

    [MenuItem("Outils/Noah/Installer nage fluide, propulseur et menu pause dans 01_Bateau")]
    public static void Installer()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);
        var rig = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        if (rig == null || eau == null) { Debug.LogError("01_Bateau : XR Origin ou eau (WaterVolume) introuvable."); return; }

        InstallerNage(rig, eau);
        InstallerFond(eau);
        InstallerPropulseur(rig);
        InstallerMenu(rig);
        InstallerVignette(rig);
        InstallerPoissons(eau);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("01_Bateau : nage fluide, propulseur, menu pause, vignette et poissons de Nabil installés.");
    }

    [MenuItem("Outils/Noah/Intégrer les poissons de Nabil dans 01_Bateau")]
    public static void IntegrerPoissons()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);
        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        if (eau == null) { Debug.LogError("01_Bateau : eau (WaterVolume) introuvable."); return; }
        InstallerFond(eau); // la zone de Nabil mesure le fond sur ses colliders
        InstallerPoissons(eau);
        // L'appât de test de Nabil (une balle dans l'eau) attire les poissons : il ne sert plus.
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t != null && t.name == "AppatTest").ToArray())
        {
            Debug.Log($"01_Bateau : {t.name} retiré.");
            Object.DestroyImmediate(t.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void Activer(Behaviour composant, bool actif)
    {
        composant.enabled = actif;
        PrefabUtility.RecordPrefabInstancePropertyModifications(composant);
    }

    // ---------- 1. Nage fluide ----------
    static void InstallerNage(XROrigin rig, WaterVolume eau)
    {
        var fluide = rig.GetComponent<NageFluide>();
        if (fluide == null) fluide = rig.gameObject.AddComponent<NageFluide>();
        fluide.eau = eau;
        var nage = eau.GetComponent<NageJoueur>();
        if (nage != null) Activer(nage, false);
        var brasse = eau.GetComponent<BrasseJoueur>();
        if (brasse != null) Activer(brasse, false);
    }

    // ---------- 2. Fond solide (le FondMarin d'Aaron n'a pas de collider) ----------
    static void InstallerFond(WaterVolume eau)
    {
        var fond = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "FondMarin");
        float bas = float.PositiveInfinity;
        if (fond != null)
            foreach (var filtre in fond.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtre.sharedMesh == null) continue;
                var collider = filtre.GetComponent<MeshCollider>();
                if (collider == null) collider = filtre.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filtre.sharedMesh;
                var rendu = filtre.GetComponent<Renderer>();
                if (rendu != null) bas = Mathf.Min(bas, rendu.bounds.min.y);
            }
        else Debug.LogWarning("01_Bateau : pas de FondMarin, seul le sol invisible arrête le joueur.");

        var zone = eau.GetComponent<Collider>().bounds;
        if (float.IsInfinity(bas)) bas = zone.center.y - 8f;
        var sol = GameObject.Find("SolInvisibleFond");
        if (sol == null) sol = new GameObject("SolInvisibleFond");
        var boite = sol.GetComponent<BoxCollider>();
        if (boite == null) boite = sol.AddComponent<BoxCollider>();
        sol.transform.position = new Vector3(zone.center.x, bas - 0.25f, zone.center.z);
        boite.size = new Vector3(zone.size.x + 20f, 0.5f, zone.size.z + 20f);
    }

    // ---------- 3. Propulseur de poignet ----------
    static void InstallerPropulseur(XROrigin rig)
    {
        foreach (var ancien in rig.GetComponentsInChildren<PropulseurPoignet>(true))
            Object.DestroyImmediate(ancien.gameObject); // remplacé par la version à jour
        var prefab = CreerObjetsNoah.CreerPropulseur();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
        instance.transform.SetParent(rig.transform, false);
    }

    // ---------- 4. Menu pause ----------
    static void InstallerMenu(XROrigin rig)
    {
        if (rig.GetComponent<ChoixDeplacement>() == null)
        {
            var choix = rig.gameObject.AddComponent<ChoixDeplacement>();
            choix.mode = ChoixDeplacement.Mode.Teleportation; // la scène d'Aaron est pensée pour la téléportation
        }
        if (Object.FindAnyObjectByType<MenuPause>(FindObjectsInactive.Include) == null)
            new GameObject("MenuPause").AddComponent<MenuPause>();
    }

    // ---------- 5. Vignette de confort ----------
    static void InstallerVignette(XROrigin rig)
    {
        var option = rig.GetComponent<VignetteConfort>();
        if (option == null) option = rig.gameObject.AddComponent<VignetteConfort>();

        Transform cam = rig.Camera.transform;
        Transform existant = cam.Find("TunnelingVignette");
        if (existant == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabVignette);
            if (prefab == null) { Debug.LogError($"Vignette introuvable : {PrefabVignette}"); return; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
            // Copie simple : on garde le maillage et le matériau, VignetteConfort remplace le contrôleur du sample.
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var script in instance.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(script);
            instance.transform.SetParent(cam, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            existant = instance.transform;
        }
        option.rendu = existant.GetComponentInChildren<Renderer>(true);
        if (option.rendu != null) option.rendu.enabled = false; // allumée seulement en mouvement
        EditorUtility.SetDirty(option);
    }

    // ---------- 6. Poissons de Nabil ----------
    static void InstallerPoissons(WaterVolume eau)
    {
        // Générateur principal (celui de Nabil) ; une copie est faite plus bas pour le point de pêche.
        var tous = Object.FindObjectsByType<GenerateurPoissons>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var vieux in tous.Where(g => g != null && EstCopie(g.name)).ToArray())
            Object.DestroyImmediate(vieux.gameObject);
        var gen = tous.FirstOrDefault(g => g != null && !EstCopie(g.name));
        if (gen == null) { Debug.LogError("01_Bateau : pas de GenerateurPoissons (menu 3 de Nabil)."); return; }

        var especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null).OrderBy(e => e.name).ToArray();
        toutesEspeces = especes;
        especes = especes.Where(e => !GrandsFondsSeulement(e)).ToArray();
        var so = new SerializedObject(gen);
        var liste = so.FindProperty("especes");
        liste.arraySize = especes.Length;
        for (int i = 0; i < especes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
        // Près de la surface : pas de versions dorées ni albinos (elles valent ×10 et ×5 : grands fonds seulement).
        so.FindProperty("chanceDore").floatValue = 0f;
        so.FindProperty("chanceAlbinos").floatValue = 0f;
        so.FindProperty("maxPoissons").intValue = MaxPoissons;
        so.FindProperty("delaiReapparition").floatValue = DelaiReapparition;
        var zone = (ZoneNage)so.FindProperty("zone").objectReferenceValue;
        so.ApplyModifiedPropertiesWithoutUndo();

        Renderer coque = Coque();
        if (zone != null)
        {
            // Zone autour de la coque ; la hauteur est mesurée au début du jeu (profondeur automatique de Nabil).
            zone.profondeurAuto = true;
            zone.profondeurMax = ProfondeurMaxPoissons;
            zone.resolution = 32;
            zone.fondMarin = FondPourZones(); // le relief seul : mesure rapide au démarrage (des centaines de rayons par zone)
            if (coque != null)
            {
                Bounds c = coque.bounds;
                float surface = zone.SurfaceY;
                zone.transform.position = new Vector3(c.center.x, surface - zone.taille.y * 0.5f, c.center.z);
                zone.taille = new Vector3(c.size.x + 2f * MargeZone, zone.taille.y, c.size.z + 2f * MargeZone);
            }
            EditorUtility.SetDirty(zone);
            EditorUtility.SetDirty(zone.transform);
        }

        // Les poissons de Nabil n'évitent pas la coque quand la zone entoure le bateau.
        if (coque != null)
        {
            var hors = gen.GetComponent<PoissonsHorsCoque>();
            if (hors == null) hors = gen.gameObject.AddComponent<PoissonsHorsCoque>();
            hors.generateur = gen;
            hors.coque = coque;
            hors.marge = 1f;
            EditorUtility.SetDirty(hors);
        }
        else Debug.LogWarning("01_Bateau : coque (StylShip_Body) introuvable, zone et PoissonsHorsCoque non réglés.");
        EditorUtility.SetDirty(gen);
        Debug.Log($"01_Bateau : {especes.Length} espèces, {MaxPoissons} poissons au plus, zone {(zone != null ? zone.taille.ToString() : "absente")}.");
        InstallerZonePeche(gen, zone);
    }

    static EspecePoisson[] toutesEspeces = new EspecePoisson[0];

    /// Espèces réservées aux grands fonds : les plus chères, la baudroie (poisson-lanterne) et le crabe doré.
    static bool GrandsFondsSeulement(EspecePoisson e) =>
        e.prixParPoisson >= PrixGrandsFonds || e.name == "Espece_Baudroie" || e.name == "Espece_CrabeDore";

    static void RemplacerEspeces(GenerateurPoissons g, EspecePoisson[] especes)
    {
        var so = new SerializedObject(g);
        var liste = so.FindProperty("especes");
        liste.arraySize = especes.Length;
        for (int i = 0; i < especes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Regler(GenerateurPoissons g, string propriete, float valeur)
    {
        var so = new SerializedObject(g);
        so.FindProperty(propriete).floatValue = valeur;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    const string NomZonePeche = "PechePointDePeche";
    const string NomZoneSurface = "PecheSurface";
    const string PrefixeZoneCarte = "PecheCarte_";
    const string PrefixeZoneProfonde = "PecheProfond_";

    static bool EstCopie(string nom) =>
        nom == NomZonePeche || nom == NomZoneSurface || nom.StartsWith(PrefixeZoneCarte) || nom.StartsWith(PrefixeZoneProfonde);

    static Transform FondPourZones()
    {
        var fond = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "FondMarin");
        if (fond == null) return null;
        var sol = fond.transform.Find("Sol");
        return sol != null ? sol : fond.transform;
    }

    // Copie du générateur principal (mêmes espèces et réglages) avec sa propre zone.
    static GenerateurPoissons Copier(GenerateurPoissons gen, ZoneNage zone, string nom, Vector3 centre, Vector3 taille, int max,
                                     float profondeurMax = ProfondeurMaxPoissons, float etalement = -1f)
    {
        var copie = Object.Instantiate(gen.gameObject, gen.transform.parent);
        copie.name = nom;
        var g2 = copie.GetComponent<GenerateurPoissons>();
        var z2 = copie.GetComponent<ZoneNage>();
        var so = new SerializedObject(g2);
        so.FindProperty("maxPoissons").intValue = max;
        so.FindProperty("zone").objectReferenceValue = z2;
        so.ApplyModifiedPropertiesWithoutUndo();
        z2.taille = new Vector3(taille.x, zone.taille.y, taille.z);
        z2.profondeurMax = profondeurMax;
        if (etalement > 0f) z2.etalement = etalement;
        z2.resolution = 32;
        z2.fondMarin = FondPourZones();
        copie.transform.position = new Vector3(centre.x, zone.transform.position.y, centre.z);
        foreach (var hors in copie.GetComponents<PoissonsHorsCoque>()) { hors.generateur = g2; EditorUtility.SetDirty(hors); }
        EditorUtility.SetDirty(g2);
        EditorUtility.SetDirty(z2);
        return g2;
    }

    // Plus de poissons devant le point de pêche (là où le joueur lance sa ligne), et une grille de zones sur toute la carte
    // (chaque zone mesure son propre fond : les poissons et crabes suivent les différents niveaux du fond).
    static void InstallerZonePeche(GenerateurPoissons gen, ZoneNage zone)
    {
        if (zone == null || zone.gameObject != gen.gameObject)
        {
            Debug.LogWarning("01_Bateau : la zone du générateur n'est pas sur le même objet : pas de zones en plus.");
            return;
        }
        var point = GameObject.Find("DestinationPeche");
        if (point != null)
        {
            Vector3 devant = point.transform.position + Vector3.ProjectOnPlane(point.transform.forward, Vector3.up).normalized * 14f;
            Copier(gen, zone, NomZonePeche, devant, new Vector3(22f, 0f, 26f), MaxPoissonsPeche);
            InstallerZoneSurface(gen, zone, point.transform);
        }
        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        if (eau == null) return;
        Bounds b = eau.GetComponent<Collider>().bounds;
        Renderer coque = Coque();
        Vector3 centreBateau = coque != null ? coque.bounds.center : b.center;
        float lx = b.size.x / GrilleZones, lz = b.size.z / GrilleZones;
        int carte = 0;
        for (int i = 0; i < GrilleZones; i++)
            for (int j = 0; j < GrilleZones; j++)
            {
                var c = new Vector3(b.min.x + lx * (i + 0.5f), 0f, b.min.z + lz * (j + 0.5f));
                float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(centreBateau.x, centreBateau.z));
                int max = d < RayonBateau ? MaxParCaseProche : MaxParCaseLoin;
                var g = Copier(gen, zone, $"{PrefixeZoneCarte}{i}_{j}", c, new Vector3(lx - 1f, 0f, lz - 1f), max);
                Regler(g, "chanceSolitaire", ChanceSolitaireCarte);
                carte += max;
            }
        int profonds = InstallerZonesProfondes(gen, zone, b, zone.SurfaceY);
        ReduirePresDuBateau();
        int total = MaxPoissons + (point != null ? MaxPoissonsPeche + MaxPoissonsSurface : 0) + carte + profonds;
        Debug.Log($"01_Bateau : {total} poissons au plus ({MaxPoissons} bateau, {MaxPoissonsPeche} point de pêche, " +
                  $"{MaxPoissonsSurface} en surface au point de pêche, {carte} dans les {GrilleZones * GrilleZones} cases de la carte, " +
                  $"{profonds} dans les zones profondes).");
    }

    // Zones à moins de RayonBateau du bateau : moins de poissons en profondeur, autant à la surface.
    public static void ReduirePresDuBateau()
    {
        Vector3 centre = Coque().bounds.center;
        int n = 0;
        foreach (var g in Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None))
        {
            Vector3 p = g.transform.position;
            bool proche = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(centre.x, centre.z)) < RayonBateau;
            Regler(g, "reductionEnProfondeur", proche ? ReductionProfondeur : 0f);
            if (proche) n++;
        }
        Debug.Log($"01_Bateau : {ReductionProfondeur:P0} de poissons en moins en profondeur dans {n} zones près du bateau.");
    }

    // Grille plus fine sur les grands fonds : on mesure la part d'eau profonde de chaque case (rayons vers le fond),
    // on ignore les cases sans eau profonde et on partage PoissonsProfonds selon cette part.
    static int InstallerZonesProfondes(GenerateurPoissons gen, ZoneNage zone, Bounds b, float surface)
    {
        Transform fond = FondPourZones();
        var colliders = fond != null ? fond.GetComponentsInChildren<Collider>() : new Collider[0];
        Physics.SyncTransforms();
        const int Mesures = 10;
        float px = b.size.x / GrilleProfonde, pz = b.size.z / GrilleProfonde;
        var parts = new float[GrilleProfonde, GrilleProfonde];
        float somme = 0f;
        for (int i = 0; i < GrilleProfonde; i++)
            for (int j = 0; j < GrilleProfonde; j++)
            {
                int profondes = 0;
                for (int u = 0; u < Mesures; u++)
                    for (int v = 0; v < Mesures; v++)
                    {
                        var depart = new Vector3(b.min.x + px * (i + (u + 0.5f) / Mesures), surface + 1f, b.min.z + pz * (j + (v + 0.5f) / Mesures));
                        float sol = float.NegativeInfinity;
                        foreach (var c in colliders)
                            if (c.Raycast(new Ray(depart, Vector3.down), out RaycastHit hit, 400f)) sol = Mathf.Max(sol, hit.point.y);
                        if (float.IsNegativeInfinity(sol) || surface - sol >= EauMinimaleProfond) profondes++; // pas de fond = très profond
                    }
                parts[i, j] = profondes / (float)(Mesures * Mesures);
                if (parts[i, j] >= 0.05f) somme += parts[i, j];
            }

        int total = 0;
        for (int i = 0; i < GrilleProfonde; i++)
            for (int j = 0; j < GrilleProfonde; j++)
            {
                if (parts[i, j] < 0.05f || somme <= 0f) continue;
                int max = Mathf.Max(MinPoissonsProfond, Mathf.RoundToInt(PoissonsProfonds * parts[i, j] / somme));
                var c = new Vector3(b.min.x + px * (i + 0.5f), 0f, b.min.z + pz * (j + 0.5f));
                var g = Copier(gen, zone, $"{PrefixeZoneProfonde}{i}_{j}", c, new Vector3(px - 1f, 0f, pz - 1f), max,
                               ProfondeurMaxProfond, EtalementProfond);
                g.Zone.eauMinimale = EauMinimaleProfond;
                // Les poissons qui valent le plus : espèces chères, baudroie, crabe doré, versions dorées et albinos.
                RemplacerEspeces(g, toutesEspeces.Where(e => e.prixParPoisson >= PrixMinGrandsFonds || GrandsFondsSeulement(e)).ToArray());
                Regler(g, "chanceDore", ChanceDoreFond);
                Regler(g, "chanceAlbinos", ChanceAlbinosFond);
                EditorUtility.SetDirty(g.Zone);
                total += max;
            }
        Debug.Log($"01_Bateau : zones profondes ({GrilleProfonde}×{GrilleProfonde}, eau > {EauMinimaleProfond} m) : " +
                  $"{total} poissons, part d'eau profonde par case : " +
                  string.Join(" ", Enumerable.Range(0, GrilleProfonde * GrilleProfonde).Select(k => parts[k / GrilleProfonde, k % GrilleProfonde].ToString("0.00"))));
        return total;
    }

    // Zone de surface devant le point de pêche : seulement des poissons qui mordent à l'hameçon (pas de crabes au fond,
    // pas de gros poissons de décor), tous à moins de ProfondeurSurface sous l'eau, remplacés en 0,5 s quand on en prend un.
    static void InstallerZoneSurface(GenerateurPoissons gen, ZoneNage zone, Transform point)
    {
        Vector3 avant = Vector3.ProjectOnPlane(point.forward, Vector3.up).normalized;
        Vector3 centre = point.position + avant * 10f;
        var g = Copier(gen, zone, NomZoneSurface, centre, new Vector3(16f, 0f, 18f), MaxPoissonsSurface, ProfondeurSurface);
        var so = new SerializedObject(g);
        var liste = so.FindProperty("especes");
        var mordeurs = Enumerable.Range(0, liste.arraySize)
            .Select(i => liste.GetArrayElementAtIndex(i).objectReferenceValue as EspecePoisson)
            .Where(e => e != null && e.attrapable && e.appetit > 0f && e.poidsMax <= PoidsMaxSurface &&
                        e.prefab.GetComponent<CrustaceComportement>() == null)
            .ToArray();
        liste.arraySize = mordeurs.Length;
        for (int i = 0; i < mordeurs.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = mordeurs[i];
        so.FindProperty("delaiReapparition").floatValue = DelaiSurface;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(g);
        Debug.Log($"01_Bateau : zone de surface ({MaxPoissonsSurface} poissons à moins de {ProfondeurSurface} m) : " +
                  $"{mordeurs.Length} espèces ({string.Join(", ", mordeurs.Select(e => e.name.Replace("Espece_", "")))}).");
    }

    static Renderer Coque()
    {
        var bateau = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "Bateau");
        var corps = bateau != null ? bateau.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "StylShip_Body") : null;
        return corps != null ? corps.GetComponent<Renderer>() : null;
    }
}
