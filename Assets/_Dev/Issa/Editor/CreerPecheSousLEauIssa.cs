using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Outils > Issa > Créer le crochet court et le filet :
//  - CrochetCourt.prefab : copie du crochet à main de Nabil (même script CrochetMain, mêmes matériaux), mais 50 cm.
//  - Filet.prefab : filet à la taille du joueur (script Filet), qui garde les poissons du crochet et affiche leur valeur.
//  - Dans la scène ouverte : « Crochet » à côté du grand crochet, et « Filet ».
// L'outil fait foi : pour changer un réglage, le changer ici puis relancer le menu.
public static class CreerPecheSousLEauIssa
{
    const string Dossier = "Assets/_Projet/Prefabs/Objets";
    const string CheminCrochet = Dossier + "/CrochetCourt.prefab";
    const string CheminFilet = Dossier + "/Filet.prefab";
    const string CheminMaille = Dossier + "/Filet_Maille.png";

    // Le grand crochet mesure 1,9 m ; on raccourcit seulement le manche (le bout en métal garde sa taille).
    const float Raccourci = 1.4f;

    [MenuItem("Outils/Issa/Créer le crochet court et le filet")]
    static void Creer()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Quitter le mode Play d'abord."); return; }

        GameObject crochet = ConstruireCrochet();
        GameObject filet = ConstruireFilet();
        if (crochet == null || filet == null) return;
        Placer(crochet, filet);
    }

    // ---------- Crochet court (même construction que CreerPoissonsNabil.ConstruireCrochet) ----------

    static GameObject ConstruireCrochet()
    {
        var bois = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/Mat_CrochetBois.mat");
        var metal = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/Mat_CrochetMetal.mat");
        if (bois == null || metal == null)
        {
            Debug.LogError("Matériaux du crochet introuvables : lancer d'abord Outils > Nabil > 16.");
            return null;
        }

        // Le manche est le long de l'axe Z (vers l'avant de la main) : poignée à z = 0, crochet à z = 0,4 m.
        var racine = new GameObject("CrochetCourt");

        GameObject manche = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        manche.name = "Manche";
        manche.transform.SetParent(racine.transform, false);
        manche.transform.localPosition = new Vector3(0f, 0f, 0.9f - Raccourci / 2f);
        manche.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        manche.transform.localScale = new Vector3(0.035f, 0.9f - Raccourci / 2f, 0.035f);
        manche.GetComponent<Renderer>().sharedMaterial = bois; // garde son collider (pour poser le crochet)

        Piece("Tige", racine.transform, new Vector3(0f, -0.07f, 1.82f - Raccourci), Quaternion.Euler(-20f, 0f, 0f), 0.16f, metal);
        Piece("Retour", racine.transform, new Vector3(0f, -0.15f, 1.76f - Raccourci), Quaternion.Euler(60f, 0f, 0f), 0.12f, metal);

        var pointe = new GameObject("Pointe");
        pointe.transform.SetParent(racine.transform, false);
        pointe.transform.localPosition = new Vector3(0f, -0.12f, 1.72f - Raccourci);

        var prise = new GameObject("PointDePrise");
        prise.transform.SetParent(racine.transform, false);
        prise.transform.localPosition = new Vector3(0f, 0f, 0.12f);

        var rb = racine.AddComponent<Rigidbody>();
        rb.mass = 0.4f; // plus court, donc plus léger que le grand (1,2 kg)
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = racine.AddComponent<XRGrabInteractable>();
        grab.attachTransform = prise.transform;
        racine.AddComponent<RestePose>();

        var crochet = racine.AddComponent<CrochetMain>();
        var so = new SerializedObject(crochet);
        so.FindProperty("pointe").objectReferenceValue = pointe.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminCrochet);
        Object.DestroyImmediate(racine);
        return prefab;
    }

    static void Piece(string nom, Transform parent, Vector3 position, Quaternion rotation, float longueur, Material mat)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        piece.name = nom;
        Object.DestroyImmediate(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = rotation;
        piece.transform.localScale = new Vector3(0.015f, longueur * 0.5f, 0.015f);
        piece.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ---------- Filet ----------

    static GameObject ConstruireFilet()
    {
        const float rayon = 0.12f;
        Material maille = MateriauMaille();
        Material corde = Materiau(Dossier + "/Mat_FiletCorde.mat", new Color(0.55f, 0.45f, 0.3f));

        var racine = new GameObject("Filet");

        // Cerceau : un anneau de petits cylindres.
        const int segments = 16;
        for (int i = 0; i < segments; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / segments;
            var position = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rayon;
            var tangente = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            var morceau = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            morceau.name = "Cerceau";
            Object.DestroyImmediate(morceau.GetComponent<Collider>());
            morceau.transform.SetParent(racine.transform, false);
            morceau.transform.localPosition = position;
            morceau.transform.localRotation = Quaternion.FromToRotation(Vector3.up, tangente);
            morceau.transform.localScale = new Vector3(0.012f, Mathf.PI * rayon / segments * 1.05f, 0.012f);
            morceau.GetComponent<Renderer>().sharedMaterial = corde;
        }

        // Attache vers la ceinture (côté droit du filet = vers le corps).
        var attache = GameObject.CreatePrimitive(PrimitiveType.Cube);
        attache.name = "Attache";
        Object.DestroyImmediate(attache.GetComponent<Collider>());
        attache.transform.SetParent(racine.transform, false);
        attache.transform.localPosition = new Vector3(rayon + 0.04f, 0.01f, 0f);
        attache.transform.localScale = new Vector3(0.08f, 0.015f, 0.03f);
        attache.GetComponent<Renderer>().sharedMaterial = corde;

        // Poche en mailles (sphère à trous, visible des deux côtés).
        var poche = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        poche.name = "Poche";
        Object.DestroyImmediate(poche.GetComponent<Collider>());
        poche.transform.SetParent(racine.transform, false);
        poche.transform.localPosition = new Vector3(0f, -0.08f, 0f);
        poche.transform.localScale = new Vector3(0.25f, 0.34f, 0.25f);
        var rendu = poche.GetComponent<Renderer>();
        rendu.sharedMaterial = maille;
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var fond = new GameObject("Fond");
        fond.transform.SetParent(racine.transform, false);
        fond.transform.localPosition = new Vector3(0f, -0.13f, 0f);

        // Total au-dessus : même texte que le montant du seau (CreerVenteAyoube).
        var montant = new GameObject("Montant");
        montant.transform.SetParent(racine.transform, false);
        montant.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        var tmp = montant.AddComponent<TextMeshPro>();
        tmp.text = "0 $";
        tmp.fontSize = 0.8f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);

        // Zone où l'on dépose les poissons (ouverture et poche).
        var zone = racine.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(0f, -0.05f, 0f);
        zone.radius = 0.17f;
        // Partie solide pour la saisie (les mains ignorent les triggers) ; Filet lui fait ignorer le corps du joueur.
        var prendre = racine.AddComponent<SphereCollider>();
        prendre.radius = rayon + 0.02f;

        var rb = racine.AddComponent<Rigidbody>(); // suit le joueur : déplacé par le script
        rb.isKinematic = true;
        rb.useGravity = false;

        // On le prend par le cerceau, côté attache ; lâché, Filet le remet tout de suite à la taille.
        var prise = new GameObject("PointDePrise");
        prise.transform.SetParent(racine.transform, false);
        prise.transform.localPosition = new Vector3(rayon, 0f, 0f);
        var grab = racine.AddComponent<XRGrabInteractable>();
        grab.attachTransform = prise.transform;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;

        var filet = racine.AddComponent<Filet>();
        var so = new SerializedObject(filet);
        so.FindProperty("fond").objectReferenceValue = fond.transform;
        so.FindProperty("texte").objectReferenceValue = tmp;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminFilet);
        Object.DestroyImmediate(racine);
        return prefab;
    }

    // Texture de mailles générée (losanges de corde, le reste transparent), puis matériau URP découpé.
    static Material MateriauMaille()
    {
        if (!File.Exists(CheminMaille))
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool fil = (x + y) % 32 < 3 || (x - y + n) % 32 < 3;
                    tex.SetPixel(x, y, fil ? new Color(0.45f, 0.4f, 0.3f, 1f) : new Color(0f, 0f, 0f, 0f));
                }
            File.WriteAllBytes(CheminMaille, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CheminMaille);
            var import = (TextureImporter)AssetImporter.GetAtPath(CheminMaille);
            import.alphaIsTransparency = true;
            import.wrapMode = TextureWrapMode.Repeat;
            import.SaveAndReimport();
        }

        Material m = Materiau(Dossier + "/Mat_FiletMaille.mat", Color.white);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CheminMaille));
        m.SetTextureScale("_BaseMap", new Vector2(4f, 3f));
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", 0f); // les deux faces : on voit le fond du filet à travers les mailles
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Materiau(string chemin, Color couleur)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Smoothness", 0.2f);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    // ---------- Placement dans la scène ouverte ----------

    static void Placer(GameObject prefabCrochet, GameObject prefabFilet)
    {
        var scene = EditorSceneManager.GetActiveScene();
        CrochetMain grand = null;
        foreach (var c in Object.FindObjectsByType<CrochetMain>(FindObjectsSortMode.None))
            if (PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject) != prefabCrochet) { grand = c; break; }

        // Crochet : à côté du grand (même hauteur, même sens), sinon devant la caméra de la scène.
        GameObject crochet = Instance(prefabCrochet, "Crochet", grand != null ? grand.transform.parent : null);
        if (grand != null)
        {
            crochet.transform.SetPositionAndRotation(grand.transform.position + new Vector3(0f, 0f, 0.2f), grand.transform.rotation);
            crochet.transform.localScale = grand.transform.localScale; // compense l'échelle du bateau, comme le grand
        }
        else if (SceneView.lastActiveSceneView != null)
            crochet.transform.position = SceneView.lastActiveSceneView.pivot;

        // Filet : il se met tout seul à la taille du joueur en Play.
        Instance(prefabFilet, "Filet", null);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Issa] Crochet court et filet créés et placés dans {scene.path}.");
    }

    // Réutilise l'objet déjà placé par un lancement précédent, sinon en crée un.
    static GameObject Instance(GameObject prefab, string nom, Transform parent)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == nom && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == prefab)
                return t.gameObject;

        var objet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        objet.name = nom;
        Undo.RegisterCreatedObjectUndo(objet, "Placer " + nom);
        return objet;
    }
}
