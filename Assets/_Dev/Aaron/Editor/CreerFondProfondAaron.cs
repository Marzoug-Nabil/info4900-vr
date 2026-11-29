using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class CreerFondProfondAaron
{
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;
    private static readonly Vector2[] Recifs =
    {
        new Vector2(-17f, -12f), new Vector2(-20f, 15f),
        new Vector2(19f, -9f), new Vector2(26f, 17f)
    };

    internal static void Appliquer(GameObject fond, GameObject iles, float surface)
    {
        var filtre = fond.GetComponent<MeshFilter>();
        var rendu = fond.GetComponent<MeshRenderer>();
        Undo.RecordObjects(new UnityEngine.Object[] { fond.transform, filtre, rendu }, "Approfondir le fond marin");
        Vector3 centre = fond.transform.position;
        centre.y = surface - 30f;
        fond.transform.position = centre;

        var montagnes = iles.GetComponentsInChildren<MeshFilter>().Select(m =>
        {
            Bounds b = m.sharedMesh.bounds;
            Vector3 p = m.transform.TransformPoint(b.center) - centre;
            return new Vector4(p.x, p.z, b.size.x * 0.55f, b.size.z * 0.65f);
        }).ToArray();
        float Hauteur(float x, float z) => CalculerHauteur(x, z, montagnes);

        filtre.sharedMesh = Sauver("ReliefFondProfond", Terrain(Hauteur));
        Material sable = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "SableFondMarin.mat");
        Material roche = Materiau("BasalteMarin", new Color(0.35f, 0.39f, 0.34f), TextureRoche());
        rendu.sharedMaterials = new[] { sable, roche };
        PrefabUtility.RecordPrefabInstancePropertyModifications(fond.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(filtre);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rendu);

        Decorer(fond.transform, Hauteur, roche);
    }

    private static float CalculerHauteur(float x, float z, Vector4[] montagnes)
    {
        float distance = new Vector2(x, z).magnitude;
        float bruit = Mathf.PerlinNoise(x * 0.054f + 12f, z * 0.054f + 28f);
        float h = -1.1f - Mathf.SmoothStep(0f, 6f, Mathf.InverseLerp(40f, 250f, distance)) + bruit * 0.9f;
        foreach (Vector2 centre in Recifs)
        {
            float d = Vector2.Distance(new Vector2(x, z), centre) / 9.5f;
            float pente = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.12f, 1f, d));
            h += pente * (17.5f + bruit * 2f);
        }
        foreach (Vector4 montagne in montagnes)
        {
            float dx = (x - montagne.x) / montagne.z;
            float dz = (z - montagne.y) / montagne.w;
            float rayon = Mathf.Sqrt(dx * dx + dz * dz);
            float pente = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.48f, 1.45f, rayon));
            // Le sommet immergé pénètre le socle des îles, dont la base est à environ -6 m.
            h = Mathf.Max(h, Mathf.Lerp(-7f, 25.5f, pente));
        }
        return h;
    }

    private static Mesh Terrain(Func<float, float, float> hauteur)
    {
        var axes = new List<float> { -1200f };
        for (int i = -640; i <= -64; i += 16) axes.Add(i);
        for (int i = -62; i <= 62; i += 2) axes.Add(i);
        for (int i = 64; i <= 640; i += 16) axes.Add(i);
        axes.Add(1200f);

        int n = axes.Count;
        var mesh = new Mesh { name = "ReliefFondProfond" };
        var positions = new Vector3[n * n];
        var uv = new Vector2[n * n];
        var sable = new List<int>();
        var roche = new List<int>();
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            float px = axes[x];
            float pz = axes[z];
            int a = z * n + x;
            positions[a] = new Vector3(px, hauteur(px, pz), pz);
            uv[a] = new Vector2(px, pz) / 12f;
            if (x == n - 1 || z == n - 1)
                continue;
            bool rocaille = hauteur(px, pz) > 4f || Mathf.PerlinNoise(px * 0.037f + 3f, pz * 0.037f + 15f) > 0.64f;
            List<int> triangles = rocaille ? roche : sable;
            triangles.Add(a); triangles.Add(a + n); triangles.Add(a + 1);
            triangles.Add(a + 1); triangles.Add(a + n); triangles.Add(a + n + 1);
        }
        mesh.vertices = positions;
        mesh.uv = uv;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(sable, 0);
        mesh.SetTriangles(roche, 1);
        mesh.RecalculateNormals();
        return mesh;
    }

    private static void Decorer(Transform fond, Func<float, float, float> hauteur, Material roche)
    {
        Transform racine = fond.Find("Recifs");
        if (racine == null)
        {
            racine = new GameObject("Recifs").transform;
            Undo.RegisterCreatedObjectUndo(racine.gameObject, "Ajouter les roches et coraux");
            racine.SetParent(fond, false);
        }
        Material rose = Materiau("CorailRose", new Color(0.94f, 0.28f, 0.43f));
        Material orange = Materiau("CorailOrange", new Color(0.94f, 0.52f, 0.20f));
        Material violet = Materiau("CorailViolet", new Color(0.53f, 0.31f, 0.82f));
        Material turquoise = Materiau("CorailTurquoise", new Color(0.25f, 0.64f, 0.55f));
        Material[] couleurs = { rose, orange, violet, turquoise };
        foreach (Material corail in couleurs)
        {
            corail.EnableKeyword("_EMISSION");
            corail.SetColor("_EmissionColor", corail.color * 0.14f);
            EditorUtility.SetDirty(corail);
            AssetDatabase.SaveAssetIfDirty(corail);
        }
        var hasard = new System.Random(512);

        for (int i = 0; i < Recifs.Length; i++)
        {
            var pierres = new Formes();
            var coraux = new Formes();
            for (int j = 0; j < 22; j++)
            {
                float x = Recifs[i].x + (float)(hasard.NextDouble() - 0.5) * 13f;
                float z = Recifs[i].y + (float)(hasard.NextDouble() - 0.5) * 13f;
                var p = new Vector3(x, AuSol(x, z, hauteur) - 0.26f, z);
                float taille = 0.5f + (float)hasard.NextDouble() * 2.0f;
                pierres.Piece(p, p + new Vector3(0.3f, taille * 0.8f, -0.15f), taille * 0.62f, taille * 0.23f, 7);
                if (j >= 15)
                    continue;
                x += 1.35f * Mathf.Cos(j * 2.4f);
                z += 1.35f * Mathf.Sin(j * 2.4f);
                p = new Vector3(x, AuSol(x, z, hauteur) - 0.06f, z);
                float f = taille * 0.55f + 0.28f;
                Vector3 centre = p + Vector3.up * f;
                coraux.Piece(p, centre, f * 0.14f, f * 0.05f, 6);
                for (int k = 0; k < 5; k++)
                {
                    float cap = k * 1.2566f + j * 0.7f;
                    Vector3 rayon = new Vector3(Mathf.Cos(cap), 0f, Mathf.Sin(cap));
                    if (i % 2 == 0)
                    {
                        Vector3 branche = centre * 0.65f + p * 0.35f + rayon * f * 0.48f + Vector3.up * f * 0.20f;
                        coraux.Piece(p + Vector3.up * f * 0.40f, branche, f * 0.09f, f * 0.045f, 5);
                        coraux.Piece(branche, branche + Vector3.up * f * (0.30f + 0.06f * k), f * 0.05f, f * 0.018f, 5);
                    }
                    else
                    {
                        Vector3 palier = p + Vector3.up * f * (0.43f + k * 0.115f) + rayon * f * 0.18f;
                        coraux.Piece(palier, palier + Vector3.up * f * 0.093f, f * (0.45f - k * 0.04f),
                            f * (0.39f - k * 0.04f), 9);
                    }
                }
            }
            Installer(racine, "RochesRecif" + (i + 1), pierres.Maillage(), roche);
            Installer(racine, "CorauxRecif" + (i + 1), coraux.Maillage(), couleurs[i]);
        }
    }

    private static float AuSol(float x, float z, Func<float, float, float> hauteur)
    {
        const float pas = 2f;
        float a = pas * Mathf.Floor(x / pas);
        float b = pas * Mathf.Floor(z / pas);
        float u = (x - a) / pas;
        float v = (z - b) / pas;
        float droite = hauteur(a + pas, b);
        float avant = hauteur(a, b + pas);
        if (u + v <= 1f)
            return (1f - u - v) * hauteur(a, b) + u * droite + v * avant;
        return (u + v - 1f) * hauteur(a + pas, b + pas) + (1f - v) * droite + (1f - u) * avant;
    }

    private static void Installer(Transform parent, string nom, Mesh mesh, Material materiau)
    {
        Mesh asset = Sauver(nom, mesh);
        Transform existant = parent.Find(nom);
        if (existant != null)
            return;
        var objet = new GameObject(nom);
        objet.transform.SetParent(parent, false);
        objet.AddComponent<MeshFilter>().sharedMesh = asset;
        var rendu = objet.AddComponent<MeshRenderer>();
        rendu.sharedMaterial = materiau;
        rendu.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Mesh Sauver(string nom, Mesh mesh)
    {
        string chemin = Dossier + nom + ".asset";
        mesh.name = nom;
        Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (existant == null)
        {
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existant);
        UnityEngine.Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existant);
        AssetDatabase.SaveAssetIfDirty(existant);
        return existant;
    }

    private static Material Materiau(string nom, Color couleur, Texture2D texture = null)
    {
        string chemin = Dossier + nom + ".mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (materiau != null)
            return materiau;
        materiau = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nom, color = couleur, mainTexture = texture };
        materiau.SetFloat("_Smoothness", 0.19f);
        AssetDatabase.CreateAsset(materiau, chemin);
        return materiau;
    }

    private static Texture2D TextureRoche()
    {
        const string chemin = Dossier + "GrainBasalte.asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        if (texture != null)
            return texture;

        const int taille = 64;
        texture = new Texture2D(taille, taille, TextureFormat.RGB24, true)
        { name = "GrainBasalte", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        var pixels = new Color[taille * taille];
        for (int z = 0; z < taille; z++)
        for (int x = 0; x < taille; x++)
        {
            float u = x * 2f * Mathf.PI / taille;
            float v = z * 2f * Mathf.PI / taille;
            float grain = 0.71f + 0.10f * Mathf.Sin(4f * u + 5f * v + 1.5f * Mathf.Sin(v - u))
                + 0.08f * Mathf.Sin(13f * u - 7f * v + Mathf.Sin(2f * u + 3f * v))
                + 0.07f * Mathf.Sin(19f * u + 15f * v);
            pixels[z * taille + x] = new Color(grain, grain, grain, 1f);
        }
        texture.SetPixels(pixels);
        texture.Apply(true, true);
        AssetDatabase.CreateAsset(texture, chemin);
        return texture;
    }

    private sealed class Formes
    {
        private readonly List<Vector3> sommets = new List<Vector3>();
        private readonly List<int> indices = new List<int>();

        internal void Piece(Vector3 bas, Vector3 haut, float rayonBas, float rayonHaut, int faces)
        {
            Vector3 axe = (haut - bas).normalized;
            Vector3 u = Vector3.Cross(axe, Vector3.forward).normalized;
            Vector3 v = Vector3.Cross(axe, u);
            int debut = sommets.Count;
            for (int i = 0; i < faces; i++)
            {
                float a = i * Mathf.PI * 2f / faces;
                Vector3 radial = (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * (1f + 0.16f * Mathf.Sin(i * 2.93f));
                sommets.Add(bas + rayonBas * radial);
                sommets.Add(haut + rayonHaut * radial);
            }
            for (int i = 0; i < faces; i++)
            {
                int a = debut + i * 2;
                int b = debut + ((i + 1) % faces) * 2;
                indices.Add(a); indices.Add(b); indices.Add(a + 1);
                indices.Add(b); indices.Add(b + 1); indices.Add(a + 1);
                if (i == 0 || i == faces - 1)
                    continue;
                indices.Add(debut + 1); indices.Add(a + 1); indices.Add(b + 1);
            }
        }

        internal Mesh Maillage()
        {
            var mesh = new Mesh();
            mesh.SetVertices(sommets);
            mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, sommets.Select(p => new Vector2(p.x, p.z) * 0.4f).ToList());
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
