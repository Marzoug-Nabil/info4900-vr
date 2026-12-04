using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu Outils → Noah → Poissons des grands fonds (crabe doré, baudroie lumineuse). Relançable sans doublons.
/// - Crabe doré : nouvelle espèce (Espece_CrabeDore, 100 $), copie du crabe avec des matériaux dorés qui brillent un peu
///   (on le voit dans le noir). Il marche sur le fond, seulement dans les zones des grands fonds (voir IntegrerNageBateauNoah).
/// - Baudroie : la boule au bout de son antenne brille (sphère lumineuse additive, shader Projet/Lueur, qui pulse),
///   accrochée à l'os qui porte l'antenne pour suivre l'animation. Elle nage plus bas dans l'eau.
/// Relancer ensuite Outils → Noah → Intégrer les poissons de Nabil dans 01_Bateau.
/// Ligne de commande : -executeMethod PoissonsProfondsNoah.LancerCLI (rapport et captures dans Logs/PoissonsProfonds).
/// </summary>
public static class PoissonsProfondsNoah
{
    const string Especes = "Assets/_Projet/Prefabs/Poissons/Especes";
    const string Prefabs = "Assets/_Projet/Prefabs/Poissons";
    const string Materiaux = "Assets/_Projet/Materials/Poissons";
    const string Sortie = "Logs/PoissonsProfonds";
    public const float PrixCrabeDore = 100f;

    static readonly StringBuilder rapport = new StringBuilder();

    [MenuItem("Outils/Noah/Poissons des grands fonds (crabe doré, baudroie lumineuse)")]
    static void Menu()
    {
        Appliquer();
        Debug.Log("[Poissons des grands fonds]\n" + rapport);
    }

    public static void LancerCLI()
    {
        Appliquer();
        EditorApplication.Exit(0);
    }

