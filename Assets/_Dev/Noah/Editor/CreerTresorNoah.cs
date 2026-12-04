using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Menus Outils → Noah → Trésor caché. Relançables sans doublons.
/// - Importer les modèles : les modèles Blender (Modeles_Blender/, hors de Assets) sont copiés dans _Projet/Models/Tresor/ ;
///   leurs matériaux sont remplacés par des matériaux URP (_Projet/Materials/Tresor/).
/// - Installer dans 01_Bateau (fait aussi l'import) :
///   · prefab CleTresor (clé à 2000 $ sur sa caisse, CleTresor) posé à côté de la caisse de la bouteille d'oxygène ;
///   · prefab CoffreTresor (Tresor : lumière, halo, étincelles, son, serrure) caché au point le plus profond et sombre
///     de la zone de nage ;
///   · montre de plongée (MontrePlongee.prefab d'Issa) : nouveau modèle qui fait le tour du poignet, flèche et distance
///     vers le trésor (BoussoleTresor). L'ancien visuel est désactivé, pas supprimé.
/// Ligne de commande : -executeMethod CreerTresorNoah.InstallerCLI (rapport et captures dans Logs/Tresor).
/// </summary>
public static class CreerTresorNoah
{
    const string Source = "Modeles_Blender";
    const string DossierModeles = "Assets/_Projet/Models/Tresor";
    const string DossierMateriaux = "Assets/_Projet/Materials/Tresor";
    const string Sortie = "Logs/Tresor";
    public const string ModeleCoffre = DossierModeles + "/Coffre_Tresor.fbx";
    public const string ModeleCle = DossierModeles + "/Cle.fbx";
    public const string ModeleMontre = DossierModeles + "/Montre_Poignet.fbx";

    static readonly StringBuilder rapport = new StringBuilder();

    // Matériaux des modèles Blender → réglages URP (couleur, métal, lissé, émission).
    static readonly Dictionary<string, (Color couleur, float metal, float lisse, Color emission)> Materiaux = new()
    {
        ["Coffre_Bois"] = (new Color(0.36f, 0.19f, 0.08f), 0f, 0.25f, Color.black),
        ["Coffre_BoisFonce"] = (new Color(0.22f, 0.11f, 0.05f), 0f, 0.2f, Color.black),
        ["Coffre_Fer"] = (new Color(0.16f, 0.16f, 0.17f), 0.85f, 0.55f, Color.black),
        ["Laiton"] = (new Color(0.83f, 0.6f, 0.22f), 1f, 0.7f, new Color(0.08f, 0.05f, 0.01f)),
        ["Or"] = (new Color(1f, 0.72f, 0.18f), 1f, 0.8f, new Color(0.35f, 0.22f, 0.03f)),
        ["Noir"] = (new Color(0.01f, 0.01f, 0.01f), 0f, 0.4f, Color.black),
        ["Montre_Caoutchouc"] = (new Color(0.03f, 0.05f, 0.07f), 0f, 0.35f, Color.black),
        ["Montre_Acier"] = (new Color(0.75f, 0.76f, 0.78f), 1f, 0.75f, Color.black),
        ["Montre_Lunette"] = (new Color(0.03f, 0.12f, 0.42f), 0.3f, 0.65f, Color.black),
        ["Montre_Ecran"] = (new Color(0.015f, 0.025f, 0.03f), 0f, 0.85f, Color.black),
        ["Montre_Lumineux"] = (new Color(0.75f, 1f, 0.85f), 0f, 0.6f, new Color(0.6f, 1f, 0.75f) * 1.5f),
        ["Montre_Orange"] = (new Color(1f, 0.35f, 0.05f), 0f, 0.6f, Color.black),
        ["Montre_Fleche"] = (new Color(1f, 0.8f, 0.25f), 0f, 0.5f, new Color(1f, 0.7f, 0.15f) * 1.6f),
        ["Coussin"] = (new Color(0.45f, 0.04f, 0.06f), 0f, 0.15f, Color.black),
    };

