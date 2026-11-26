using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

internal static class EmbellirEnvironnementAaron
{
    private const string SceneTest = "Assets/_Dev/Aaron/Aaron_Test.unity";
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;
    private const string NomRelief = "ReliefFondMarin.asset";

    [MenuItem("Outils/Aaron/Recalculer la pente du fond marin")]
    public static void RecalculerPente()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test en mode édition.");

        GameObject fond = scene.GetRootGameObjects().Single(objet => objet.name == "FondMarin");
        Mesh relief = AssetDatabase.LoadAssetAtPath<Mesh>(Dossier + NomRelief);
        if (relief == null || fond.GetComponent<MeshFilter>().sharedMesh != relief)
            throw new InvalidOperationException("Le fond marin d’Aaron_Test doit utiliser ReliefFondMarin.");

        Mesh nouveau = CreerRelief();
        nouveau.name = relief.name;
        Undo.RegisterCompleteObjectUndo(relief, "Recalculer la pente du fond marin");
        EditorUtility.CopySerialized(nouveau, relief);
        UnityEngine.Object.DestroyImmediate(nouveau);
        EditorUtility.SetDirty(relief);
        AssetDatabase.SaveAssetIfDirty(relief);
    }

    [MenuItem("Outils/Aaron/Embellir l’environnement marin de test")]
    public static void Embellir()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test en mode édition.");

        Embellir(scene);
    }

    internal static void Embellir(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        GameObject fond = racines.Single(objet => objet.name == "FondMarin");
        Light soleil = racines.Single(objet => objet.name == "Directional Light").GetComponent<Light>();
        Camera camera = racines.SelectMany(objet => objet.GetComponentsInChildren<Camera>()).Single(objet => objet.CompareTag("MainCamera"));
        PreparerFond(fond);
        Renderer eau = racines.Single(objet => objet.name == "EauJour").GetComponent<Renderer>();
        Material eauMaritime = ChargerOuCreer("EauMaritimeTest.mat", () =>
        {
            var materiau = new Material(eau.sharedMaterial);
            materiau.SetColor("_DeepColor", new Color(0.035f, 0.27f, 0.37f, 0.92f));
            materiau.SetFloat("_DepthDistance", 6.5f);
            return materiau;
        });
        Undo.RecordObject(eau, "Appliquer la teinte locale de l’eau");
        eau.sharedMaterial = eauMaritime;
        PrefabUtility.RecordPrefabInstancePropertyModifications(eau);

        CreerHorizonCotierAaron.Configurer(scene, soleil);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.64f, 0.74f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.43f, 0.49f);
        RenderSettings.ambientGroundColor = new Color(0.23f, 0.28f, 0.32f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.65f, 0.80f, 0.84f);
        RenderSettings.fogStartDistance = 150f;
        RenderSettings.fogEndDistance = 900f;

        // Les textures sont demandées seulement par la caméra de cette scène.
        UniversalAdditionalCameraData rendu = camera.GetUniversalAdditionalCameraData();
        Undo.RecordObject(rendu, "Activer les textures nécessaires à l’eau");
        rendu.requiresDepthOption = CameraOverrideOption.On;
        rendu.requiresColorOption = CameraOverrideOption.On;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rendu);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void PreparerFond(GameObject fond)
    {
        Mesh maillage = ChargerOuCreer(NomRelief, CreerRelief);
        Texture2D texture = ChargerOuCreer("RidesSable.asset", CreerRidesSable);
        MeshFilter filtre = fond.GetComponent<MeshFilter>();
        Material sable = fond.GetComponent<MeshRenderer>().sharedMaterial;

        Undo.RecordObjects(new UnityEngine.Object[] { filtre, fond.transform, sable }, "Ajouter le relief et les rides du sable");
        filtre.sharedMesh = maillage;
        fond.transform.localScale = Vector3.one;
        sable.mainTexture = texture;
        sable.mainTextureScale = Vector2.one;
        EditorUtility.SetDirty(sable);
        AssetDatabase.SaveAssetIfDirty(sable);
    }

    private static Mesh CreerRelief()
    {
        const int segments = 102;
        int ligne = segments + 1;
        var sommets = new Vector3[ligne * ligne];
        var uv = new Vector2[sommets.Length];
        var triangles = new int[segments * segments * 6];
        int index = 0;

        for (int z = 0; z <= segments; z++)
        for (int x = 0; x <= segments; x++)
        {
            float px = CoordonneeFond(x, segments);
            float pz = CoordonneeFond(z, segments);
            float relief = (Mathf.PerlinNoise(px * 0.095f + 13f, pz * 0.095f + 24f) - 0.5f) * 1.4f;
            relief += 0.18f * Mathf.Sin(px * 0.59f + pz * 0.21f);
            float distance = new Vector2(px, pz).magnitude;
            float pente = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 115f, distance));
            int a = z * ligne + x;
            sommets[a] = new Vector3(px, Mathf.Lerp(relief, -12f, pente), pz);
            uv[a] = new Vector2(px, pz) / 10f;
            if (x == segments || z == segments)
                continue;
            triangles[index++] = a;
            triangles[index++] = a + ligne;
            triangles[index++] = a + 1;
            triangles[index++] = a + 1;
            triangles[index++] = a + ligne;
            triangles[index++] = a + ligne + 1;
        }

        var mesh = new Mesh { vertices = sommets, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static float CoordonneeFond(int index, int segments)
    {
        // Une bordure plate prolonge le fond profond au-delà du plan lointain de la caméra (1 000 m).
        if (index == 0)
            return -1200f;
        if (index == segments)
            return 1200f;

        return 2.4f * (index - segments / 2);
    }

    private static Texture2D CreerRidesSable()
    {
        const int taille = 256;
        var texture = new Texture2D(taille, taille, TextureFormat.RGB24, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear
        };
        var pixels = new Color32[taille * taille];
        var hasard = new System.Random(187);
        for (int y = 0; y < taille; y++)
        for (int x = 0; x < taille; x++)
        {
            float u = x * 2f * Mathf.PI / taille;
            float v = y * 2f * Mathf.PI / taille;
            float rides = Mathf.Sin(7f * v + 2f * u + 0.85f * Mathf.Sin(u + v) + 0.3f * Mathf.Sin(3f * u - v));
            float variation = 0.04f * Mathf.Sin(2f * u - v) + (float)hasard.NextDouble() * 0.05f;
            float valeur = 0.83f + 0.055f * rides + variation;
            pixels[y * taille + x] = new Color(valeur, valeur, valeur, 1f);
        }

        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return texture;
    }

    private static T ChargerOuCreer<T>(string nom, Func<T> creer) where T : UnityEngine.Object
    {
        string chemin = Dossier + nom;
        T asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
        if (asset != null)
            return asset;

        asset = creer();
        asset.name = System.IO.Path.GetFileNameWithoutExtension(nom);
        AssetDatabase.CreateAsset(asset, chemin);
        return asset;
    }
}