    static void Appliquer()
    {
        rapport.Clear();
        Directory.CreateDirectory(Sortie);
        Directory.CreateDirectory(Materiaux);
        CreerCrabeDore();
        AllumerBaudroie();
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(Sortie, "rapport.txt"), rapport.ToString());
    }

    // ---------- Crabe doré ----------

    static void CreerCrabeDore()
    {
        var crabe = AssetDatabase.LoadAssetAtPath<EspecePoisson>($"{Especes}/Espece_Crabe.asset");
        if (crabe == null || crabe.prefab == null) { rapport.AppendLine("[ÉCHEC] Espece_Crabe introuvable"); return; }

        string cheminEspece = $"{Especes}/Espece_CrabeDore.asset", cheminPrefab = $"{Prefabs}/Poisson_CrabeDore.prefab";
        if (AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece) == null) AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(crabe), cheminEspece);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(cheminPrefab) == null) AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(crabe.prefab), cheminPrefab);
        var espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece);

        // Prefab : matériaux dorés (copies enregistrées, le crabe normal ne change pas).
        var racine = PrefabUtility.LoadPrefabContents(cheminPrefab);
        try
        {
            int n = 0;
            foreach (var r in racine.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var source = mats[i];
                    if (source == null) continue;
                    if (source.name.StartsWith("CrabeDore_")) { Dorer(source); n++; continue; } // déjà doré (menu relancé)
                    string chemin = $"{Materiaux}/CrabeDore_{n++}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
                    if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, chemin); }
                    else m.CopyPropertiesFromMaterial(source);
                    Dorer(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            var poisson = racine.GetComponent<Poisson>();
            if (poisson != null)
            {
                var so = new SerializedObject(poisson);
                var p = so.FindProperty("espece");
                if (p != null) { p.objectReferenceValue = espece; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            PrefabUtility.SaveAsPrefabAsset(racine, cheminPrefab);
            rapport.AppendLine($"Crabe doré : {n} matériau(x) doré(s)");
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }

        espece.nomAffiche = "Crabe doré";
        espece.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cheminPrefab).GetComponent<Poisson>();
        espece.prixParPoisson = PrixCrabeDore;
        espece.prixParKg = PrixCrabeDore;
        espece.rarete = EspecePoisson.Rarete.Legendaire;
        espece.peutEtreRare = false; // déjà doré
        espece.points = 10;
        espece.groupe = new Vector2Int(1, 2);
        espece.frequence = 1.2f;
        EditorUtility.SetDirty(espece);
        rapport.AppendLine($"Crabe doré : espèce {cheminEspece}, {PrixCrabeDore} $");
    }

    // Vraie texture dorée (la teinte seule donnait un crabe rouge brillant), qui éclaire un peu : visible dans le noir.
    static void Dorer(Material m)
    {
        string chemin = $"{Materiaux}/CrabeDore_Texture.png";
        CreerTextureDoree("Assets/ThirdParty/Crabe/crab.png", chemin);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        m.SetTexture("_BaseMap", texture);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Metallic", 0.45f); // plus haut, il reflète surtout l'eau sombre
        m.SetFloat("_Smoothness", 0.75f);
        m.SetTexture("_EmissionMap", texture);
        m.SetColor("_EmissionColor", Color.white * 0.6f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        m.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(m);
    }

    // Garde les détails (clair / foncé) de la texture d'origine, du doré au doré pâle ; les yeux restent noirs.
    static void CreerTextureDoree(string source, string chemin)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(source));
        var pixels = t.GetPixels();
        Color or = new Color(1f, 0.66f, 0.05f), pale = new Color(1f, 0.82f, 0.25f);
        for (int i = 0; i < pixels.Length; i++)
        {
            float v = pixels[i].maxColorComponent;
            pixels[i] = Color.Lerp(Color.black, Color.Lerp(or, pale, v), Mathf.InverseLerp(0.12f, 0.35f, v)); // yeux noirs, le reste doré
        }
        t.SetPixels(pixels);
        File.WriteAllBytes(chemin, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(chemin);
    }

    // ---------- Baudroie lumineuse ----------

    static void AllumerBaudroie()
    {
        var espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>($"{Especes}/Espece_Baudroie.asset");
        if (espece == null || espece.prefab == null) { rapport.AppendLine("[ÉCHEC] Espece_Baudroie introuvable"); return; }
        espece.profondeurRelative = new Vector2(0.55f, 0.95f); // dans le bas de l'eau
        EditorUtility.SetDirty(espece);

        string chemin = AssetDatabase.GetAssetPath(espece.prefab);
        var racine = PrefabUtility.LoadPrefabContents(chemin);
        try
        {
            foreach (var vieux in racine.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Lueur").ToArray())
                Object.DestroyImmediate(vieux.gameObject);
            var smr = racine.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null) { rapport.AppendLine("[ÉCHEC] Baudroie : pas de SkinnedMeshRenderer"); return; }

            // Maillage dans sa pose actuelle, dans le repère du poisson (avant = +Z, haut = +Y).
            var cuit = new Mesh();
            smr.BakeMesh(cuit, true);
            var versMonde = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var pts = cuit.vertices.Select(v => racine.transform.InverseTransformPoint(versMonde.MultiplyPoint3x4(v))).ToArray();
            Object.DestroyImmediate(cuit);
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(p);
            float longueur = b.size.z;

            // Boule de sommets au bout de l'antenne.
            // (la boule pend en avant du front : le sommet le plus en avant parmi ceux du haut du poisson)
            float hautTete = b.center.y + 0.2f * b.size.y;
            int sommet = Enumerable.Range(0, pts.Length).Where(i => pts[i].y > hautTete).OrderByDescending(i => pts[i].z).First();
            Vector3 centre = pts[sommet];
            // Centre de la boîte des sommets proches, plusieurs fois : la boule (ronde) attire le centre vers elle,
            // la tige fine de l'antenne compte peu.
            float rayon = 0.05f * longueur;
            for (int k = 0; k < 6; k++)
            {
                var proches = pts.Where(p => (p - centre).sqrMagnitude < rayon * rayon).ToArray();
                var bb = new Bounds(proches[0], Vector3.zero);
                foreach (var p in proches) bb.Encapsulate(p);
                centre = bb.center;
            }
            var boule = pts.Where(p => (p - centre).sqrMagnitude < rayon * rayon).ToArray();
            float r = Mathf.Clamp(boule.Max(p => (p - centre).magnitude), 0.02f * longueur, 0.06f * longueur);

            // Os qui porte l'antenne (poids le plus fort du sommet), sinon le modèle.
            Transform os = smr.rootBone != null ? smr.rootBone : smr.transform;
            var poids = smr.sharedMesh.boneWeights;
            if (poids != null && poids.Length > sommet && smr.bones.Length > poids[sommet].boneIndex0)
                os = smr.bones[poids[sommet].boneIndex0];

            var lueur = new GameObject("Lueur").transform;
            lueur.SetParent(os, false);
            lueur.position = racine.transform.TransformPoint(centre);
            lueur.rotation = racine.transform.rotation;
            Vector3 echelleOs = os.lossyScale;
            float diametre = 2f * r * racine.transform.lossyScale.x;
            lueur.localScale = new Vector3(1f / echelleOs.x, 1f / echelleOs.y, 1f / echelleOs.z) * diametre;

            Sphere(lueur, "Coeur", 1.15f, Materiau("LueurBaudroie_Coeur", new Color(0.75f, 1f, 0.95f), 2.2f, 0.8f, 0.2f));
            Sphere(lueur, "Halo", 3.2f, Materiau("LueurBaudroie_Halo", new Color(0.35f, 1f, 0.8f), 0.9f, 3f, 0.35f));

            PrefabUtility.SaveAsPrefabAsset(racine, chemin);
            rapport.AppendLine($"Baudroie : boule en {centre} (longueur du poisson {longueur:F2}), diamètre {diametre:F3}, " +
                               $"os « {os.name} », {boule.Length} sommets");
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }
        Capture(espece.prefab.gameObject);
    }

    static void Sphere(Transform parent, string nom, float taille, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = nom;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * taille;
        var rend = go.GetComponent<Renderer>();
        rend.sharedMaterial = m;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
    }

    static Material Materiau(string nom, Color couleur, float intensite, float puissance, float pulsation)
    {
        string chemin = $"{Materiaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Projet/Lueur")); AssetDatabase.CreateAsset(m, chemin); }
        m.shader = Shader.Find("Projet/Lueur");
        m.SetColor("_Couleur", couleur);
        m.SetFloat("_Intensite", intensite);
        m.SetFloat("_Puissance", puissance);
        m.SetFloat("_Pulsation", pulsation);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Capture(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(new Vector3(0f, -500f, 0f), Quaternion.identity);
        var b = go.GetComponentsInChildren<Renderer>().Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.03f, 0.06f);
        cam.nearClipPlane = 0.001f;
        float d = b.size.magnitude * 1.1f;
        foreach (var (nom, dir) in new[] { ("baudroie_cote.png", Vector3.right), ("baudroie_avant.png", new Vector3(0.5f, 0.3f, 1f)) })
        {
            cam.transform.SetPositionAndRotation(b.center + dir.normalized * d, Quaternion.LookRotation(-dir));
            var rt = new RenderTexture(700, 500, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(700, 500, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 700, 500), 0, 0);
            File.WriteAllBytes(Path.Combine(Sortie, nom), t.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(go);
    }
}