    [MenuItem("Outils/Noah/Trésor caché : importer les modèles")]
    public static void ImporterModeles()
    {
        Directory.CreateDirectory(DossierModeles);
        Directory.CreateDirectory(DossierMateriaux);
        foreach (var nom in new[] { "Coffre_Tresor.fbx", "Cle.fbx", "Montre_Poignet.fbx" })
        {
            string src = Path.Combine(Source, nom), dst = Path.Combine(DossierModeles, nom);
            if (!File.Exists(src)) { rapport.AppendLine($"[ÉCHEC] {src} introuvable"); continue; }
            if (!File.Exists(dst) || File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst)) File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            Remapper(dst);
        }
        AssetDatabase.SaveAssets();
    }

    public static Material Materiau(string nom)
    {
        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, chemin);
        }
        if (Materiaux.TryGetValue(nom, out var r))
        {
            m.SetColor("_BaseColor", r.couleur);
            m.SetFloat("_Metallic", r.metal);
            m.SetFloat("_Smoothness", r.lisse);
            if (r.emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", r.emission);
            }
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Remapper(string chemin)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(chemin);
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.importAnimation = false;
        imp.importCameras = false;
        imp.importLights = false;
        imp.isReadable = false;
        // Les matériaux du FBX (noms Blender, parfois suffixés .001) → nos matériaux URP.
        var noms = AssetDatabase.LoadAllAssetsAtPath(chemin).OfType<Renderer>().SelectMany(r => r.sharedMaterials)
            .Where(m => m != null).Select(m => m.name).Distinct().ToList();
        foreach (var src in noms)
        {
            string base_ = src.Split('.')[0];
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), Materiau(base_));
        }
        imp.SaveAndReimport();

        var racine = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
        rapport.AppendLine($"{chemin} : matériaux {string.Join(", ", noms)}");
        foreach (var r in racine.GetComponentsInChildren<Renderer>(true))
            rapport.AppendLine($"   {r.name} : bounds {r.bounds.center} {r.bounds.size} (local {r.transform.localPosition}, rot {r.transform.localEulerAngles}, éch. {r.transform.localScale}) " +
                               $"mats {string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name + "/" + m.shader.name : "null"))}");
        foreach (var t in racine.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<Renderer>() == null) rapport.AppendLine($"   (vide) {t.name} local {t.localPosition} rot {t.localEulerAngles}");
    }

    // =====================================================================================================
    // Installation dans 01_Bateau
    // =====================================================================================================

    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string DossierPrefabs = "Assets/_Projet/Prefabs/Tresor";
    const string PrefabCoffre = DossierPrefabs + "/CoffreTresor.prefab";
    const string PrefabCle = DossierPrefabs + "/CleTresor.prefab";
    const string PrefabMontre = "Assets/_Projet/Prefabs/Objets/MontrePlongee.prefab";
    const string NomCoffreScene = "TresorCache";
    const string NomCaisseScene = "CaisseCle";
    const float EchelleCoffre = 1.25f;
    const float EchelleCle = 1.3f;
    const int PrixCle = 2000;
    // Sur le pont avant surélevé, à droite de l'affiche de la bouteille d'oxygène (caisse d'Issa en (-7,4 ; 3,53 ; 4,6)).
    static readonly Vector3 PositionCaisseCle = new Vector3(-5.75f, 3.53f, 4.45f);

    [MenuItem("Outils/Noah/Trésor caché : installer dans 01_Bateau")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Installer();
        Debug.Log("[Trésor]\n" + rapport);
    }

    public static void InstallerCLI()
    {
        Installer();
        EditorApplication.Exit(0);
    }

    static void Installer()
    {
        rapport.Clear();
        Directory.CreateDirectory(Sortie);
        Directory.CreateDirectory(DossierPrefabs);
        ImporterModeles();
        var coffre = ConstruireCoffre();
        var cle = ConstruireCaisseCle();
        ModifierMontre();
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        foreach (var vieux in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t != null && (t.name == NomCoffreScene || t.name == NomCaisseScene)).ToArray())
            if (vieux != null) Object.DestroyImmediate(vieux.gameObject);
        PlacerCaisse(cle);
        PlacerCoffre(coffre);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.Combine(Sortie, "rapport.txt"), rapport.ToString());
    }

    // ---------- Matériaux spéciaux ----------

    static Material MateriauEtincelles()
    {
        string chemin = $"{DossierMateriaux}/EtincellesTresor.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetFloat("_Surface", 1f);   // transparent
        m.SetFloat("_Blend", 2f);     // additif
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MateriauEcranBlanc()
    {
        string chemin = $"{DossierMateriaux}/EcranBlanc.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Cull", 1f); // faces avant cachées : on voit la sphère de l'intérieur
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MateriauHalo(string nom, float intensite, float puissance)
    {
        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Projet/Lueur")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetColor("_Couleur", new Color(1f, 0.75f, 0.3f));
        m.SetFloat("_Intensite", intensite);
        m.SetFloat("_Puissance", puissance);
        m.SetFloat("_Pulsation", 0.35f);
        m.SetFloat("_Vitesse", 1.6f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------- Coffre ----------

    static GameObject ConstruireCoffre()
    {
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(ModeleCoffre);
        var racine = new GameObject("CoffreTresor");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(modele);
        inst.transform.SetParent(racine.transform, false);
        inst.transform.localScale = Vector3.one * EchelleCoffre;
        // L'avant du coffre (serrure) est vers +Z.
        var couvercle = inst.GetComponentsInChildren<Transform>(true).First(t => t.name == "Coffre_Couvercle");

        var boite = racine.AddComponent<BoxCollider>();
        boite.center = new Vector3(0f, 0.2f, 0f) * EchelleCoffre;
        boite.size = new Vector3(0.76f, 0.5f, 0.49f) * EchelleCoffre;

        var serrure = new GameObject("Serrure").transform;
        serrure.SetParent(racine.transform, false);
        serrure.localPosition = new Vector3(0f, 0.245f, 0.245f) * EchelleCoffre;

        var halos = new List<Renderer>();
        // Halo discret : la lumière fait l'essentiel (un halo fort cachait le coffre et coupait net sur le fond).
        foreach (var (nom, taille, y, intensite, puissance) in new[] { ("Halo", 1.3f, 0.45f, 0.3f, 3f), ("HaloLarge", 2.6f, 0.5f, 0.08f, 5f) })
        {
            var mh = MateriauHalo("Tresor" + nom, intensite, puissance);
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = nom;
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.SetParent(racine.transform, false);
            s.transform.localPosition = new Vector3(0f, y, 0f) * EchelleCoffre;
            s.transform.localScale = Vector3.one * taille * EchelleCoffre;
            var r = s.GetComponent<Renderer>();
            r.sharedMaterial = mh;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            halos.Add(r);
        }

        var t = racine.AddComponent<Tresor>();
        t.couvercle = couvercle;
        t.serrure = serrure;
        t.halos = halos.ToArray();
        t.materiauEtincelles = MateriauEtincelles();
        t.materiauEcranBlanc = MateriauEcranBlanc();

        AjouterAffiche(racine.transform);

        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, PrefabCoffre);
        Object.DestroyImmediate(racine);
        rapport.AppendLine($"Prefab {PrefabCoffre}");
        return prefab;
    }

    // Affiche lumineuse à côté du coffre, tournée vers le joueur qui arrive devant la serrure (+Z).
    static void AjouterAffiche(Transform coffre)
    {
        var ancienne = coffre.Find("Affiche");
        if (ancienne != null) Object.DestroyImmediate(ancienne.gameObject);
        var affiche = new GameObject("Affiche").transform;
        affiche.SetParent(coffre, false);
        affiche.localPosition = new Vector3(1.15f, 0f, 0f);
        affiche.localRotation = Quaternion.LookRotation(new Vector3(1.15f, 0f, -2.6f)); // le texte se lit depuis -Z
        var bois = Materiau("Coffre_BoisFonce");
        Piece(PrimitiveType.Cube, "Poteau", affiche, new Vector3(0f, 0.4f, 0.04f), new Vector3(0.07f, 1.2f, 0.05f), bois, false);
        Piece(PrimitiveType.Cube, "Planche", affiche, new Vector3(0f, 0.95f, 0f), new Vector3(0.96f, 0.56f, 0.03f), bois, false);

        var texte = new GameObject("Texte").AddComponent<TextMeshPro>();
        texte.transform.SetParent(affiche, false);
        texte.transform.localPosition = new Vector3(0f, 0.95f, -0.02f);
        texte.rectTransform.sizeDelta = new Vector2(0.9f, 0.5f);
        texte.text = $"<size=108%>COFFRE VERROUILLÉ</size>\nIl faut une clé.\nAchète-la sur le bateau\n({PrixCle} $)";
        texte.fontSize = 0.66f;
        texte.fontStyle = FontStyles.Bold;
        texte.alignment = TextAlignmentOptions.Center;
        texte.fontSharedMaterial = MateriauTexteLumineux(texte);
    }

    // Même police, couleur plus forte que 1 : le texte reste lisible malgré l'assombrissement des grands fonds.
    static Material MateriauTexteLumineux(TextMeshPro texte)
    {
        string chemin = $"{DossierMateriaux}/TexteLumineux.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(texte.font.material); AssetDatabase.CreateAsset(m, chemin); }
        m.SetColor("_FaceColor", new Color(1.8f, 1.5f, 0.9f, 1f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // Met à jour les prefabs existants sans les regénérer (les liens de la scène sont gardés).
    [MenuItem("Outils/Noah/Trésor caché : affiche du coffre et flèche de la montre")]
    public static void AfficheEtFleche()
    {
        var coffre = PrefabUtility.LoadPrefabContents(PrefabCoffre);
        try { AjouterAffiche(coffre.transform); PrefabUtility.SaveAsPrefabAsset(coffre, PrefabCoffre); }
        finally { PrefabUtility.UnloadPrefabContents(coffre); }

        var montre = PrefabUtility.LoadPrefabContents(PrefabMontre);
        try { ReglerFleche(montre); PrefabUtility.SaveAsPrefabAsset(montre, PrefabMontre); }
        finally { PrefabUtility.UnloadPrefabContents(montre); }
        AssetDatabase.SaveAssets();
    }

    // ---------- Clé à vendre sur sa caisse ----------

    static GameObject ConstruireCaisseCle()
    {
        var bois = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projet/Prefabs/Objets/Mat_CrochetBois.mat") ?? Materiau("Coffre_Bois");
        var racine = new GameObject("CaisseCle");
        const float h = 0.4f;
        Piece(PrimitiveType.Cube, "Caisse", racine.transform, new Vector3(0f, h / 2f, 0f), new Vector3(0.5f, h, 0.5f), bois, true);
        Piece(PrimitiveType.Cube, "Planche", racine.transform, new Vector3(0f, h * 0.3f, -0.255f), new Vector3(0.52f, 0.06f, 0.02f), bois, false);
        Piece(PrimitiveType.Cube, "Planche", racine.transform, new Vector3(0f, h * 0.75f, -0.255f), new Vector3(0.52f, 0.06f, 0.02f), bois, false);
        Piece(PrimitiveType.Cube, "Coussin", racine.transform, new Vector3(0f, h + 0.02f, 0f), new Vector3(0.36f, 0.04f, 0.24f), Materiau("Coussin"), false);

        // Clé couchée sur le coussin. Modèle : tige le long de X, anneau en +X, panneton en -X, dans le plan XY.
        var cle = new GameObject("CleTresor");
        cle.transform.SetParent(racine.transform, false);
        cle.transform.localPosition = new Vector3(0f, h + 0.05f, 0f);
        cle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModeleCle));
        inst.transform.SetParent(cle.transform, false);
        inst.transform.localScale = Vector3.one * EchelleCle;
        var col = cle.AddComponent<BoxCollider>();
        col.center = new Vector3(-0.03f, 0f, 0f) * EchelleCle;
        col.size = new Vector3(0.2f, 0.09f, 0.03f) * EchelleCle;
        var rb = cle.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Prise par l'anneau, la tige vers l'avant de la main.
        var prise = new GameObject("Prise").transform;
        prise.SetParent(cle.transform, false);
        prise.localPosition = new Vector3(0.06f, 0f, 0f) * EchelleCle;
        prise.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
        var bout = new GameObject("Bout").transform;
        bout.SetParent(cle.transform, false);
        bout.localPosition = new Vector3(-0.11f, -0.01f, 0f) * EchelleCle;

        var grab = cle.AddComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.attachTransform = prise;
        grab.useDynamicAttach = false;

        // Prix au-dessus (même style que la bouteille), à la verticale malgré la clé couchée.
        var prix = new GameObject("Prix");
        prix.transform.SetParent(racine.transform, false);
        prix.transform.localPosition = new Vector3(0f, h + 0.35f, 0f);
        var tmp = prix.AddComponent<TextMeshPro>();
        tmp.text = $"{PrixCle} $";
        tmp.fontSize = 0.8f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);
        var titre = new GameObject("Titre");
        titre.transform.SetParent(prix.transform, false);
        titre.transform.localPosition = new Vector3(0f, 0.17f, 0f);
        var tt = titre.AddComponent<TextMeshPro>();
        tt.text = "Clé du trésor";
        tt.fontSize = 0.45f;
        tt.color = new Color(1f, 0.85f, 0.4f);
        tt.alignment = TextAlignmentOptions.Center;
        tt.textWrappingMode = TextWrappingModes.NoWrap;
        tt.rectTransform.sizeDelta = new Vector2(1.5f, 0.3f);

        var script = cle.AddComponent<CleTresor>();
        var so = new SerializedObject(script);
        so.FindProperty("texte").objectReferenceValue = tmp;
        so.FindProperty("prix").intValue = PrixCle;
        so.FindProperty("bout").objectReferenceValue = bout;
        so.FindProperty("rotationHanche").vector3Value = new Vector3(0f, 0f, 90f); // pend, l'anneau en haut
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, PrefabCle);
        Object.DestroyImmediate(racine);
        rapport.AppendLine($"Prefab {PrefabCle}");
        return prefab;
    }

    static Transform Piece(PrimitiveType type, string nom, Transform parent, Vector3 position, Vector3 echelle, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = nom;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = echelle;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    // ---------- Montre ----------

    static void ModifierMontre()
    {
        var racine = PrefabUtility.LoadPrefabContents(PrefabMontre);
        try
        {
            var visuel = racine.transform.Find("Visuel");
            if (visuel == null) { rapport.AppendLine("[ÉCHEC] MontrePlongee : pas d'objet Visuel"); return; }
            foreach (var nom in new[] { "Bracelet", "Lunette", "Cadran" })
            {
                var t = visuel.Find(nom);
                if (t != null) t.gameObject.SetActive(false); // ancien visuel (Issa) gardé, désactivé
            }
            foreach (var nom in new[] { "ModeleMontre", "Fleche", "Distance" })
            {
                var t = visuel.Find(nom);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            // Modèle : origine au centre du poignet, avant-bras le long de Z, dos du poignet (écran) vers +Y.
            // Repère de la montre : avant-bras = X, hors de la main = -Z ; la montre est à 2,8 cm au-dessus de l'os du poignet.
            var mm = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModeleMontre));
            mm.name = "ModeleMontre";
            mm.transform.SetParent(visuel, false);
            mm.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.back);
            mm.transform.localPosition = new Vector3(0f, 0f, 0.028f);
            var repere = mm.GetComponentsInChildren<Transform>(true).First(t => t.name == "Montre_Repere_Ecran");
            float zEcran = visuel.InverseTransformPoint(repere.position).z;
            float zTexte = zEcran - 0.0006f;

            var temps = visuel.Find("Temps").GetComponent<TextMeshPro>();
            temps.transform.localPosition = new Vector3(0f, 0f, zTexte);
            temps.rectTransform.sizeDelta = new Vector2(0.03f, 0.014f);

            // Flèche (pointe vers +Y du cadran, tournée par BoussoleTresor) et distance dessous.
            var fleche = new GameObject("Fleche");
            fleche.transform.SetParent(visuel, false);
            fleche.transform.localPosition = new Vector3(0f, 0f, zTexte);
            var pivot = new GameObject("Forme");
            pivot.transform.SetParent(fleche.transform, false);
            pivot.AddComponent<MeshFilter>().sharedMesh = MaillageFleche();
            var mr = pivot.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var dist = new GameObject("Distance").AddComponent<TextMeshPro>();
            dist.transform.SetParent(visuel, false);
            dist.transform.localPosition = new Vector3(0f, -0.0105f, zTexte);
            dist.text = "0 m";
            dist.fontSize = 0.042f;
            dist.fontStyle = FontStyles.Bold;
            dist.color = new Color(1f, 0.85f, 0.4f);
            dist.alignment = TextAlignmentOptions.Center;
            dist.textWrappingMode = TextWrappingModes.NoWrap;
            dist.rectTransform.sizeDelta = new Vector2(0.03f, 0.008f);

            var b = racine.GetComponent<BoussoleTresor>() ?? racine.AddComponent<BoussoleTresor>();
            var so = new SerializedObject(b);
            so.FindProperty("temps").objectReferenceValue = temps;
            so.FindProperty("fleche").objectReferenceValue = fleche.transform;
            so.FindProperty("distance").objectReferenceValue = dist;
            so.FindProperty("positionTemps").vector3Value = new Vector3(0f, 0f, zTexte);
            so.FindProperty("positionTempsCle").vector3Value = new Vector3(0f, 0.0085f, zTexte);
            so.ApplyModifiedPropertiesWithoutUndo();
            ReglerFleche(racine);
            fleche.SetActive(false);
            dist.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(racine, PrefabMontre);
            rapport.AppendLine($"Montre : nouveau modèle, écran à z = {zEcran:F4} dans le repère de la montre");
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }
    }

    // Grande flèche vive au centre du cadran ; le temps et la distance s'écartent pour lui laisser la place.
    static void ReglerFleche(GameObject montre)
    {
        var visuel = montre.transform.Find("Visuel");
        var fleche = visuel.Find("Fleche");
        var distance = visuel.Find("Distance");
        float z = fleche.localPosition.z;
        fleche.localPosition = new Vector3(0f, -0.0008f, z);
        var forme = fleche.Find("Forme");
        forme.localScale = Vector3.one * 0.0175f;
        forme.GetComponent<MeshFilter>().sharedMesh = MaillageFleche();
        var m = Materiau("Montre_Fleche");
        m.shader = Shader.Find("Universal Render Pipeline/Unlit"); // pas d'ombre : toujours vive
        m.SetColor("_BaseColor", new Color(2.5f, 1.5f, 0.12f));    // plus de 1 : reste visible dans les grands fonds
        EditorUtility.SetDirty(m);
        forme.GetComponent<MeshRenderer>().sharedMaterial = m;
        distance.localPosition = new Vector3(0f, -0.0119f, z);
        var so = new SerializedObject(montre.GetComponent<BoussoleTresor>());
        so.FindProperty("positionTempsCle").vector3Value = new Vector3(0f, 0.0107f, z);
        so.FindProperty("tailleTempsCle").floatValue = 0.05f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Flèche plate (unité) dans le plan XY, pointe vers +Y, visible depuis -Z.
    static Mesh MaillageFleche()
    {
        string chemin = $"{DossierModeles}/FlecheMontre.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, chemin); }
        m.Clear();
        m.vertices = new[]
        {
            new Vector3(0f, 0.5f, 0f), new Vector3(0.46f, 0f, 0f), new Vector3(-0.46f, 0f, 0f), // pointe
            new Vector3(-0.18f, 0f, 0f), new Vector3(0.18f, 0f, 0f), new Vector3(0.18f, -0.5f, 0f), new Vector3(-0.18f, -0.5f, 0f), // tige
        };
        m.triangles = new[] { 0, 1, 2, 3, 4, 5, 3, 5, 6 };
        m.normals = Enumerable.Repeat(Vector3.back, 7).ToArray();
        m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------- Placement ----------

    static void PlacerCaisse(GameObject prefab)
    {
        var bateau = GameObject.Find("Bateau");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = NomCaisseScene;
        if (bateau != null) inst.transform.SetParent(bateau.transform, true);
        inst.transform.SetPositionAndRotation(PositionCaisseCle, Quaternion.identity); // planches (-Z) vers le joueur
        if (bateau != null) inst.transform.localScale = Vector3.one / bateau.transform.lossyScale.x;
        Physics.SyncTransforms();
        var gene = Physics.OverlapBox(PositionCaisseCle + Vector3.up * 0.25f, new Vector3(0.24f, 0.18f, 0.24f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
            .Where(c => !c.transform.IsChildOf(inst.transform)).Select(c => c.name).ToArray();
        rapport.AppendLine($"Caisse de la clé en {PositionCaisseCle} ; objets qui la touchent : {(gene.Length == 0 ? "aucun" : string.Join(", ", gene))}");
        // Vue du joueur qui arrive par l'arrière (-Z) et vue de dessus.
        CaptureEditeur("caisse_cle.png", PositionCaisseCle + new Vector3(-0.6f, 1.6f, -2.2f), PositionCaisseCle + Vector3.up * 0.6f);
        CaptureEditeur("caisse_cle_dessus.png", PositionCaisseCle + new Vector3(0f, 4f, -0.5f), PositionCaisseCle);
    }

    // Trou bleu (même point que CreerFondMarinNoah.TrouBleu) : puits étroit qui descend à ~83 m.
    static readonly Vector2 TrouBleu = new Vector2(-48f, 30f);
    const float RayonRecherche = 4f;

    static void PlacerCoffre(GameObject prefab)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = NomCoffreScene;
        PoserDansTrouBleu(inst.transform);
    }

    // Sans regénérer le reste (clé, montre) : déplace seulement le coffre déjà dans la scène.
    [MenuItem("Outils/Noah/Trésor caché : placer le coffre dans le trou bleu")]
    public static void DeplacerCoffre()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != Scene) scene = EditorSceneManager.OpenScene(Scene);
        var coffre = scene.GetRootGameObjects().FirstOrDefault(r => r.name == NomCoffreScene);
        if (coffre == null) throw new System.InvalidOperationException(NomCoffreScene + " introuvable dans " + Scene);
        Undo.RecordObject(coffre.transform, "Placer le trésor");
        PoserDansTrouBleu(coffre.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(coffre.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Trésor] " + rapport);
    }

    public static void DeplacerCoffreCLI()
    {
        int code = 0;
        rapport.Clear();
        try { DeplacerCoffre(); }
        catch (System.Exception e) { Debug.LogError("[Trésor] " + e); code = 1; }
        EditorApplication.Exit(code);
    }

    // Le point le plus plat au fond du trou bleu, avec de la place autour ; la serrure regarde le centre du puits.
    static void PoserDansTrouBleu(Transform coffre)
    {
        var eau = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>(FindObjectsInactive.Include);
        float surface = eau.GetComponent<Collider>().bounds.max.y;
        var fond = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == "FondMarin");
        var colliders = fond.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
        Physics.SyncTransforms();
        RaycastHit meilleur = default;
        float meilleurePente = float.MaxValue;
        for (float x = -RayonRecherche; x <= RayonRecherche; x += 0.5f)
            for (float z = -RayonRecherche; z <= RayonRecherche; z += 0.5f)
            {
                if (x * x + z * z > RayonRecherche * RayonRecherche) continue;
                var ray = new Ray(new Vector3(TrouBleu.x + x, surface + 1f, TrouBleu.y + z), Vector3.down);
                bool touche = false; RaycastHit best = default;
                foreach (var c in colliders)
                    if (c.Raycast(ray, out RaycastHit h, 400f) && (!touche || h.point.y > best.point.y)) { best = h; touche = true; }
                if (!touche || surface - best.point.y < 70f) continue; // au fond du puits seulement
                if (Physics.OverlapSphere(best.point + Vector3.up * 1.6f, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(coffre))) continue; // place pour le joueur
                float pente = Vector3.Angle(best.normal, Vector3.up);
                if (pente < meilleurePente) { meilleurePente = pente; meilleur = best; }
            }
        if (meilleurePente > 20f) throw new System.InvalidOperationException("Pas de place assez plate dans le trou bleu.");
        Vector3 versCentre = new Vector3(TrouBleu.x - meilleur.point.x, 0f, TrouBleu.y - meilleur.point.z);
        if (versCentre.sqrMagnitude < 0.01f) versCentre = Vector3.forward;
        Quaternion inclinaison = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, meilleur.normal, 0.5f));
        coffre.SetPositionAndRotation(meilleur.point - Vector3.up * 0.03f, inclinaison * Quaternion.LookRotation(versCentre));
        rapport.AppendLine($"Trésor en {meilleur.point}, {surface - meilleur.point.y:F0} m sous la surface (pente {meilleurePente:F0}°)");
    }

    static void CaptureEditeur(string nom, Vector3 oeil, Vector3 cible)
    {
        var go = new GameObject("CamCapture");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.02f;
        go.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil));
        var rt = new RenderTexture(900, 650, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(900, 650, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 650), 0, 0);
        File.WriteAllBytes(Path.Combine(Sortie, nom), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    public static void ImporterCLI()
    {
        rapport.Clear();
        Directory.CreateDirectory(Sortie);
        ImporterModeles();
        File.WriteAllText(Path.Combine(Sortie, "import.txt"), rapport.ToString());
        EditorApplication.Exit(0);
    }
}
