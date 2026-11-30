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
///     ~510 poissons : 70 autour du bateau, 40 devant le point de pêche et 16 zones de 25 sur toute la carte (copies du
///     générateur ; OptimiseurPoissons met en pause ceux qui sont loin), jusqu'à 70 m de profondeur,
///     un nouveau toutes les 2 s,
///     zone autour du bateau dont la profondeur suit le fond (ZoneNage), poissons repoussés hors de la coque (PoissonsHorsCoque).
///     Retire aussi l'appât de test de Nabil (AppatTest), qui attirait les poissons.
/// </summary>
public static class IntegrerNageBateauNoah
{
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string DossierEspeces = "Assets/_Projet/Prefabs/Poissons/Especes";
    const int MaxPoissons = 70;         // autour du bateau
    const int MaxPoissonsPeche = 40;    // en plus, devant le point de pêche (DestinationPeche)
    const int GrilleZones = 4;          // 4 × 4 zones sur toute la carte…
    const int MaxPoissonsParZone = 25;  // … de 25 poissons chacune (400) ; OptimiseurPoissons met en pause ceux qui sont loin
    const float ProfondeurMaxPoissons = 70f; // jusqu'aux fonds moyens (~45 m) ; au-dessus du gouffre, pas plus bas que 70 m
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
        foreach (var vieux in tous.Where(g => g != null && (g.name == NomZonePeche || g.name.StartsWith(PrefixeZoneCarte))).ToArray())
            Object.DestroyImmediate(vieux.gameObject);
        var gen = tous.FirstOrDefault(g => g != null && g.name != NomZonePeche && !g.name.StartsWith(PrefixeZoneCarte));
        if (gen == null) { Debug.LogError("01_Bateau : pas de GenerateurPoissons (menu 3 de Nabil)."); return; }

        var especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null).OrderBy(e => e.name).ToArray();
        var so = new SerializedObject(gen);
        var liste = so.FindProperty("especes");
        liste.arraySize = especes.Length;
        for (int i = 0; i < especes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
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

    const string NomZonePeche = "PechePointDePeche";
    const string PrefixeZoneCarte = "PecheCarte_";

    static Transform FondPourZones()
    {
        var fond = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "FondMarin");
        if (fond == null) return null;
        var sol = fond.transform.Find("Sol");
        return sol != null ? sol : fond.transform;
    }

    // Copie du générateur principal (mêmes espèces et réglages) avec sa propre zone.
    static void Copier(GenerateurPoissons gen, ZoneNage zone, string nom, Vector3 centre, Vector3 taille, int max)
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
        z2.profondeurMax = ProfondeurMaxPoissons;
        z2.resolution = 32;
        z2.fondMarin = FondPourZones();
        copie.transform.position = new Vector3(centre.x, zone.transform.position.y, centre.z);
        foreach (var hors in copie.GetComponents<PoissonsHorsCoque>()) { hors.generateur = g2; EditorUtility.SetDirty(hors); }
        EditorUtility.SetDirty(g2);
        EditorUtility.SetDirty(z2);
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
        }
        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        if (eau == null) return;
        Bounds b = eau.GetComponent<Collider>().bounds;
        float lx = b.size.x / GrilleZones, lz = b.size.z / GrilleZones;
        for (int i = 0; i < GrilleZones; i++)
            for (int j = 0; j < GrilleZones; j++)
            {
                var c = new Vector3(b.min.x + lx * (i + 0.5f), 0f, b.min.z + lz * (j + 0.5f));
                Copier(gen, zone, $"{PrefixeZoneCarte}{i}_{j}", c, new Vector3(lx - 2f, 0f, lz - 2f), MaxPoissonsParZone);
            }
        int total = MaxPoissons + (point != null ? MaxPoissonsPeche : 0) + GrilleZones * GrilleZones * MaxPoissonsParZone;
        Debug.Log($"01_Bateau : {total} poissons au plus ({MaxPoissons} bateau, {MaxPoissonsPeche} point de pêche, {GrilleZones * GrilleZones} zones × {MaxPoissonsParZone}).");
    }

    static Renderer Coque()
    {
        var bateau = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "Bateau");
        var corps = bateau != null ? bateau.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "StylShip_Body") : null;
        return corps != null ? corps.GetComponent<Renderer>() : null;
    }
}
