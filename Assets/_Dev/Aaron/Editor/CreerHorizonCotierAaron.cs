using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class CreerHorizonCotierAaron
{
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;

    internal static void Configurer(Scene scene, Light soleil)
    {
        Texture2D nuages = ChargerTexture("NuagesCotiers", 512, 128, PixelNuage, true);
        Shader shader = Shader.Find("Aaron/CielCotier");
        if (shader == null)
            throw new InvalidOperationException("Le shader Aaron/CielCotier est introuvable.");

        const string cheminCiel = Dossier + "CielMaritime.mat";
        Material ciel = AssetDatabase.LoadAssetAtPath<Material>(cheminCiel);
        if (ciel == null)
        {
            ciel = new Material(shader);
            AssetDatabase.CreateAsset(ciel, cheminCiel);
        }
        Undo.RecordObject(ciel, "Appliquer le ciel côtier");
        ciel.shader = shader;
        ciel.SetTexture("_Nuages", nuages);

        Undo.RecordObjects(new UnityEngine.Object[] { soleil, soleil.transform }, "Orienter le soleil");
        soleil.transform.rotation = Quaternion.Euler(26f, 72f, 0f);
        soleil.color = new Color(1f, 0.95f, 0.86f);
        soleil.intensity = 1.25f;
        Vector3 direction = -soleil.transform.forward;
        ciel.SetVector("_Soleil", new Vector4(direction.x, direction.y, direction.z, 0f));
        EditorUtility.SetDirty(ciel);
        AssetDatabase.SaveAssetIfDirty(ciel);
        RenderSettings.skybox = ciel;
        RenderSettings.sun = soleil;

        bool ilesExistantes = false;
        foreach (GameObject racine in scene.GetRootGameObjects())
        {
            if (racine.name == "CielEtHorizon" && racine.activeSelf)
            {
                Undo.RecordObject(racine, "Désactiver le décor précédent");
                racine.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(racine);
            }
            if (racine.name == "IlesCotieres")
                ilesExistantes = true;
        }
        if (ilesExistantes)
            return;

        Material roche = CreerMateriauIle();
        var iles = new GameObject("IlesCotieres");
        Undo.RegisterCreatedObjectUndo(iles, "Ajouter les îles côtières");
        AjouterIle(iles.transform, roche, "IleDesCretes", new Vector3(-311f, 0f, 90f), new Vector2(162f, 97f), 29f, 31f, 7);
        AjouterIle(iles.transform, roche, "IleDesFalaises", new Vector3(-342f, 0f, -201f), new Vector2(119f, 82f), 37f, -19f, 19);
        AjouterIle(iles.transform, roche, "IleDuLarge", new Vector3(355f, 0f, 172f), new Vector2(204f, 110f), 42f, 24f, 43);
    }

    private static Color PixelNuage(float u, float v)
    {
        // Les bancs occupent quelques secteurs de l’horizon, avec des éclaircies entre eux.
        float a = Banc(u, v, 0.285f, 0.30f, 0.073f, 0.22f);
        float b = Banc(u, v, 0.12f, 0.38f, 0.065f, 0.25f);
        float c = Banc(u, v, 0.59f, 0.28f, 0.088f, 0.20f);
        float d = Banc(u, v, 0.76f, 0.43f, 0.10f, 0.26f);
        float forme = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
        float turbulence = (Mathf.PerlinNoise(u * 77f, v * 22f) - 0.5f) * 0.44f;
        turbulence += (Mathf.PerlinNoise(u * 210f + 11f, v * 63f) - 0.5f) * 0.16f;
        float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.42f, forme + turbulence * Mathf.Clamp01(forme * 4f)));
        float ombre = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(forme)) + turbulence * 0.55f;
        return new Color(ombre, ombre, ombre, alpha * 0.95f);
    }

    private static float Banc(float u, float v, float x, float y, float largeur, float hauteur)
    {
        float dx = (u - x) / largeur;
        float dy = (v - y) / hauteur;
        float masse = Bouffee(dx + 0.48f, (dy + 0.08f) * 1.7f);
        masse = Mathf.Max(masse, Bouffee(dx * 1.45f, (dy - 0.23f) * 1.45f));
        masse = Mathf.Max(masse, Bouffee((dx - 0.52f) * 0.88f, (dy + 0.18f) * 2.15f));
        return masse;
    }

    private static float Bouffee(float x, float y) => Mathf.Clamp01(1f - x * x - y * y);

    private static Material CreerMateriauIle()
    {
        const string chemin = Dossier + "RocheCotiere.mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (materiau != null)
            return materiau;

        Texture2D albedo = ChargerTexture("RocheCotiere", 128, 64, (u, v) =>
        {
            float grain = Mathf.PerlinNoise(u * 11f, v * 16f) - 0.5f;
            Color sable = new Color(0.60f, 0.55f, 0.43f);
            Color roche = new Color(0.31f, 0.35f, 0.32f);
            Color vegetation = new Color(0.30f, 0.40f, 0.29f);
            Color baseIle = Color.Lerp(sable, roche, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.24f, v + grain * 0.12f)));
            baseIle = Color.Lerp(baseIle, vegetation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.78f, v + grain * 0.35f)));
            return baseIle * (1f + 0.26f * grain);
        }, false);
        materiau = new Material(Shader.Find("Universal Render Pipeline/Lit")) { mainTexture = albedo };
        materiau.SetFloat("_Smoothness", 0.08f);
        AssetDatabase.CreateAsset(materiau, chemin);
        return materiau;
    }

    private static void AjouterIle(Transform parent, Material materiau, string nom, Vector3 position, Vector2 taille, float hauteur, float cap, int graine)
    {
        string chemin = Dossier + nom + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (mesh == null)
        {
            mesh = CreerIle(taille, hauteur, graine);
            mesh.name = nom;
            AssetDatabase.CreateAsset(mesh, chemin);
        }

        var ile = new GameObject(nom);
        ile.transform.SetParent(parent, false);
        ile.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, cap, 0f));
        ile.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer rendu = ile.AddComponent<MeshRenderer>();
        rendu.sharedMaterial = materiau;
        rendu.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Mesh CreerIle(Vector2 taille, float hauteur, int graine)
    {
        const int segments = 32;
        int ligne = segments + 1;
        var sommets = new Vector3[ligne * ligne];
        var indices = new int[segments * segments * 6];
        int indice = 0;

        for (int z = 0; z <= segments; z++)
        for (int x = 0; x <= segments; x++)
        {
            float u = 2f * x / segments - 1f;
            float v = 2f * z / segments - 1f;
            float cap = Mathf.Atan2(v, u);
            float cote = 0.84f + 0.08f * Mathf.Sin(cap * 5f + graine) + 0.06f * Mathf.Sin(cap * 9f - graine);
            float rayon = Mathf.Sqrt(u * u + v * v) / cote;
            float forme = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.12f, 0.38f, rayon));
            float relief = Mathf.PerlinNoise(graine + u * 2.7f, graine * 0.5f + v * 2.9f);
            relief = 0.36f + 0.7f * relief + 0.20f * Mathf.Sin(u * 8f + v * 5f + graine);
            float y = hauteur * forme * relief - 6f;
            int a = z * ligne + x;
            sommets[a] = new Vector3(u * taille.x / 2f, y, v * taille.y / 2f);
            if (x == segments || z == segments)
                continue;
            indices[indice++] = a;
            indices[indice++] = a + ligne;
            indices[indice++] = a + 1;
            indices[indice++] = a + 1;
            indices[indice++] = a + ligne;
            indices[indice++] = a + ligne + 1;
        }

        var mesh = new Mesh { vertices = sommets, triangles = indices };
        mesh.RecalculateNormals();
        Vector3[] normales = mesh.normals;
        var uv = new Vector2[sommets.Length];
        for (int i = 0; i < uv.Length; i++)
        {
            Vector3 point = sommets[i];
            float niveau = Mathf.Clamp01(0.12f + point.y / 16f);
            niveau = Mathf.Lerp(niveau, 0.35f, Mathf.InverseLerp(0.91f, 0.56f, normales[i].y) * Mathf.Clamp01(point.y / 3f));
            uv[i] = new Vector2(Mathf.Repeat((point.x + 1.47f * point.z) / 230f + 0.5f, 1f), niveau);
        }
        mesh.uv = uv;
        return mesh;
    }

    private static Texture2D ChargerTexture(string nom, int largeur, int hauteur, Func<float, float, Color> couleur, bool transparente)
    {
        string chemin = Dossier + nom + ".png";
        Texture2D existante = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        if (existante != null)
            return existante;

        var texture = new Texture2D(largeur, hauteur, transparente ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        var pixels = new Color32[largeur * hauteur];
        for (int y = 0; y < hauteur; y++)
        for (int x = 0; x < largeur; x++)
            pixels[y * largeur + x] = couleur((x + 0.5f) / largeur, (y + 0.5f) / hauteur);
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(chemin, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(chemin, ImportAssetOptions.ForceSynchronousImport);
        var import = (TextureImporter)AssetImporter.GetAtPath(chemin);
        import.textureCompression = TextureImporterCompression.Compressed;
        import.wrapMode = TextureWrapMode.Clamp;
        import.alphaIsTransparency = transparente;
        var android = import.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.format = TextureImporterFormat.ASTC_6x6;
        import.SetPlatformTextureSettings(android);
        import.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
    }
}
