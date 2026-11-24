using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menu Outils → Ayoube : crée le ciel (matériau Skybox), le prefab CielEtHorizon (îles lointaines et nuages)
/// dans Prefabs/Decor/, et règle l'éclairage de la scène ouverte (ciel, brume, lumière ambiante).
/// Relancer le menu regénère le prefab : pour le changer, modifier ce script, pas le prefab.
/// </summary>
public static class CreerDecorAyoube
{
    const string DossierMat = "Assets/_Projet/Materials/Decor";
    const string CheminCiel = DossierMat + "/Ciel.mat";
    const string CheminPrefab = "Assets/_Projet/Prefabs/Decor/CielEtHorizon.prefab";

    [MenuItem("Outils/Ayoube/Créer le décor (ciel, horizon, nuages)")]
    static void Creer()
    {
        Directory.CreateDirectory(DossierMat);

        var ciel = Charger<Material>(CheminCiel);
        if (ciel == null)
        {
            ciel = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(ciel, CheminCiel);
        }
        ciel.SetFloat("_SunSize", 0.04f);
        ciel.SetFloat("_AtmosphereThickness", 0.9f);
        ciel.SetColor("_SkyTint", new Color(0.5f, 0.62f, 0.8f));
        ciel.SetColor("_GroundColor", new Color(0.35f, 0.45f, 0.55f));
        ciel.SetFloat("_Exposure", 1.1f);
        EditorUtility.SetDirty(ciel);

        var ile = Materiau("Ile", new Color(0.22f, 0.36f, 0.3f));
        var roche = Materiau("Roche", new Color(0.4f, 0.42f, 0.45f));
        var nuage = Materiau("Nuage", new Color(1f, 1f, 1f));

        var racine = new GameObject("CielEtHorizon");

        // Îles lointaines : sphères aplaties, peu de polygones, loin de l'eau jouable.
        var iles = new GameObject("Iles").transform;
        iles.SetParent(racine.transform, false);
        float[] angles = { 20f, 75f, 140f, 205f, 260f, 320f };
        float[] distances = { 380f, 460f, 420f, 520f, 400f, 480f };
        float[] tailles = { 90f, 140f, 110f, 170f, 100f, 130f };
        for (int i = 0; i < angles.Length; i++)
        {
            var pos = Quaternion.Euler(0f, angles[i], 0f) * Vector3.forward * distances[i];
            Forme(iles, "Ile_" + (i + 1), PrimitiveType.Sphere, pos + Vector3.down * tailles[i] * 0.12f,
                new Vector3(tailles[i], tailles[i] * 0.3f, tailles[i] * 0.8f), i % 3 == 2 ? roche : ile);
        }

        // Nuages : sphères blanches aplaties, sur un parent qui tourne lentement.
        var nuages = new GameObject("Nuages");
        nuages.transform.SetParent(racine.transform, false);
        nuages.AddComponent<NuagesDerivants>();
        var rnd = new System.Random(7);
        for (int i = 0; i < 12; i++)
        {
            float a = (float)(rnd.NextDouble() * 360.0);
            float d = 150f + (float)rnd.NextDouble() * 200f;
            float h = 90f + (float)rnd.NextDouble() * 80f;
            float t = 40f + (float)rnd.NextDouble() * 50f;
            var pos = Quaternion.Euler(0f, a, 0f) * Vector3.forward * d + Vector3.up * h;
            Forme(nuages.transform, "Nuage_" + (i + 1), PrimitiveType.Sphere, pos, new Vector3(t * 1.8f, t * 0.35f, t), nuage);
        }

        PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab);
        Object.DestroyImmediate(racine);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Décor créé : " + CheminPrefab + ". Étape suivante : « Placer le décor dans la scène ouverte ».");
    }

    [MenuItem("Outils/Ayoube/Placer le décor dans la scène ouverte")]
    static void Placer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path.Contains("_Projet/Scenes") &&
            !EditorUtility.DisplayDialog("Vraie scène", "Cette scène appartient à Aaron. Continuer quand même ?", "Oui", "Annuler"))
            return;

        var prefab = Charger<GameObject>(CheminPrefab);
        if (prefab == null) { Creer(); prefab = Charger<GameObject>(CheminPrefab); }

        foreach (var vieux in Object.FindObjectsByType<NuagesDerivants>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (vieux.transform.parent != null) Undo.DestroyObjectImmediate(vieux.transform.parent.gameObject);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(instance, "Placer le décor");

        // Ciel, brume légère et lumière ambiante (douce, bon marché sur Quest).
        RenderSettings.skybox = Charger<Material>(CheminCiel);
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.88f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 600f;
        DynamicGL();

        // La caméra doit voir les îles lointaines.
        var cam = Camera.main;
        if (cam != null && cam.farClipPlane < 800f) { Undo.RecordObject(cam, "Plan lointain"); cam.farClipPlane = 800f; }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = instance;
        Debug.Log("Décor placé. Sauvegarder la scène (Ctrl+S).");
    }

    static void DynamicGL() { DynamicGI.UpdateEnvironment(); }

    static void Forme(Transform parent, string nom, PrimitiveType type, Vector3 pos, Vector3 echelle, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = nom;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = echelle;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.isStatic = true;
    }

    static Material Materiau(string nom, Color couleur)
    {
        string chemin = DossierMat + "/" + nom + ".mat";
        var m = Charger<Material>(chemin);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, chemin);
        }
        m.SetColor("_BaseColor", couleur);
        EditorUtility.SetDirty(m);
        return m;
    }

    static T Charger<T>(string chemin) where T : Object => AssetDatabase.LoadAssetAtPath<T>(chemin);
}
