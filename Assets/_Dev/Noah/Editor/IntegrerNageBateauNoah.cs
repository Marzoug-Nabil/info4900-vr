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
///     45 poissons au plus (conseil de Nabil), zone autour du bateau dont la profondeur suit le fond (ZoneNage),
///     poissons repoussés hors de la coque (PoissonsHorsCoque).
/// </summary>
public static class IntegrerNageBateauNoah
{
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string DossierEspeces = "Assets/_Projet/Prefabs/Poissons/Especes";
    const int MaxPoissons = 45;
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
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        if (gen == null) { Debug.LogError("01_Bateau : pas de GenerateurPoissons (menu 3 de Nabil)."); return; }

        var especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null).OrderBy(e => e.name).ToArray();
        var so = new SerializedObject(gen);
        var liste = so.FindProperty("especes");
        liste.arraySize = especes.Length;
        for (int i = 0; i < especes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
        so.FindProperty("maxPoissons").intValue = MaxPoissons;
        var zone = (ZoneNage)so.FindProperty("zone").objectReferenceValue;
        so.ApplyModifiedPropertiesWithoutUndo();

        Renderer coque = Coque();
        if (zone != null)
        {
            // Zone autour de la coque ; la hauteur est mesurée au début du jeu (profondeur automatique de Nabil).
            var fond = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "FondMarin");
            zone.profondeurAuto = true;
            if (fond != null) zone.fondMarin = fond.transform; // tout le relief (récifs compris), pas seulement le sable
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
    }

    static Renderer Coque()
    {
        var bateau = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "Bateau");
        var corps = bateau != null ? bateau.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "StylShip_Body") : null;
        return corps != null ? corps.GetComponent<Renderer>() : null;
    }
}
